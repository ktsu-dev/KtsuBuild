// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Ios;

using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using KtsuBuild.Abstractions;
using KtsuBuild.DotNet;
using KtsuBuild.Utilities;
#if !NET10_0_OR_GREATER
using static Polyfill;
#endif

/// <summary>
/// Orchestrates the signed iOS packaging path: it provisions the toolchain (Xcode +
/// pinned iOS workload), stamps the version into the head's <c>Info.plist</c>, imports
/// the distribution certificate and provisioning profile into a temporary keychain,
/// and archives a signed <c>.ipa</c>. This is the release path; it no-ops cleanly when
/// the signing material is unavailable or the host is not macOS.
/// </summary>
/// <param name="dotNetService">The .NET SDK service, used to resolve iOS heads.</param>
/// <param name="processRunner">The process runner.</param>
/// <param name="logger">The build logger.</param>
public class IosService(IDotNetService dotNetService, IProcessRunner processRunner, IBuildLogger logger) : IIosService
{
	/// <summary>
	/// The temporary keychain the distribution certificate is imported into. It lives only
	/// for the packaging run: <see cref="TeardownSigningAsync"/> deletes it and restores the
	/// host's previous default keychain, because a self-hosted Mac or a developer's machine
	/// outlives the run.
	/// </summary>
	public const string SigningKeychain = "build.keychain";

	/// <summary>
	/// The file name the provisioning profile is installed under, in
	/// <see cref="ProvisioningProfilesDirectory"/>.
	/// </summary>
	internal const string ProvisioningProfileFileName = "ktsubuild-distribution.mobileprovision";

	/// <summary>
	/// The macOS keychain command-line tool used to manage the signing keychain.
	/// </summary>
	private const string SecurityTool = "security";

#pragma warning disable SYSLIB1045 // GeneratedRegex not available in netstandard2.0/2.1
	private static readonly Regex ShortVersionRegex = new(@"^[0-9]+(\.[0-9]+){0,2}$", RegexOptions.CultureInvariant | RegexOptions.Compiled, RegexDefaults.MatchTimeout);
	private static readonly Regex BundleIdRegex = new(@"^[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)*$", RegexOptions.CultureInvariant | RegexOptions.Compiled, RegexDefaults.MatchTimeout);
#pragma warning restore SYSLIB1045

	/// <summary>
	/// The default keychain the host had before <see cref="SetupSigningAsync"/> replaced it,
	/// or null when it could not be read. Restored by <see cref="TeardownSigningAsync"/>.
	/// </summary>
	private string? previousDefaultKeychain;

	/// <summary>
	/// The provisioning profile <see cref="SetupSigningAsync"/> installed, or null when none was.
	/// Deleted by <see cref="TeardownSigningAsync"/>.
	/// </summary>
	private string? installedProfilePath;

	/// <summary>
	/// The developer directory <c>xcode-select</c> pointed at before <see cref="ProvisionToolchainAsync"/>
	/// selected the pinned Xcode, or null when nothing was changed. Restored by
	/// <see cref="RestoreXcodeSelectionAsync"/>.
	/// </summary>
	private string? previousDeveloperDirectory;

	/// <summary>
	/// Gets or sets the directory the pinned Xcode is looked for in. Tests point this elsewhere.
	/// </summary>
	internal string ApplicationsDirectory { get; set; } = "/Applications";

	/// <summary>
	/// Gets or sets the directory the provisioning profile is installed into. Xcode reads
	/// profiles from <c>~/Library/MobileDevice/Provisioning Profiles</c>; tests point this
	/// elsewhere so they never write under the user's home.
	/// </summary>
	internal string ProvisioningProfilesDirectory { get; set; } = Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
		"Library",
		"MobileDevice",
		"Provisioning Profiles");

	/// <inheritdoc/>
	public async Task<IosPackageResult> PackageAsync(IosPackageOptions options, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(options);

		// A dry run reports what would be packaged before any gate, so it can be previewed
		// from any host and without secrets. It starts no process and logs no secret.
		if (options.DryRun)
		{
			return DescribePackage(options);
		}

		// Gate on the signing material. Forks and contributors without secrets get a
		// clean no-op rather than a failure, exactly like MeltdownMonitor's check-secrets
		// job. Only the boolean is ever logged; the secret values never are.
		if (!options.SigningAvailable)
		{
			string reason = "iOS signing material is not available. Skipping the package step.";
			logger.WriteInfo(reason);
			return new IosPackageResult { Success = true, Skipped = true, SkipReason = reason };
		}

		ValidatePackageIdentity(options);

		// iOS archives only on macOS (the Xcode toolchain and the iOS workload are
		// macOS-only). Skip cleanly elsewhere so the command is safe to call
		// unconditionally from a consumer workflow.
		if (!RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
		{
			string reason = "iOS packaging requires a macOS host. Skipping the package step on this platform.";
			logger.WriteInfo(reason);
			return new IosPackageResult { Success = true, Skipped = true, SkipReason = reason };
		}

		IReadOnlyList<string> heads = ResolveHeads(options.WorkingDirectory, options.Project);

		if (heads.Count == 0)
		{
			logger.WriteInfo("No iOS heads found in workspace. Nothing to package.");
			return new IosPackageResult { Success = true };
		}

		List<string> ipas = await ProvisionAndArchiveHeadsAsync(options, heads, cancellationToken).ConfigureAwait(false);

		return new IosPackageResult { Success = true, IpaPaths = ipas };
	}

	/// <summary>
	/// Provisions the toolchain, then imports the signing material once and archives each head
	/// against it. The Xcode selection is put back afterwards, whether archiving succeeded or
	/// failed, so a self-hosted Mac is left on the Xcode it had.
	/// </summary>
	/// <param name="options">The packaging options.</param>
	/// <param name="heads">The heads to archive.</param>
	/// <param name="cancellationToken">A cancellation token.</param>
	/// <returns>The produced <c>.ipa</c> paths, one per head.</returns>
	internal async Task<List<string>> ProvisionAndArchiveHeadsAsync(IosPackageOptions options, IReadOnlyList<string> heads, CancellationToken cancellationToken)
	{
		try
		{
			await ProvisionToolchainAsync(options.XcodeVersion, options.WorkloadVersion, cancellationToken).ConfigureAwait(false);
			return await SignAndArchiveHeadsAsync(options, heads, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			await RestoreXcodeSelectionAsync().ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Imports the signing material, archives every head against it, and then tears the signing
	/// material down again, whether archiving succeeded or failed. Without the teardown a
	/// persistent Mac keeps <see cref="SigningKeychain"/> as its default keychain, unlocked and
	/// holding the distribution certificate, and the next run fails to create it again.
	/// </summary>
	/// <param name="options">The packaging options.</param>
	/// <param name="heads">The heads to archive.</param>
	/// <param name="cancellationToken">A cancellation token.</param>
	/// <returns>The produced <c>.ipa</c> paths, one per head.</returns>
	internal async Task<List<string>> SignAndArchiveHeadsAsync(IosPackageOptions options, IReadOnlyList<string> heads, CancellationToken cancellationToken)
	{
		try
		{
			await SetupSigningAsync(options, cancellationToken).ConfigureAwait(false);
			return await ArchiveHeadsAsync(options, heads, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			await TeardownSigningAsync().ConfigureAwait(false);
		}
	}

	private async Task<List<string>> ArchiveHeadsAsync(IosPackageOptions options, IReadOnlyList<string> heads, CancellationToken cancellationToken)
	{
		List<string> ipas = [];
		foreach (string head in heads)
		{
			logger.WriteInfo($"Packaging iOS head: {head}");

			string? plist = string.IsNullOrEmpty(options.InfoPlistPath) ? ResolveInfoPlist(head) : options.InfoPlistPath;
			if (!string.IsNullOrEmpty(plist) && File.Exists(plist))
			{
				await StampVersionAsync(plist, options.ShortVersion, options.BuildNumber, cancellationToken).ConfigureAwait(false);
			}
			else
			{
				logger.WriteWarning($"No Info.plist found for {head}; skipping version stamping. The archive will use the version baked into the project.");
			}

			IosArchiveOptions archiveOptions = new()
			{
				WorkingDirectory = options.WorkingDirectory,
				ProjectPath = head,
				RuntimeIdentifier = options.Runtime,
				Configuration = options.Configuration,
				Framework = string.IsNullOrEmpty(options.Framework) ? ResolveIosFramework(head) : options.Framework,
				BundleId = options.BundleId,
				CodesignKey = options.CodesignKey,
				ProvisionName = options.ProvisionName,
			};

			string ipa = await ArchiveAsync(archiveOptions, cancellationToken).ConfigureAwait(false);
			ipas.Add(ipa);
		}

		return ipas;
	}

	/// <inheritdoc/>
	public async Task<IosUploadResult> UploadAsync(IosUploadOptions options, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(options);

		if (options.DryRun)
		{
			return DescribeUpload(options);
		}

		// Gate on the signing material, exactly like the package step. Forks and
		// contributors without secrets get a clean no-op rather than a failure.
		if (!options.SigningAvailable)
		{
			string reason = "iOS signing material is not available. Skipping the upload step.";
			logger.WriteInfo(reason);
			return new IosUploadResult { Success = true, Skipped = true, SkipReason = reason };
		}

		// altool ships with Xcode, so the upload is macOS-only too. Skip cleanly elsewhere
		// so the command is safe to call unconditionally from a consumer workflow.
		if (!RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
		{
			string reason = "iOS upload requires a macOS host. Skipping the upload step on this platform.";
			logger.WriteInfo(reason);
			return new IosUploadResult { Success = true, Skipped = true, SkipReason = reason };
		}

		// The key authenticates the upload; without it there is nothing to do but fail
		// loudly (the signing gate said material was available, so a missing key is a
		// misconfiguration, not a fork without secrets).
		byte[] keyBytes = DecodeBase64(options.AppStoreConnectKeyBase64);
		if (keyBytes.Length == 0)
		{
			throw new InvalidOperationException("The base64 App Store Connect API key decoded to nothing. Set APP_STORE_CONNECT_KEY_BASE64 to a base64-encoded .p8.");
		}

		if (string.IsNullOrWhiteSpace(options.AppStoreConnectKeyId) || string.IsNullOrWhiteSpace(options.AppStoreConnectIssuerId))
		{
			throw new InvalidOperationException("The App Store Connect API key and issuer identifiers are required. Set APP_STORE_CONNECT_KEY_ID and APP_STORE_CONNECT_ISSUER_ID.");
		}

		// Throws when nothing is found: signing is available, so a missing archive means the
		// package step didn't run or wrote elsewhere, and a green upload would hide that.
		IReadOnlyList<string> ipas = LocateIpas(options);

		// altool discovers the key by name under ~/.appstoreconnect/private_keys; place it
		// there for the run and put things back afterwards. A key the developer already keeps
		// there (for altool, Transporter or fastlane) is restored, not deleted.
		InstalledAppStoreConnectKey key = await InstallAppStoreConnectKeyAsync(DefaultAppStoreConnectKeyDirectory, keyBytes, options.AppStoreConnectKeyId, cancellationToken).ConfigureAwait(false);
		List<string> uploaded = [];
		try
		{
			foreach (string ipa in ipas)
			{
				await UploadIpaAsync(ipa, options.AppStoreConnectKeyId, options.AppStoreConnectIssuerId, cancellationToken).ConfigureAwait(false);
				uploaded.Add(ipa);
			}
		}
		finally
		{
			RemoveAppStoreConnectKey(key);
		}

		return new IosUploadResult { Success = true, UploadedIpaPaths = uploaded };
	}

	/// <summary>
	/// Reports what <see cref="PackageAsync"/> would do, for <c>--dry-run</c>: the heads, the
	/// runtime, each head's target framework, the version and build number, and whether
	/// signing is available. Starts no process and logs no secret, only whether it is set.
	/// </summary>
	private IosPackageResult DescribePackage(IosPackageOptions options)
	{
		bool hostIsMacOs = RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
		logger.WriteInfo($"[DRY RUN] iOS signing available: {options.SigningAvailable}");
		logger.WriteInfo($"[DRY RUN] Version: {options.ShortVersion} (build {options.BuildNumber})");
		if (!string.IsNullOrEmpty(options.BundleId))
		{
			logger.WriteInfo($"[DRY RUN] Bundle id: {options.BundleId}");
		}

		// Report what a real run would refuse, but don't throw: a preview should show everything.
		if (!IsValidShortVersion(options.ShortVersion))
		{
			logger.WriteWarning($"[DRY RUN] '{options.ShortVersion}' is not a valid CFBundleShortVersionString; a real run would fail.");
		}

		if (!string.IsNullOrEmpty(options.BundleId) && !IsValidBundleId(options.BundleId))
		{
			logger.WriteWarning($"[DRY RUN] '{options.BundleId}' is not a valid bundle identifier; a real run would fail.");
		}

		if (!options.SigningAvailable)
		{
			logger.WriteInfo("[DRY RUN] A real run would skip: iOS signing material is not available.");
		}

		if (!hostIsMacOs)
		{
			logger.WriteInfo("[DRY RUN] A real run would skip: iOS packaging requires a macOS host.");
		}

		// Resolve a relative --project against the workspace, as a real run does.
		IReadOnlyList<string> heads = ResolveHeads(options.WorkingDirectory, options.Project);

		if (heads.Count == 0)
		{
			logger.WriteInfo("[DRY RUN] No iOS heads found in workspace. Nothing would be packaged.");
		}

		foreach (string head in heads)
		{
			string? framework = string.IsNullOrEmpty(options.Framework) ? ResolveIosFramework(head) : options.Framework;
			logger.WriteInfo($"[DRY RUN] Would package {head}: {framework ?? "(no iOS target framework found)"}, {options.Runtime}, {options.Configuration}");
		}

		return new IosPackageResult { Success = true, Skipped = true, SkipReason = "Dry run: nothing was packaged." };
	}

	/// <summary>
	/// Reports what <see cref="UploadAsync"/> would do, for <c>--dry-run</c>: whether signing
	/// and the App Store Connect key are configured, and which archives would be uploaded.
	/// Starts no process and logs no secret, only whether each one is set.
	/// </summary>
	private IosUploadResult DescribeUpload(IosUploadOptions options)
	{
		logger.WriteInfo($"[DRY RUN] iOS signing available: {options.SigningAvailable}");
		logger.WriteInfo($"[DRY RUN] App Store Connect key configured: {!string.IsNullOrWhiteSpace(options.AppStoreConnectKeyBase64)}, key id: {!string.IsNullOrWhiteSpace(options.AppStoreConnectKeyId)}, issuer id: {!string.IsNullOrWhiteSpace(options.AppStoreConnectIssuerId)}");

		if (!options.SigningAvailable)
		{
			logger.WriteInfo("[DRY RUN] A real run would skip: iOS signing material is not available.");
		}

		if (!RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
		{
			logger.WriteInfo("[DRY RUN] A real run would skip: iOS upload requires a macOS host.");
		}

		try
		{
			foreach (string ipa in LocateIpas(options))
			{
				logger.WriteInfo($"[DRY RUN] Would upload {ipa}");
			}
		}
		catch (InvalidOperationException ex)
		{
			logger.WriteWarning($"[DRY RUN] {ex.Message}");
		}

		return new IosUploadResult { Success = true, Skipped = true, SkipReason = "Dry run: nothing was uploaded." };
	}

	/// <summary>
	/// Uploads a single <c>.ipa</c> to TestFlight with <c>xcrun altool --upload-app</c>,
	/// authenticating with an App Store Connect API key already installed under
	/// <c>~/.appstoreconnect/private_keys</c>. altool's exit code is unreliable (it has
	/// returned zero on an App Store Connect validation failure), so this inspects the
	/// captured output for the failure strings altool prints and fails on either signal.
	/// </summary>
	/// <param name="ipaPath">The archive to upload.</param>
	/// <param name="apiKeyId">The App Store Connect API key identifier (<c>--apiKey</c>).</param>
	/// <param name="apiIssuerId">The App Store Connect API issuer identifier (<c>--apiIssuer</c>).</param>
	/// <param name="cancellationToken">A cancellation token.</param>
	public async Task UploadIpaAsync(string ipaPath, string apiKeyId, string apiIssuerId, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(ipaPath);
		Ensure.NotNull(apiKeyId);
		Ensure.NotNull(apiIssuerId);
		logger.WriteStepHeader("Uploading to TestFlight");
		logger.WriteInfo($"Uploading archive: {ipaPath}");

		// The key/issuer identifiers and key file are not echoed by the process runner, and
		// the .p8 itself is referenced by name rather than passed on the command line.
		string args = $"altool --upload-app --type ios --file \"{ipaPath}\" --apiKey \"{apiKeyId}\" --apiIssuer \"{apiIssuerId}\"";
		ProcessResult result = await processRunner.RunAsync("xcrun", args, null, cancellationToken).ConfigureAwait(false);

		string output = $"{result.StandardOutput}\n{result.StandardError}";
		if (!string.IsNullOrWhiteSpace(output.Trim()))
		{
			logger.WriteInfo(output.Trim());
		}

		if (!result.Success || AltoolReportedFailure(output))
		{
			throw new InvalidOperationException($"TestFlight upload failed for {ipaPath}. altool did not deliver the build; see the log above for the App Store Connect validation error.");
		}

		logger.WriteInfo($"Uploaded to TestFlight: {ipaPath}");
	}

	/// <summary>
	/// Detects the failure strings <c>altool</c> prints on an upload error, since its exit
	/// code cannot be trusted on its own.
	/// </summary>
	/// <param name="altoolOutput">The combined standard output and error from altool.</param>
	/// <returns>True when altool reported an upload failure.</returns>
	public static bool AltoolReportedFailure(string altoolOutput)
	{
		Ensure.NotNull(altoolOutput);
		return altoolOutput.Contains("UPLOAD FAILED", StringComparison.OrdinalIgnoreCase)
			|| altoolOutput.Contains("Failed to upload package", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Resolves the <c>.ipa</c> archive(s) to upload. An explicit path wins; otherwise the
	/// archive is located under each detected (or specified) head's <c>bin</c> directory,
	/// matching what <c>ios package</c> produced in the same workspace.
	/// </summary>
	/// <param name="options">The upload options.</param>
	/// <returns>The archives to upload, in head order. Never empty.</returns>
	/// <exception cref="InvalidOperationException">
	/// The explicit path does not exist, or no head has an archive under its <c>bin</c> directory.
	/// </exception>
	public IReadOnlyList<string> LocateIpas(IosUploadOptions options)
	{
		Ensure.NotNull(options);

		if (!string.IsNullOrEmpty(options.IpaPath))
		{
			if (!File.Exists(options.IpaPath))
			{
				throw new InvalidOperationException($"The specified .ipa was not found: {options.IpaPath}");
			}

			return [options.IpaPath];
		}

		IReadOnlyList<string> heads = ResolveHeads(options.WorkingDirectory, options.Project);

		List<string> ipas = [];
		List<string> searched = [];
		foreach (string head in heads)
		{
			string headDir = Path.GetDirectoryName(Path.GetFullPath(head)) ?? Directory.GetCurrentDirectory();
			string binDir = Path.Combine(headDir, "bin");
			string? ipa = FindIpa(binDir);
			if (ipa is null)
			{
				logger.WriteWarning($"No .ipa found under {head}; nothing to upload for this head. Run 'ios package' first.");
				searched.Add($"{head} ({binDir})");
				continue;
			}

			ipas.Add(ipa);
		}

		if (ipas.Count == 0)
		{
			string where = searched.Count == 0
				? $"no iOS heads were found in {options.WorkingDirectory}"
				: $"searched {string.Join(", ", searched)}";
			throw new InvalidOperationException($"No iOS .ipa archive found to upload: {where}. Run 'ios package' first, or pass --ipa.");
		}

		return ipas;
	}

	/// <summary>
	/// Gets the directory altool searches for API keys: <c>~/.appstoreconnect/private_keys</c>.
	/// </summary>
	internal static string DefaultAppStoreConnectKeyDirectory => Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
		".appstoreconnect",
		"private_keys");

	/// <summary>
	/// Writes the App Store Connect API key to <c>AuthKey_&lt;id&gt;.p8</c> under
	/// <paramref name="keyDir"/>, remembering what was there before so
	/// <see cref="RemoveAppStoreConnectKey"/> can put it back. A file that already holds the
	/// same key is not rewritten.
	/// </summary>
	/// <param name="keyDir">The directory altool searches, normally <c>~/.appstoreconnect/private_keys</c>.</param>
	/// <param name="keyBytes">The decoded <c>.p8</c>.</param>
	/// <param name="apiKeyId">The App Store Connect API key identifier.</param>
	/// <param name="cancellationToken">A cancellation token.</param>
	/// <returns>The installed key, with the file's earlier contents when it already existed.</returns>
	internal async Task<InstalledAppStoreConnectKey> InstallAppStoreConnectKeyAsync(string keyDir, byte[] keyBytes, string apiKeyId, CancellationToken cancellationToken)
	{
		InstalledAppStoreConnectKey key = await WriteAppStoreConnectKeyAsync(keyDir, keyBytes, apiKeyId, cancellationToken).ConfigureAwait(false);
		logger.WriteInfo(key.OriginalContents is null
			? "Installed the App Store Connect API key."
			: "An App Store Connect API key with this id is already installed; it will be left as it was after the upload.");
		return key;
	}

	private static async Task<InstalledAppStoreConnectKey> WriteAppStoreConnectKeyAsync(string keyDir, byte[] keyBytes, string apiKeyId, CancellationToken cancellationToken)
	{
		Directory.CreateDirectory(keyDir);

		string keyPath = Path.Combine(keyDir, $"AuthKey_{apiKeyId}.p8");
		byte[]? original = null;
		if (File.Exists(keyPath))
		{
#if NETSTANDARD
			original = File.ReadAllBytes(keyPath);
#else
			original = await File.ReadAllBytesAsync(keyPath, cancellationToken).ConfigureAwait(false);
#endif
		}

		if (original is not null && original.AsSpan().SequenceEqual(keyBytes))
		{
			return new InstalledAppStoreConnectKey(keyPath, original);
		}

#if NETSTANDARD
		File.WriteAllBytes(keyPath, keyBytes);
		cancellationToken.ThrowIfCancellationRequested();
#else
		await File.WriteAllBytesAsync(keyPath, keyBytes, cancellationToken).ConfigureAwait(false);
#endif

#if NET7_0_OR_GREATER
		// Keep the private key owner-only; altool warns about world-readable keys. The
		// upload path is macOS-only, but guard the call so the analyzer is satisfied on the
		// Windows-targeting build of the multi-targeted library.
		if (!OperatingSystem.IsWindows())
		{
			File.SetUnixFileMode(keyPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
		}
#endif

		return new InstalledAppStoreConnectKey(keyPath, original);
	}

	/// <summary>
	/// Undoes <see cref="InstallAppStoreConnectKeyAsync"/>: deletes a key file this run created,
	/// and writes back the earlier contents of one that already existed.
	/// </summary>
	/// <param name="key">The installed key.</param>
	internal static void RemoveAppStoreConnectKey(InstalledAppStoreConnectKey key)
	{
		Ensure.NotNull(key);
		if (key.OriginalContents is null)
		{
			TryDeleteFile(key.Path);
			return;
		}

		try
		{
			if (!File.Exists(key.Path) || !File.ReadAllBytes(key.Path).AsSpan().SequenceEqual(key.OriginalContents))
			{
				File.WriteAllBytes(key.Path, key.OriginalContents);
			}
		}
		catch (IOException)
		{
			// Best effort, like the delete: the upload's own outcome is what the caller reports.
		}
	}

	/// <summary>
	/// Provisions the iOS toolchain: selects the pinned Xcode (when a version is given)
	/// and installs the pinned iOS workload via a rollback file (when a version is given).
	/// Either step is skipped when its pin is empty, leaving the host default in place.
	/// A caller that provisions has to call <see cref="RestoreXcodeSelectionAsync"/> when it is
	/// done, because <c>xcode-select -s</c> changes the developer directory for the whole machine.
	/// </summary>
	/// <param name="xcodeVersion">The pinned Xcode version, or empty to keep the host default.</param>
	/// <param name="workloadVersion">The pinned iOS workload version (for example <c>26.2.10233/10.0.100</c>), or empty to skip installation.</param>
	/// <param name="cancellationToken">A cancellation token.</param>
	public async Task ProvisionToolchainAsync(string xcodeVersion, string workloadVersion, CancellationToken cancellationToken = default)
	{
		if (!string.IsNullOrWhiteSpace(xcodeVersion))
		{
			await SelectXcodeAsync(xcodeVersion, cancellationToken).ConfigureAwait(false);
		}

		if (!string.IsNullOrWhiteSpace(workloadVersion))
		{
			await InstallIosWorkloadAsync(workloadVersion, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Rejects a marketing version or bundle identifier Apple would refuse, before any toolchain
	/// or keychain work.
	/// </summary>
	/// <param name="options">The package options to check.</param>
	/// <exception cref="ArgumentException">The version or bundle identifier is not acceptable.</exception>
	private static void ValidatePackageIdentity(IosPackageOptions options)
	{
		// App Store Connect rejects anything else in CFBundleShortVersionString (ITMS-90060), and
		// only at upload, so a bad version fails here before any toolchain or keychain work.
		if (!IsValidShortVersion(options.ShortVersion))
		{
			throw new ArgumentException(
				$"'{options.ShortVersion}' is not a valid CFBundleShortVersionString. Apple accepts one to three period-separated non-negative integers, such as 1.4.3.",
				nameof(options));
		}

		// The bundle id goes onto the publish command line, so reject anything outside the
		// characters Apple allows before it can reach MSBuild.
		if (!string.IsNullOrEmpty(options.BundleId) && !IsValidBundleId(options.BundleId))
		{
			throw new ArgumentException(
				$"'{options.BundleId}' is not a valid bundle identifier. Apple accepts letters, digits, hyphens and periods, such as com.example.app.",
				nameof(options));
		}
	}

	/// <summary>
	/// Determines whether a version is acceptable as <c>CFBundleShortVersionString</c>: one to
	/// three period-separated non-negative integers, such as <c>1.4.3</c>.
	/// </summary>
	/// <param name="version">The candidate marketing version.</param>
	/// <returns><see langword="true"/> if App Store Connect accepts the version; otherwise <see langword="false"/>.</returns>
	public static bool IsValidShortVersion(string? version) =>
		!string.IsNullOrEmpty(version) && ShortVersionRegex.IsMatch(version);

	/// <summary>
	/// Determines whether a value is acceptable as <c>CFBundleIdentifier</c>: one or more
	/// period-separated segments of letters, digits and hyphens, such as <c>com.example.app</c>.
	/// </summary>
	/// <param name="bundleId">The candidate bundle identifier.</param>
	/// <returns><see langword="true"/> if Apple accepts the identifier; otherwise <see langword="false"/>.</returns>
	public static bool IsValidBundleId(string? bundleId) =>
		!string.IsNullOrEmpty(bundleId) && BundleIdRegex.IsMatch(bundleId);

	/// <summary>
	/// Reduces a computed SemVer version to the numeric core App Store Connect accepts as the
	/// marketing version, dropping any prerelease label and build metadata. A computed
	/// <c>1.4.3-pre.1</c> becomes <c>1.4.3</c>.
	/// </summary>
	/// <param name="version">The computed version.</param>
	/// <returns>The version's <c>Major.Minor.Patch</c> core.</returns>
	public static string ToMarketingVersion(string version)
	{
		Ensure.NotNull(version);
		int suffix = version.IndexOfAny(['-', '+']);
		return suffix < 0 ? version : version[..suffix];
	}

	/// <summary>
	/// Resolves the marketing version for a computed version with <see cref="ToMarketingVersion"/>,
	/// and reports when that drops a prerelease label or build metadata, so the stamped version
	/// can be traced back to the computed one.
	/// </summary>
	/// <param name="computedVersion">KtsuBuild's computed version.</param>
	/// <param name="logger">The build logger the substitution is reported to.</param>
	/// <returns>The version's <c>Major.Minor.Patch</c> core.</returns>
	public static string ResolveMarketingVersion(string computedVersion, IBuildLogger logger)
	{
		Ensure.NotNull(logger);
		string marketingVersion = ToMarketingVersion(computedVersion);
		if (!string.Equals(marketingVersion, computedVersion, StringComparison.Ordinal))
		{
			logger.WriteInfo($"Using marketing version {marketingVersion} for computed version {computedVersion}.");
		}

		return marketingVersion;
	}

	/// <summary>
	/// Stamps the marketing version and build number into a head's <c>Info.plist</c> with
	/// <c>PlistBuddy</c>. Editing the plist directly is authoritative for a plain
	/// <c>Microsoft.NET.Sdk</c> iOS head: an explicit <c>Info.plist</c> value wins over the
	/// <c>ApplicationVersion</c>/<c>ApplicationDisplayVersion</c> MSBuild properties, which
	/// only take effect for MAUI single-project apps.
	/// </summary>
	/// <param name="infoPlistPath">The path to the head's <c>Info.plist</c>.</param>
	/// <param name="shortVersion">The marketing version for <c>CFBundleShortVersionString</c>.</param>
	/// <param name="buildNumber">The monotonic build number for <c>CFBundleVersion</c>.</param>
	/// <param name="cancellationToken">A cancellation token.</param>
	public async Task StampVersionAsync(string infoPlistPath, string shortVersion, string buildNumber, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(infoPlistPath);
		Ensure.NotNull(shortVersion);
		Ensure.NotNull(buildNumber);
		logger.WriteInfo($"Stamping {infoPlistPath}: marketing version {shortVersion}, build {buildNumber}.");

		await SetOrAddPlistEntryAsync(infoPlistPath, "CFBundleShortVersionString", shortVersion, cancellationToken).ConfigureAwait(false);
		await SetOrAddPlistEntryAsync(infoPlistPath, "CFBundleVersion", buildNumber, cancellationToken).ConfigureAwait(false);
	}

	private async Task SetOrAddPlistEntryAsync(string infoPlistPath, string key, string value, CancellationToken cancellationToken)
	{
		// PlistBuddy's Set fails ("Does Not Exist") when the key is absent, so fall back to
		// Add for a plist that lacks the entry (for example a head that relies on the
		// MSBuild version properties rather than an authored value).
		ProcessResult set = await processRunner.RunAsync(
			"/usr/libexec/PlistBuddy",
			$"-c \"Set :{key} {value}\" \"{infoPlistPath}\"",
			null,
			cancellationToken).ConfigureAwait(false);
		if (set.Success)
		{
			return;
		}

		await RunOrThrowAsync(
			"/usr/libexec/PlistBuddy",
			$"-c \"Add :{key} string {value}\" \"{infoPlistPath}\"",
			null,
			$"Failed to stamp {key} into Info.plist.",
			cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Archives a signed <c>.ipa</c> for a single head and returns its path. This is a
	/// distinct build shape from the desktop publish: it drives the iOS archive toolchain
	/// via <c>ArchiveOnBuild</c>/<c>BuildIpa</c> and the signing properties.
	/// </summary>
	/// <param name="options">The archive options, including the signing material.</param>
	/// <param name="cancellationToken">A cancellation token.</param>
	/// <returns>The path to the produced <c>.ipa</c>.</returns>
	public async Task<string> ArchiveAsync(IosArchiveOptions options, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(options);
		logger.WriteStepHeader($"Archiving iOS Head ({options.RuntimeIdentifier})");

		string frameworkArg = string.IsNullOrEmpty(options.Framework) ? string.Empty : $" -f {options.Framework}";
		string bundleIdArg = string.IsNullOrEmpty(options.BundleId) ? string.Empty : $" -p:ApplicationId={options.BundleId}";

		// The signing properties carry the certificate common name and profile name. The
		// process runner's splitter consumes the grouping quotes, so MSBuild sees the value
		// unquoted and would split it on ',' or ';' (MSB1006 for "Acme, Inc."). Escaping
		// those characters makes MSBuild read the value back exactly. The process runner does
		// not echo arguments, so they are not logged here.
		string args = $"publish \"{options.ProjectPath}\" --configuration {options.Configuration}{frameworkArg} " +
			$"-p:RuntimeIdentifier={options.RuntimeIdentifier} -p:ArchiveOnBuild=true -p:BuildIpa=true{bundleIdArg} " +
			$"-p:CodesignKey=\"{EscapeMsBuildPropertyValue(options.CodesignKey)}\" -p:CodesignProvision=\"{EscapeMsBuildPropertyValue(options.ProvisionName)}\"";

		int exitCode = await processRunner.RunWithCallbackAsync(
			"dotnet",
			args,
			options.WorkingDirectory,
			logger.WriteInfo,
			logger.WriteError,
			cancellationToken).ConfigureAwait(false);

		if (exitCode != 0)
		{
			throw new InvalidOperationException($"iOS archive failed for {options.ProjectPath} ({options.RuntimeIdentifier}) with exit code {exitCode}");
		}

		string projectPath = DotNetService.ResolveAgainst(options.WorkingDirectory, options.ProjectPath);
		string headDir = Path.GetDirectoryName(projectPath) ?? options.WorkingDirectory;
		string binDir = Path.Combine(headDir, "bin");
		string ipa = FindIpa(binDir)
			?? throw new InvalidOperationException($"iOS archive completed but no .ipa was produced under {binDir}.");

		logger.WriteInfo($"Archive: {ipa}");
		return ipa;
	}

	/// <summary>
	/// Escapes a value for an MSBuild <c>-p:Name=Value</c> switch, so that MSBuild reads it back
	/// verbatim: <c>%</c>, <c>;</c> and <c>,</c> become <c>%25</c>, <c>%3B</c> and <c>%2C</c>.
	/// Unescaped, MSBuild splits a value on <c>;</c> and <c>,</c> and rejects the remainder as
	/// an invalid property (MSB1006).
	/// </summary>
	/// <param name="value">The property value.</param>
	/// <returns>The escaped value.</returns>
	internal static string EscapeMsBuildPropertyValue(string? value) =>
		(value ?? string.Empty)
			.Replace("%", "%25", StringComparison.Ordinal)
			.Replace(";", "%3B", StringComparison.Ordinal)
			.Replace(",", "%2C", StringComparison.Ordinal);

	/// <summary>
	/// Imports the distribution certificate into a temporary keychain and installs the
	/// provisioning profile, from the base64 secrets in the options. Includes the OpenSSL
	/// 3DES transcode fallback for <c>.p12</c> files macOS cannot import directly. Decoded
	/// material is written to a temporary directory and wiped after import.
	/// </summary>
	/// <param name="options">The packaging options carrying the signing material.</param>
	/// <param name="cancellationToken">A cancellation token.</param>
	public async Task SetupSigningAsync(IosPackageOptions options, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(options);
		logger.WriteStepHeader("Setting Up iOS Signing");

		// Decode and validate both secrets before touching the keychain, so malformed input
		// fails fast without displacing the host's default keychain.
		byte[] certBytes = DecodeBase64(options.CertificateP12Base64);
		if (certBytes.Length == 0)
		{
			throw new InvalidOperationException("The base64 signing certificate decoded to nothing. Set IOS_CERT_P12_BASE64 to a base64-encoded .p12.");
		}

		byte[] profileBytes = DecodeBase64(options.ProvisioningProfileBase64);
		if (profileBytes.Length == 0)
		{
			throw new InvalidOperationException("The base64 provisioning profile decoded to nothing. Set IOS_PROVISIONING_PROFILE_BASE64 to a base64-encoded .mobileprovision.");
		}

		await CreateKeychainAsync(options.KeychainPassword, cancellationToken).ConfigureAwait(false);

		string workDir = Path.Combine(Path.GetTempPath(), $"ktsubuild-ios-{Guid.NewGuid():N}");
		Directory.CreateDirectory(workDir);
		try
		{
			await ImportCertificateAsync(certBytes, options, workDir, cancellationToken).ConfigureAwait(false);
			await InstallProvisioningProfileAsync(profileBytes, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			// Wipe the decoded certificate material.
			TryDeleteDirectory(workDir);
		}
	}

	/// <summary>
	/// Undoes <see cref="SetupSigningAsync"/>: restores the host's previous default keychain,
	/// deletes <see cref="SigningKeychain"/>, and deletes the installed provisioning profile.
	/// Every step is best-effort and runs even when an earlier one fails, so a teardown that
	/// runs after a failed archive never replaces that failure with its own. It does not take a
	/// cancellation token: a cancelled run is exactly the one that still has to clean up.
	/// </summary>
	/// <returns>A task that completes when the teardown has been attempted.</returns>
	public async Task TeardownSigningAsync()
	{
		if (!string.IsNullOrEmpty(previousDefaultKeychain))
		{
			await TryRunSecurityAsync(["default-keychain", "-s", previousDefaultKeychain!], "restore the previous default keychain").ConfigureAwait(false);
			previousDefaultKeychain = null;
		}

		await TryRunSecurityAsync(["delete-keychain", SigningKeychain], "delete the signing keychain").ConfigureAwait(false);

		if (installedProfilePath is not null)
		{
			TryDeleteFile(installedProfilePath);
			installedProfilePath = null;
		}
	}

	private async Task TryRunSecurityAsync(IReadOnlyList<string> arguments, string description)
	{
#pragma warning disable CA1031 // Teardown is best-effort: one failed step must not skip the others or mask the run's own error
		try
		{
			ProcessResult result = await processRunner.RunAsync(SecurityTool, arguments, null, CancellationToken.None).ConfigureAwait(false);
			if (!result.Success)
			{
				logger.WriteWarning($"Could not {description} (exit code {result.ExitCode}).");
			}
		}
		catch (Exception ex)
		{
			logger.WriteWarning($"Could not {description}: {ex.Message}");
		}
#pragma warning restore CA1031
	}

	/// <summary>
	/// Returns the iOS heads to act on: the explicit project when one is given, otherwise
	/// every head detected in the workspace. A relative project names a path in the
	/// workspace, where <c>dotnet</c> runs, not in the process directory, so it is
	/// resolved against <paramref name="workingDirectory"/> before any file lookup.
	/// </summary>
	/// <param name="workingDirectory">The workspace the run is scoped to.</param>
	/// <param name="project">The explicit head project, or null to detect heads.</param>
	/// <returns>The head project paths.</returns>
	internal IReadOnlyList<string> ResolveHeads(string workingDirectory, string? project) =>
		string.IsNullOrEmpty(project)
			? dotNetService.GetIosHeads(workingDirectory)
			: [DotNetService.ResolveAgainst(workingDirectory, project!)];

	/// <summary>
	/// Resolves the head's <c>Info.plist</c>: the conventional location is next to the
	/// project file. Returns null when none is found.
	/// </summary>
	/// <param name="projectPath">The iOS head project file.</param>
	/// <returns>The <c>Info.plist</c> path, or null.</returns>
	public static string? ResolveInfoPlist(string projectPath)
	{
		Ensure.NotNull(projectPath);
		string headDir = Path.GetDirectoryName(Path.GetFullPath(projectPath)) ?? Directory.GetCurrentDirectory();
		string candidate = Path.Combine(headDir, "Info.plist");
		return File.Exists(candidate) ? candidate : null;
	}

	/// <summary>
	/// Resolves the iOS target framework of a head from its project file, for the archive
	/// <c>-f</c> flag. Returns the first <c>-ios</c> target framework, or null when the
	/// project cannot be read or has no iOS framework (in which case the flag is omitted).
	/// </summary>
	/// <param name="projectPath">The iOS head project file.</param>
	/// <returns>The iOS target framework moniker, or null.</returns>
	public static string? ResolveIosFramework(string projectPath) =>
		DotNetService.ResolveIosTargetFramework(projectPath);

	/// <summary>
	/// Finds the most recently written <c>.ipa</c> under a search root. Returns null when
	/// the root does not exist or contains no archive. Ordering by write time avoids
	/// picking a stale archive from a previous configuration or runtime when more than one
	/// is present.
	/// </summary>
	/// <param name="searchRoot">The directory to search (typically <c>bin</c> under the head).</param>
	/// <returns>The <c>.ipa</c> path, or null.</returns>
	public static string? FindIpa(string searchRoot)
	{
		Ensure.NotNull(searchRoot);
		if (!Directory.Exists(searchRoot))
		{
			return null;
		}

		return Directory.GetFiles(searchRoot, "*.ipa", SearchOption.AllDirectories)
			.OrderByDescending(File.GetLastWriteTimeUtc)
			.FirstOrDefault();
	}

	private async Task SelectXcodeAsync(string xcodeVersion, CancellationToken cancellationToken)
	{
		logger.WriteInfo($"Selecting Xcode {xcodeVersion}.");

		// The pinned workload requires an exact Xcode, so the pin names one app rather than a
		// prefix: 26.0 must not pick Xcode_26.0.1.app or a beta. Match the canonical app path (not
		// a versioned symlink, which broke xcrun's macOS-SDK lookup in the reference) and verify a
		// macOS SDK is present before selecting it.
		string applications = ApplicationsDirectory;
		IReadOnlyList<string> installed = Directory.Exists(applications)
			? Directory.GetDirectories(applications, "Xcode_*.app")
			: [];
		string? developerDir = null;
		foreach (string candidate in MatchPinnedXcodes(installed, xcodeVersion))
		{
			string real = await ReadLinkAsync(candidate, cancellationToken).ConfigureAwait(false);
			string sdk = Path.Combine(real, "Contents", "Developer", "Platforms", "MacOSX.platform", "Developer", "SDKs", "MacOSX.sdk");
			if (Directory.Exists(sdk))
			{
				developerDir = Path.Combine(real, "Contents", "Developer");
				break;
			}
		}

		if (developerDir is null)
		{
			string[] similar = [.. installed
				.Select(Path.GetFileName)
				.OfType<string>()
				.Where(name => name.StartsWith($"Xcode_{xcodeVersion}", StringComparison.OrdinalIgnoreCase))
				.OrderBy(name => name, StringComparer.Ordinal)];
			string found = similar.Length == 0 ? string.Empty : $" Found only {string.Join(", ", similar)}, which the pin does not name exactly.";
			throw new InvalidOperationException($"No complete Xcode {xcodeVersion} with a macOS SDK was found under {applications}. The pinned iOS workload requires it.{found}");
		}

		string? previous = await ReadDeveloperDirectoryAsync(cancellationToken).ConfigureAwait(false);
		if (string.Equals(previous, developerDir, StringComparison.Ordinal))
		{
			logger.WriteInfo($"Xcode developer directory is already {developerDir}");
			return;
		}

		await RunOrThrowAsync("sudo", $"xcode-select -s \"{developerDir}\"", null, $"Failed to select Xcode developer directory {developerDir}.", cancellationToken).ConfigureAwait(false);
		logger.WriteInfo($"Selected Xcode developer directory: {developerDir}");

		if (previous is null)
		{
			logger.WriteWarning("Could not read the previous Xcode developer directory, so it will not be restored.");
		}
		else
		{
			// A second selection in the same run keeps the directory the machine started with.
			previousDeveloperDirectory ??= previous;
		}
	}

	/// <summary>
	/// Picks the Xcode apps a pin names exactly, best first: <c>Xcode_{pin}.app</c>, then for a
	/// two-part pin <c>Xcode_{pin}.0.app</c>. A patch release, a beta or any other version that
	/// only starts with the pin is never picked, whatever order the file system lists them in.
	/// </summary>
	/// <param name="appDirectories">The <c>Xcode_*.app</c> directories present.</param>
	/// <param name="pin">The pinned Xcode version, for example <c>26.0</c>.</param>
	/// <returns>The matching directories, in order of preference.</returns>
	internal static IReadOnlyList<string> MatchPinnedXcodes(IEnumerable<string> appDirectories, string pin)
	{
		Ensure.NotNull(appDirectories);
		Ensure.NotNull(pin);

		List<string> names = [$"Xcode_{pin}.app"];
		if (pin.Count(c => c == '.') == 1)
		{
			names.Add($"Xcode_{pin}.0.app");
		}

		return [.. names.SelectMany(name => appDirectories.Where(dir =>
			string.Equals(Path.GetFileName(dir.TrimEnd('/', Path.DirectorySeparatorChar)), name, StringComparison.OrdinalIgnoreCase)))];
	}

	/// <summary>
	/// Points <c>xcode-select</c> back at the developer directory it had before the pinned Xcode
	/// was selected. Does nothing when no selection was changed. Best-effort, like the signing
	/// teardown: a failure is logged and never replaces the run's own outcome, and it takes no
	/// cancellation token because a cancelled run still has to clean up.
	/// </summary>
	/// <returns>A task that completes when the restore has been attempted.</returns>
	public async Task RestoreXcodeSelectionAsync()
	{
		string? previous = previousDeveloperDirectory;
		if (previous is null)
		{
			return;
		}

		previousDeveloperDirectory = null;
#pragma warning disable CA1031 // Teardown is best-effort: it must not mask the run's own error
		try
		{
			int exitCode = await processRunner.RunWithCallbackAsync(
				"sudo",
				$"xcode-select -s \"{previous}\"",
				null,
				logger.WriteInfo,
				logger.WriteError,
				CancellationToken.None).ConfigureAwait(false);
			if (exitCode == 0)
			{
				logger.WriteInfo($"Restored Xcode developer directory: {previous}");
			}
			else
			{
				logger.WriteWarning($"Could not restore the Xcode developer directory {previous} (exit code {exitCode}).");
			}
		}
		catch (Exception ex)
		{
			logger.WriteWarning($"Could not restore the Xcode developer directory {previous}: {ex.Message}");
		}
#pragma warning restore CA1031
	}

	private async Task<string?> ReadDeveloperDirectoryAsync(CancellationToken cancellationToken)
	{
		ProcessResult result = await processRunner.RunAsync("xcode-select", "-p", null, cancellationToken).ConfigureAwait(false);
		string directory = result.StandardOutput?.Trim() ?? string.Empty;
		return result.Success && directory.Length > 0 ? directory : null;
	}

	private async Task<string> ReadLinkAsync(string path, CancellationToken cancellationToken)
	{
		// readlink -f canonicalizes a path, resolving any symlink. A non-symlink path
		// resolves to itself, so this is safe to call unconditionally.
		ProcessResult result = await processRunner.RunAsync("readlink", $"-f \"{path}\"", null, cancellationToken).ConfigureAwait(false);
		string resolved = result.StandardOutput.Trim();
		return string.IsNullOrEmpty(resolved) ? path : resolved;
	}

	private async Task InstallIosWorkloadAsync(string workloadVersion, CancellationToken cancellationToken)
	{
		logger.WriteInfo($"Installing iOS workload {workloadVersion} via rollback file.");

		string rollbackFile = Path.Combine(Path.GetTempPath(), $"ktsubuild-ios-rollback-{Guid.NewGuid():N}.json");
		await File.WriteAllTextAsync(rollbackFile, $"{{ \"microsoft.net.sdk.ios\": \"{workloadVersion}\" }}", cancellationToken).ConfigureAwait(false);
		try
		{
			await RunOrThrowAsync(
				"dotnet",
				$"workload install ios --from-rollback-file \"{rollbackFile}\"",
				null,
				$"Failed to install the pinned iOS workload {workloadVersion}. This phase requires it; failing loudly rather than skipping silently.",
				cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			TryDeleteFile(rollbackFile);
		}
	}

	private async Task CreateKeychainAsync(string keychainPassword, CancellationToken cancellationToken)
	{
		// Record the host's default keychain so teardown can restore it. A stale signing
		// keychain left as the default by a run that died before teardown is not worth
		// restoring, since teardown deletes it.
		ProcessResult current = await processRunner.RunAsync(SecurityTool, ["default-keychain"], null, cancellationToken).ConfigureAwait(false);
		previousDefaultKeychain = current.Success ? ParseKeychainPath(current.StandardOutput) : null;
		if (previousDefaultKeychain is not null && IsSigningKeychain(previousDefaultKeychain))
		{
			previousDefaultKeychain = null;
		}

		// A keychain left behind by a run that died before teardown would make create-keychain
		// fail with "already exists". Deleting a keychain that is not there fails, which is fine.
		await processRunner.RunAsync(SecurityTool, ["delete-keychain", SigningKeychain], null, cancellationToken).ConfigureAwait(false);

		// A fresh, default, unlocked keychain with an auto-lock timeout, torn down after archiving.
		await RunOrThrowAsync(SecurityTool, ["create-keychain", "-p", keychainPassword, SigningKeychain], null, "Failed to create the signing keychain.", cancellationToken).ConfigureAwait(false);
		await RunOrThrowAsync(SecurityTool, ["default-keychain", "-s", SigningKeychain], null, "Failed to set the default keychain.", cancellationToken).ConfigureAwait(false);
		await RunOrThrowAsync(SecurityTool, ["unlock-keychain", "-p", keychainPassword, SigningKeychain], null, "Failed to unlock the signing keychain.", cancellationToken).ConfigureAwait(false);
		await RunOrThrowAsync(SecurityTool, ["set-keychain-settings", "-lut", "3600", SigningKeychain], null, "Failed to configure keychain settings.", cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Reads the keychain path out of <c>security default-keychain</c>'s output, which prints
	/// it indented and quoted, such as <c>    "/Users/me/Library/Keychains/login.keychain-db"</c>.
	/// </summary>
	/// <param name="output">The command's standard output.</param>
	/// <returns>The keychain path, or null when the output names none.</returns>
	internal static string? ParseKeychainPath(string? output)
	{
		string path = (output ?? string.Empty).Trim().Trim('"').Trim();
		return path.Length == 0 ? null : path;
	}

	private static bool IsSigningKeychain(string keychainPath)
	{
		string name = Path.GetFileName(keychainPath);
		return string.Equals(name, SigningKeychain, StringComparison.Ordinal)
			|| string.Equals(name, SigningKeychain + "-db", StringComparison.Ordinal);
	}

	private async Task ImportCertificateAsync(byte[] certBytes, IosPackageOptions options, string workDir, CancellationToken cancellationToken)
	{
		string certPath = Path.Combine(workDir, "dist.p12");
#if NETSTANDARD
		File.WriteAllBytes(certPath, certBytes);
		cancellationToken.ThrowIfCancellationRequested();
#else
		await File.WriteAllBytesAsync(certPath, certBytes, cancellationToken).ConfigureAwait(false);
#endif

		// `security import` infers the .p12 format from the extension and the explicit
		// `-f pkcs12`, and authorizes codesign/security to use the key. Every signing command
		// passes the secrets as separate arguments: a password is arbitrary text, and quoting
		// it into one command line breaks on a `"` or a trailing `\`.
		ProcessResult import = await processRunner.RunAsync(SecurityTool, ImportArguments(certPath, options.CertificatePassword), null, cancellationToken).ConfigureAwait(false);
		if (!import.Success)
		{
			logger.WriteWarning("Direct certificate import failed; transcoding to a 3DES PKCS#12 and retrying.");
			string legacy = await TranscodeP12ToLegacyAsync(certPath, options.CertificatePassword, workDir, cancellationToken).ConfigureAwait(false);
			await RunOrThrowAsync(SecurityTool, ImportArguments(legacy, options.CertificatePassword), null, "Failed to import the signing certificate after the 3DES transcode.", cancellationToken).ConfigureAwait(false);
		}

		logger.WriteInfo("Imported the signing certificate.");

		// Allow codesign to use the key without an interactive prompt.
		await RunOrThrowAsync(SecurityTool, ["set-key-partition-list", "-S", "apple-tool:,apple:,codesign:", "-s", "-k", options.KeychainPassword, SigningKeychain], null, "Failed to set the keychain key partition list.", cancellationToken).ConfigureAwait(false);
	}

	private async Task<string> TranscodeP12ToLegacyAsync(string certPath, string password, string workDir, CancellationToken cancellationToken)
	{
		string openssl = await ResolveOpenSslAsync(cancellationToken).ConfigureAwait(false);
		string pem = Path.Combine(workDir, "cert.pem");
		string legacy = Path.Combine(workDir, "dist-3des.p12");

		// -legacy loads the legacy provider alongside the default, so this reads both modern
		// AES and old RC2/3DES inputs.
		await RunOrThrowAsync(openssl, ["pkcs12", "-in", certPath, "-legacy", "-nodes", "-passin", $"pass:{password}", "-out", pem], null, "Could not open the .p12 — wrong certificate password, or it is not a valid PKCS#12.", cancellationToken).ConfigureAwait(false);

		// Force 3DES for both bags and a SHA-1 MAC, the format macOS can import.
		await RunOrThrowAsync(openssl, ["pkcs12", "-export", "-legacy", "-certpbe", "PBE-SHA1-3DES", "-keypbe", "PBE-SHA1-3DES", "-macalg", "sha1", "-in", pem, "-out", legacy, "-passout", $"pass:{password}"], null, "Failed to transcode the certificate to a 3DES PKCS#12.", cancellationToken).ConfigureAwait(false);

		return legacy;
	}

	private async Task<string> ResolveOpenSslAsync(CancellationToken cancellationToken)
	{
		// The runner's default `openssl` may be LibreSSL, which lacks the legacy provider
		// and 3DES. Prefer a real OpenSSL 3 from Homebrew when present. Probing for brew is
		// best-effort: when it is not installed the runner reports a failed result, and this falls
		// back to the default `openssl`.
		ProcessResult brew = await processRunner.RunAsync("brew", "--prefix openssl@3", null, cancellationToken).ConfigureAwait(false);
		if (brew.Success)
		{
			string candidate = Path.Combine(brew.StandardOutput.Trim(), "bin", "openssl");
			if (File.Exists(candidate))
			{
				return candidate;
			}
		}

		return "openssl";
	}

	private async Task InstallProvisioningProfileAsync(byte[] profileBytes, CancellationToken cancellationToken)
	{
		string profileDir = ProvisioningProfilesDirectory;
		Directory.CreateDirectory(profileDir);

		string profilePath = Path.Combine(profileDir, ProvisioningProfileFileName);
		installedProfilePath = profilePath;
#if NETSTANDARD
		File.WriteAllBytes(profilePath, profileBytes);
		cancellationToken.ThrowIfCancellationRequested();
#else
		await File.WriteAllBytesAsync(profilePath, profileBytes, cancellationToken).ConfigureAwait(false);
#endif
		logger.WriteInfo("Installed the provisioning profile.");
	}

	private static string[] ImportArguments(string certificatePath, string certificatePassword) =>
		["import", certificatePath, "-f", "pkcs12", "-k", SigningKeychain, "-P", certificatePassword, "-T", "/usr/bin/codesign", "-T", "/usr/bin/security"];

	private async Task RunOrThrowAsync(string fileName, IReadOnlyList<string> arguments, string? workingDirectory, string failureMessage, CancellationToken cancellationToken)
	{
		int exitCode = await processRunner.RunWithCallbackAsync(
			fileName,
			arguments,
			workingDirectory,
			logger.WriteInfo,
			logger.WriteError,
			cancellationToken).ConfigureAwait(false);

		if (exitCode != 0)
		{
			throw new InvalidOperationException($"{failureMessage} (exit code {exitCode})");
		}
	}

	private async Task RunOrThrowAsync(string fileName, string arguments, string? workingDirectory, string failureMessage, CancellationToken cancellationToken)
	{
		int exitCode = await processRunner.RunWithCallbackAsync(
			fileName,
			arguments,
			workingDirectory,
			logger.WriteInfo,
			logger.WriteError,
			cancellationToken).ConfigureAwait(false);

		if (exitCode != 0)
		{
			throw new InvalidOperationException($"{failureMessage} (exit code {exitCode})");
		}
	}

	private static byte[] DecodeBase64(string value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return [];
		}

		// Strip any whitespace or BOM a copy-paste may have baked into the secret.
		string cleaned = string.Concat(value.Where(c => !char.IsWhiteSpace(c)));
		try
		{
			return Convert.FromBase64String(cleaned);
		}
		catch (FormatException)
		{
			return [];
		}
	}

	private static void TryDeleteFile(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch (IOException)
		{
			// Best-effort cleanup; the runner is ephemeral.
		}
		catch (UnauthorizedAccessException)
		{
			// Best-effort cleanup; the runner is ephemeral.
		}
	}

	private static void TryDeleteDirectory(string path)
	{
		try
		{
			if (Directory.Exists(path))
			{
				Directory.Delete(path, recursive: true);
			}
		}
		catch (IOException)
		{
			// Best-effort cleanup; the runner is ephemeral.
		}
		catch (UnauthorizedAccessException)
		{
			// Best-effort cleanup; the runner is ephemeral.
		}
	}
}

/// <summary>
/// An App Store Connect API key placed for an upload.
/// </summary>
/// <param name="Path">The key file altool reads.</param>
/// <param name="OriginalContents">The file's contents before the upload, or <see langword="null"/> when the upload created it.</param>
internal sealed record InstalledAppStoreConnectKey(string Path, byte[]? OriginalContents);
