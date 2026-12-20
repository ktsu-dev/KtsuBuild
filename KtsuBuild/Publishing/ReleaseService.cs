// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Publishing;

using KtsuBuild.Abstractions;
using KtsuBuild.Configuration;
using KtsuBuild.DotNet;
using KtsuBuild.Utilities;
#if !NET10_0_OR_GREATER
using static Polyfill;
#endif

/// <summary>
/// Service that executes the release workflow: pack, publish applications, publish NuGet, create GitHub release.
/// </summary>
/// <param name="dotNetService">The .NET SDK service.</param>
/// <param name="nuGetPublisher">The NuGet publisher.</param>
/// <param name="gitHubService">The GitHub service.</param>
/// <param name="logger">The build logger.</param>
public class ReleaseService(IDotNetService dotNetService, INuGetPublisher nuGetPublisher, IGitHubService gitHubService, IBuildLogger logger) : IReleaseService
{
	/// <summary>
	/// The runtimes every executable project is published for.
	/// </summary>
	private static readonly string[] PublishRuntimes = ["win-x64", "win-x86", "win-arm64", "linux-x64", "linux-arm64", "osx-x64", "osx-arm64"];

	/// <inheritdoc/>
	public async Task ExecuteReleaseAsync(BuildConfiguration config, string workspace, string configuration, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(config);
		Ensure.NotNull(workspace);
		Ensure.NotNull(configuration);

		// staging/ and output/ are fixed paths under the workspace, so in a reused checkout they still
		// hold the previous release's packages, zips and published files. Everything below globs
		// staging/, so whatever was left there would be hashed, pushed and attached to this release.
		ResetDirectory(config.StagingPath, workspace);

		// Pack NuGet packages
		await dotNetService.PackAsync(workspace, config.StagingPath, configuration, ResolveInWorkspace(workspace, config.LatestChangelogFile), cancellationToken).ConfigureAwait(false);

		await PublishApplicationsAsync(config, workspace, configuration, cancellationToken).ConfigureAwait(false);
		await WriteArchiveHashesAsync(config, cancellationToken).ConfigureAwait(false);
		await PublishPackagesAsync(config, cancellationToken).ConfigureAwait(false);
		await CreateGitHubReleaseAsync(config, workspace, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Publishes every executable project the repository actually ships, for each supported runtime,
	/// and archives the output.
	/// </summary>
	/// <remarks>
	/// Being executable is not the same as being a deliverable. A demo, sample, example, benchmark
	/// or test can declare <c>ktsu.Sdk.App</c> just as a shipped application does, and publishing it
	/// attaches seven RID zips of a non-deliverable to the repository's public release — ImGuiApp's
	/// <c>examples/ImGuiAppDemo</c> is the case that showed it. Packing
	/// (<c>DotNetService.PackAsync</c>) and the profile README (<c>ShippedVariants.IsShippingProject</c>)
	/// apply the same <see cref="SupportingProjects"/> exclusions.
	/// </remarks>
	private async Task PublishApplicationsAsync(BuildConfiguration config, string workspace, string configuration, CancellationToken cancellationToken)
	{
		IReadOnlyList<string> projectFiles = dotNetService.GetProjectFiles(workspace);
		foreach (string project in projectFiles.Where(dotNetService.IsExecutableProject))
		{
			if (!IsDeliverable(workspace, project))
			{
				continue;
			}

			string projectName = Path.GetFileNameWithoutExtension(project);

			// dotnet publish refuses a multi-targeted project without -f (NETSDK1129), and a desktop
			// runtime can only be published for a platform-neutral framework, never net10.0-ios.
			IReadOnlyList<string> targetFrameworks = DotNetService.GetLiteralTargetFrameworks(project);
			string? framework = null;
			if (targetFrameworks.Count > 1)
			{
				framework = DotNetService.SelectDesktopPublishFramework(targetFrameworks);
				if (framework is null)
				{
					logger.WriteWarning($"Skipping desktop publish of {projectName}: none of its target frameworks ({string.Join(";", targetFrameworks)}) is platform-neutral");
					continue;
				}
			}

			foreach (string runtime in PublishRuntimes)
			{
				string outputDir = Path.Combine(config.OutputPath, $"{projectName}-{runtime}");

				// dotnet publish adds to an existing folder, so files an earlier publish left here would
				// be zipped into this version's archive.
				ResetDirectory(outputDir, workspace);
				PublishOptions publishOptions = new()
				{
					WorkingDirectory = workspace,
					ProjectPath = project,
					OutputPath = outputDir,
					Runtime = runtime,
					Framework = framework,
					Configuration = configuration,
				};

				await dotNetService.PublishAsync(publishOptions, cancellationToken).ConfigureAwait(false);
				await CreateArchiveAsync(config, projectName, runtime, outputDir, cancellationToken).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// Determines whether an executable project is something the repository ships.
	/// </summary>
	/// <param name="workspace">The workspace the project was discovered under.</param>
	/// <param name="project">The project path, as discovered.</param>
	/// <returns><see langword="false"/> for tests, benchmarks, samples, examples, and demos.</returns>
	/// <remarks>
	/// The name and location check is the same one the profile README applies, so a repository's page
	/// and the release it links to agree on what is shipped. <c>IsTestProject</c> is asked as well
	/// because it reads the project rather than its path, which catches the test projects the naming
	/// convention misses — ImGuiApp's five <c>*.UITests</c> projects among them.
	/// </remarks>
	private bool IsDeliverable(string workspace, string project) =>
		!SupportingProjects.IsSupporting(workspace, project) && !dotNetService.IsTestProject(project);

	/// <summary>
	/// Creates the zip archive for a single published runtime folder, replacing any existing archive.
	/// </summary>
	private async Task CreateArchiveAsync(BuildConfiguration config, string projectName, string runtime, string outputDir, CancellationToken cancellationToken)
	{
		if (!Directory.Exists(outputDir))
		{
			return;
		}

		string zipPath = Path.Combine(config.StagingPath, $"{projectName}-{config.Version}-{runtime}.zip");
		if (File.Exists(zipPath))
		{
			File.Delete(zipPath);
		}

		await System.IO.Compression.ZipFile.CreateFromDirectoryAsync(outputDir, zipPath, cancellationToken).ConfigureAwait(false);
		logger.WriteInfo($"Created: {zipPath}");
	}

	/// <summary>
	/// Writes a SHA256 hash entry for every zip archive in the staging directory.
	/// </summary>
	private async Task WriteArchiveHashesAsync(BuildConfiguration config, CancellationToken cancellationToken)
	{
		string[] zipFiles = Directory.Exists(config.StagingPath)
			? Directory.GetFiles(config.StagingPath, "*.zip")
			: [];

		if (zipFiles.Length == 0)
		{
			return;
		}

		string hashesPath = Path.Combine(config.StagingPath, "hashes.txt");
		List<string> hashEntries = [];
		foreach (string zipFile in zipFiles)
		{
			byte[] fileBytes = await File.ReadAllBytesAsync(zipFile, cancellationToken).ConfigureAwait(false);
			byte[] hashBytes = System.Security.Cryptography.SHA256.HashData(fileBytes);
			string hash = Convert.ToHexString(hashBytes);
			string fileName = Path.GetFileName(zipFile);
			hashEntries.Add($"{fileName}={hash}");
			logger.WriteInfo($"SHA256: {fileName} = {hash}");
		}

		await File.WriteAllLinesAsync(hashesPath, hashEntries, cancellationToken).ConfigureAwait(false);
		logger.WriteInfo($"Hashes written to: {hashesPath}");
	}

	/// <summary>
	/// Publishes the packed NuGet packages to every feed that has credentials configured.
	/// </summary>
	/// <remarks>
	/// Each feed is gated on its own credential. A missing GitHub token used to skip all three, so a
	/// manual run with only <c>NUGET_API_KEY</c> set tagged and released a version that never reached
	/// nuget.org, and said nothing. A feed skipped for a missing credential is now named in a warning.
	/// </remarks>
	private async Task PublishPackagesAsync(BuildConfiguration config, CancellationToken cancellationToken)
	{
		string[] packages = Directory.Exists(config.StagingPath)
			? Directory.GetFiles(config.StagingPath, "*.nupkg")
			: [];

		if (packages.Length == 0)
		{
			return;
		}

		if (string.IsNullOrEmpty(config.GithubToken))
		{
			logger.WriteWarning("Skipping GitHub Packages: no GitHub token is configured");
		}
		else
		{
			await nuGetPublisher.PublishToGitHubAsync(config.PackagePattern, config.GitHubOwner, config.GithubToken, cancellationToken).ConfigureAwait(false);
		}

		if (string.IsNullOrEmpty(config.NuGetApiKey))
		{
			logger.WriteWarning("Skipping nuget.org: no NuGet API key is configured");
		}
		else
		{
			await nuGetPublisher.PublishToNuGetOrgAsync(config.PackagePattern, config.NuGetApiKey, cancellationToken).ConfigureAwait(false);
		}

		if (string.IsNullOrEmpty(config.KtsuPackageKey))
		{
			logger.WriteWarning("Skipping packages.ktsu.dev: no ktsu package key is configured");
		}
		else
		{
			await nuGetPublisher.PublishToSourceAsync(config.PackagePattern, "https://packages.ktsu.dev/v3/index.json", config.KtsuPackageKey, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Creates the GitHub release for the packed and published artifacts.
	/// </summary>
	private async Task CreateGitHubReleaseAsync(BuildConfiguration config, string workspace, CancellationToken cancellationToken)
	{
		ReleaseOptions releaseOptions = new()
		{
			Version = config.Version,
			CommitHash = config.ReleaseHash,
			GithubToken = config.GithubToken,
			ChangelogFile = ResolveInWorkspace(workspace, config.ChangelogFile),
			LatestChangelogFile = ResolveInWorkspace(workspace, config.LatestChangelogFile),
			AssetPaths = config.AssetPatterns,
			// Any prerelease label marks a prerelease under SemVer, not only pre, alpha, beta and rc.
			IsPrerelease = config.Version.Contains('-'),
			WorkingDirectory = workspace,
		};

		await gitHubService.CreateReleaseAsync(releaseOptions, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Deletes a directory the release writes into and recreates it empty.
	/// </summary>
	/// <param name="directory">The staging or per-runtime output directory.</param>
	/// <param name="workspace">The workspace being released.</param>
	/// <remarks>
	/// A directory that is the workspace itself, or one that contains it, is refused rather than
	/// emptied: a misconfigured staging path must not delete the checkout.
	/// </remarks>
	/// <exception cref="InvalidOperationException">The directory is the workspace or one of its ancestors.</exception>
	private static void ResetDirectory(string directory, string workspace)
	{
		string fullDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
		string fullWorkspace = Path.TrimEndingDirectorySeparator(Path.GetFullPath(workspace));
		string relative = Path.GetRelativePath(fullDirectory, fullWorkspace);
		// The way from the directory to the workspace climbs out of the directory, or switches drive,
		// unless the workspace is the directory itself or lies inside it.
		bool leavesDirectory = Path.IsPathRooted(relative)
			|| relative == ".."
			|| relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
			|| relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal);
		bool containsWorkspace = !leavesDirectory;
		if (containsWorkspace)
		{
			throw new InvalidOperationException($"Refusing to empty '{fullDirectory}' before the release: it is the workspace or contains it.");
		}

		if (Directory.Exists(fullDirectory))
		{
			Directory.Delete(fullDirectory, recursive: true);
		}

		Directory.CreateDirectory(fullDirectory);
	}

	/// <summary>
	/// Resolves a configured file name against the workspace, the directory the metadata step wrote it to.
	/// </summary>
	/// <remarks>
	/// The changelog names are bare file names by default. Left relative, they resolve against the
	/// process's current directory, so a run with <c>--workspace</c> pointing elsewhere shipped packages
	/// and releases with no notes, or with the changelog of whatever directory it was started from.
	/// </remarks>
	private static string ResolveInWorkspace(string workspace, string fileName) =>
		string.IsNullOrEmpty(fileName) || Path.IsPathRooted(fileName) ? fileName : Path.Combine(workspace, fileName);
}
