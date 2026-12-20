// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Tests.Ios;

using KtsuBuild.Abstractions;
using KtsuBuild.Ios;
using KtsuBuild.Tests.Helpers;
using KtsuBuild.Tests.Mocks;
using KtsuBuild.Utilities;
using NSubstitute;

[TestClass]
public class IosServiceTests
{
	private IDotNetService _dotNetService = null!;
	private IProcessRunner _processRunner = null!;
	private IosService _service = null!;
	private string _tempDir = null!;

	public TestContext TestContext { get; set; } = null!;

	[TestInitialize]
	public void Setup()
	{
		_dotNetService = Substitute.For<IDotNetService>();
		_processRunner = Substitute.For<IProcessRunner>();
		_service = new IosService(_dotNetService, _processRunner, new MockBuildLogger());
		_tempDir = TestHelpers.CreateTempDir("IosPkgSvc");
	}

	[TestCleanup]
	public void Cleanup()
	{
		if (Directory.Exists(_tempDir))
		{
			Directory.Delete(_tempDir, recursive: true);
		}
	}

	// PackageAsync — signing gate

	[TestMethod]
	public async Task PackageAsync_SigningUnavailable_SkipsWithoutAnyProcessCalls()
	{
		IosPackageResult result = await _service.PackageAsync(new IosPackageOptions
		{
			WorkingDirectory = _tempDir,
			ShortVersion = "1.0.0",
			SigningAvailable = false,
		}, TestContext.CancellationToken).ConfigureAwait(false);

		Assert.IsTrue(result.Success);
		Assert.IsTrue(result.Skipped);
		Assert.IsNotNull(result.SkipReason);
		Assert.IsEmpty(result.IpaPaths);

		// The signing material is never touched, and no heads are even enumerated.
		_dotNetService.DidNotReceive().GetIosHeads(Arg.Any<string>());
		await _processRunner.DidNotReceive().RunWithCallbackAsync(
			Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
		await _processRunner.DidNotReceive().RunAsync(
			Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	// PackageAsync — dry run

	[TestMethod]
	public async Task PackageAsync_DryRun_ReportsThePlanWithoutAnyProcessOrSecret()
	{
		string head = Path.Combine(_tempDir, "MyApp.iOS", "MyApp.iOS.csproj");
		Directory.CreateDirectory(Path.GetDirectoryName(head)!);
		await File.WriteAllTextAsync(head, "<Project><PropertyGroup><TargetFrameworks>net10.0;net10.0-ios</TargetFrameworks></PropertyGroup></Project>", TestContext.CancellationToken).ConfigureAwait(false);
		_dotNetService.GetIosHeads(_tempDir).Returns([head]);
		RecordingBuildLogger logger = new();
		IosService service = new(_dotNetService, _processRunner, logger);

		IosPackageResult result = await service.PackageAsync(new IosPackageOptions
		{
			WorkingDirectory = _tempDir,
			ShortVersion = "1.4.3",
			BuildNumber = "57",
			SigningAvailable = true,
			CertificateP12Base64 = "Q0VSVC1TRUNSRVQ=",
			CertificatePassword = "cert-password-secret",
			KeychainPassword = "keychain-password-secret",
			ProvisioningProfileBase64 = "UFJPRklMRS1TRUNSRVQ=",
			DryRun = true,
		}, TestContext.CancellationToken).ConfigureAwait(false);

		Assert.IsTrue(result.Success);
		Assert.IsTrue(result.Skipped);
		Assert.IsEmpty(result.IpaPaths);
		await AssertNoProcessStartedAsync().ConfigureAwait(false);

		string log = string.Join("\n", logger.Infos.Concat(logger.Warnings));
		Assert.Contains(head, log);
		Assert.Contains("net10.0-ios", log);
		Assert.Contains("1.4.3", log);
		Assert.Contains("57", log);
		Assert.Contains("signing available: True", log);
		Assert.DoesNotContain("Q0VSVC1TRUNSRVQ=", log);
		Assert.DoesNotContain("cert-password-secret", log);
		Assert.DoesNotContain("keychain-password-secret", log);
		Assert.DoesNotContain("UFJPRklMRS1TRUNSRVQ=", log);
	}

	[TestMethod]
	public async Task PackageAsync_DryRunWithoutSigning_StillReportsTheHeads()
	{
		string head = Path.Combine(_tempDir, "MyApp.iOS.csproj");
		_dotNetService.GetIosHeads(_tempDir).Returns([head]);
		RecordingBuildLogger logger = new();
		IosService service = new(_dotNetService, _processRunner, logger);

		IosPackageResult result = await service.PackageAsync(new IosPackageOptions
		{
			WorkingDirectory = _tempDir,
			ShortVersion = "1.0.0",
			Framework = "net10.0-ios",
			SigningAvailable = false,
			DryRun = true,
		}, TestContext.CancellationToken).ConfigureAwait(false);

		Assert.IsTrue(result.Success);
		Assert.IsTrue(result.Skipped);
		await AssertNoProcessStartedAsync().ConfigureAwait(false);
		Assert.Contains(m => m.Contains(head, StringComparison.Ordinal), logger.Infos);
		Assert.Contains(m => m.Contains("signing available: False", StringComparison.Ordinal), logger.Infos);
	}

	[TestMethod]
	public async Task PackageAsync_DryRunWithInvalidIdentity_WarnsInsteadOfThrowing()
	{
		_dotNetService.GetIosHeads(_tempDir).Returns([]);
		RecordingBuildLogger logger = new();
		IosService service = new(_dotNetService, _processRunner, logger);

		IosPackageResult result = await service.PackageAsync(new IosPackageOptions
		{
			WorkingDirectory = _tempDir,
			ShortVersion = "1.4.3-pre.1",
			BundleId = "com.example app",
			SigningAvailable = true,
			DryRun = true,
		}, TestContext.CancellationToken).ConfigureAwait(false);

		Assert.IsTrue(result.Success);
		Assert.IsTrue(result.Skipped);
		await AssertNoProcessStartedAsync().ConfigureAwait(false);
		Assert.HasCount(2, logger.Warnings);
		Assert.Contains(m => m.Contains("1.4.3-pre.1", StringComparison.Ordinal), logger.Warnings);
		Assert.Contains(m => m.Contains("com.example app", StringComparison.Ordinal), logger.Warnings);
		Assert.Contains(m => m.Contains("No iOS heads", StringComparison.Ordinal), logger.Infos);
	}

	// UploadAsync — dry run

	[TestMethod]
	public async Task UploadAsync_DryRun_ReportsTheArchiveWithoutAnyProcessOrSecret()
	{
		string ipa = Path.Combine(_tempDir, "MyApp.ipa");
		await File.WriteAllTextAsync(ipa, "ipa", TestContext.CancellationToken).ConfigureAwait(false);
		RecordingBuildLogger logger = new();
		IosService service = new(_dotNetService, _processRunner, logger);

		IosUploadResult result = await service.UploadAsync(new IosUploadOptions
		{
			WorkingDirectory = _tempDir,
			IpaPath = ipa,
			SigningAvailable = true,
			AppStoreConnectKeyBase64 = "UDgtS0VZLVNFQ1JFVA==",
			AppStoreConnectKeyId = "KEYID-SECRET",
			AppStoreConnectIssuerId = "ISSUER-SECRET",
			DryRun = true,
		}, TestContext.CancellationToken).ConfigureAwait(false);

		Assert.IsTrue(result.Success);
		Assert.IsTrue(result.Skipped);
		Assert.IsEmpty(result.UploadedIpaPaths);
		await AssertNoProcessStartedAsync().ConfigureAwait(false);

		string log = string.Join("\n", logger.Infos.Concat(logger.Warnings));
		Assert.Contains(ipa, log);
		Assert.DoesNotContain("UDgtS0VZLVNFQ1JFVA==", log);
		Assert.DoesNotContain("KEYID-SECRET", log);
		Assert.DoesNotContain("ISSUER-SECRET", log);
	}

	[TestMethod]
	public async Task UploadAsync_DryRunWithNoArchive_WarnsAndSucceeds()
	{
		_dotNetService.GetIosHeads(_tempDir).Returns([]);
		RecordingBuildLogger logger = new();
		IosService service = new(_dotNetService, _processRunner, logger);

		IosUploadResult result = await service.UploadAsync(new IosUploadOptions
		{
			WorkingDirectory = _tempDir,
			SigningAvailable = true,
			DryRun = true,
		}, TestContext.CancellationToken).ConfigureAwait(false);

		Assert.IsTrue(result.Success);
		Assert.IsTrue(result.Skipped);
		await AssertNoProcessStartedAsync().ConfigureAwait(false);
		Assert.HasCount(1, logger.Warnings);
	}

	private async Task AssertNoProcessStartedAsync()
	{
		await _processRunner.DidNotReceive().RunWithCallbackAsync(
			Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
		await _processRunner.DidNotReceive().RunAsync(
			Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	// UploadAsync — signing gate

	// PackageAsync — marketing version

	[TestMethod]
	public void ResolveMarketingVersion_Prerelease_ReportsTheSubstitution()
	{
		RecordingBuildLogger logger = new();

		string marketing = IosService.ResolveMarketingVersion("1.4.3-pre.1", logger);

		Assert.AreEqual("1.4.3", marketing);
		Assert.HasCount(1, logger.Infos);
		Assert.Contains("1.4.3-pre.1", logger.Infos[0]);
	}

	[TestMethod]
	public void ResolveMarketingVersion_Release_IsUnchangedAndSilent()
	{
		RecordingBuildLogger logger = new();

		string marketing = IosService.ResolveMarketingVersion("1.4.3", logger);

		Assert.AreEqual("1.4.3", marketing);
		Assert.IsEmpty(logger.Infos);
	}

	[TestMethod]
	[DataRow("2.0.0-beta.1")]
	[DataRow("1.4.3-pre.1")]
	[DataRow("1.2.3.4")]
	[DataRow("v1.2.3")]
	[DataRow("")]
	public async Task PackageAsync_InvalidShortVersion_ThrowsBeforeAnyProcessCalls(string version)
	{
		await Assert.ThrowsExactlyAsync<ArgumentException>(() => _service.PackageAsync(new IosPackageOptions
		{
			WorkingDirectory = _tempDir,
			ShortVersion = version,
			SigningAvailable = true,
		}, TestContext.CancellationToken)).ConfigureAwait(false);

		// The version is rejected before any head is resolved or the toolchain and keychain are touched.
		_dotNetService.DidNotReceive().GetIosHeads(Arg.Any<string>());
		await _processRunner.DidNotReceive().RunWithCallbackAsync(
			Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
		await _processRunner.DidNotReceive().RunAsync(
			Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	[DataRow("com example app")]
	[DataRow("com.example.app -p:Foo=bar")]
	[DataRow("com.example.app\"")]
	[DataRow("com..example")]
	[DataRow("com.example_app")]
	public async Task PackageAsync_InvalidBundleId_ThrowsBeforeAnyProcessCalls(string bundleId)
	{
		await Assert.ThrowsExactlyAsync<ArgumentException>(() => _service.PackageAsync(new IosPackageOptions
		{
			WorkingDirectory = _tempDir,
			ShortVersion = "1.2.3",
			BundleId = bundleId,
			SigningAvailable = true,
		}, TestContext.CancellationToken)).ConfigureAwait(false);

		_dotNetService.DidNotReceive().GetIosHeads(Arg.Any<string>());
		await _processRunner.DidNotReceive().RunWithCallbackAsync(
			Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
		await _processRunner.DidNotReceive().RunAsync(
			Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	[DataRow("com.example.app")]
	[DataRow("com.example.app-beta")]
	[DataRow("dev.ktsu.MyApp2")]
	[DataRow("app")]
	public void IsValidBundleId_AcceptsReverseDnsIdentifiers(string bundleId) =>
		Assert.IsTrue(IosService.IsValidBundleId(bundleId));

	[TestMethod]
	[DataRow("com.example.")]
	[DataRow(".com.example")]
	[DataRow("com/example")]
	[DataRow("")]
	[DataRow(null)]
	public void IsValidBundleId_RejectsAnythingElse(string? bundleId) =>
		Assert.IsFalse(IosService.IsValidBundleId(bundleId));

	[TestMethod]
	[DataRow("1")]
	[DataRow("1.4")]
	[DataRow("1.4.3")]
	[DataRow("10.0.12")]
	public void IsValidShortVersion_AcceptsOneToThreeIntegers(string version) =>
		Assert.IsTrue(IosService.IsValidShortVersion(version));

	[TestMethod]
	[DataRow("1.4.3-pre.1")]
	[DataRow("2.0.0-beta.1")]
	[DataRow("1.2.3.4")]
	[DataRow("1..3")]
	[DataRow(" 1.2.3")]
	[DataRow(null)]
	public void IsValidShortVersion_RejectsAnythingElse(string? version) =>
		Assert.IsFalse(IosService.IsValidShortVersion(version));

	[TestMethod]
	[DataRow("1.4.3-pre.1", "1.4.3")]
	[DataRow("2.1.1-pre.1", "2.1.1")]
	[DataRow("1.0.0+build.5", "1.0.0")]
	[DataRow("1.4.3", "1.4.3")]
	public void ToMarketingVersion_DropsPrereleaseAndBuildMetadata(string computed, string expected)
	{
		string marketing = IosService.ToMarketingVersion(computed);

		Assert.AreEqual(expected, marketing);
		Assert.IsTrue(IosService.IsValidShortVersion(marketing));
	}

	[TestMethod]
	public async Task UploadAsync_SigningUnavailable_SkipsWithoutAnyProcessCalls()
	{
		IosUploadResult result = await _service.UploadAsync(new IosUploadOptions
		{
			WorkingDirectory = _tempDir,
			SigningAvailable = false,
		}, TestContext.CancellationToken).ConfigureAwait(false);

		Assert.IsTrue(result.Success);
		Assert.IsTrue(result.Skipped);
		Assert.IsNotNull(result.SkipReason);
		Assert.IsEmpty(result.UploadedIpaPaths);

		// The signing material is never touched, and no heads are even enumerated.
		_dotNetService.DidNotReceive().GetIosHeads(Arg.Any<string>());
		await _processRunner.DidNotReceive().RunAsync(
			Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	// UploadIpaAsync — command-string construction and failure detection

	[TestMethod]
	public async Task UploadIpaAsync_BuildsAltoolArgs_OnSuccess()
	{
		_processRunner.RunAsync("xcrun", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult("No errors uploading."));

		await _service.UploadIpaAsync("/path/to/MyApp.ipa", "KEYID123", "issuer-uuid").ConfigureAwait(false);

		await _processRunner.Received(1).RunAsync(
			"xcrun",
			ArgMatch.NotNull<string>(a =>
				a.Contains("altool --upload-app") &&
				a.Contains("--type ios") &&
				a.Contains("--file \"/path/to/MyApp.ipa\"") &&
				a.Contains("--apiKey \"KEYID123\"") &&
				a.Contains("--apiIssuer \"issuer-uuid\"")),
			Arg.Any<string?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task UploadIpaAsync_NonZeroExit_Throws()
	{
		_processRunner.RunAsync("xcrun", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.FailureResult());

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.UploadIpaAsync("/path/to/MyApp.ipa", "KEYID123", "issuer-uuid")).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task UploadIpaAsync_FailureStringWithZeroExit_Throws()
	{
		// altool's exit code is unreliable: a zero exit with a reported failure must still fail.
		_processRunner.RunAsync("xcrun", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult("*** Error: UPLOAD FAILED with errors."));

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.UploadIpaAsync("/path/to/MyApp.ipa", "KEYID123", "issuer-uuid")).ConfigureAwait(false);
	}

	[TestMethod]
	public void AltoolReportedFailure_DetectsFailureStrings()
	{
		Assert.IsTrue(IosService.AltoolReportedFailure("*** Error: UPLOAD FAILED with errors."));
		Assert.IsTrue(IosService.AltoolReportedFailure("Failed to upload package to App Store Connect."));
		Assert.IsFalse(IosService.AltoolReportedFailure("No errors uploading 'MyApp.ipa'."));
		Assert.IsFalse(IosService.AltoolReportedFailure(string.Empty));
	}

	// LocateIpas

	[TestMethod]
	public void LocateIpas_ExplicitPath_ReturnedWhenPresent()
	{
		string ipa = Path.Combine(_tempDir, "Explicit.ipa");
		File.WriteAllText(ipa, "archive");

		IReadOnlyList<string> located = _service.LocateIpas(new IosUploadOptions
		{
			WorkingDirectory = _tempDir,
			IpaPath = ipa,
		});

		Assert.AreEqual(1, located.Count);
		Assert.AreEqual(ipa, located[0]);
		_dotNetService.DidNotReceive().GetIosHeads(Arg.Any<string>());
	}

	[TestMethod]
	public void LocateIpas_ExplicitPathMissing_Throws()
	{
		Assert.ThrowsExactly<InvalidOperationException>(() => _service.LocateIpas(new IosUploadOptions
		{
			WorkingDirectory = _tempDir,
			IpaPath = Path.Combine(_tempDir, "does-not-exist.ipa"),
		}));
	}

	// App Store Connect key placement — a developer's own key must survive an upload

	[TestMethod]
	public async Task AppStoreConnectKey_NoExistingKey_IsWrittenForTheRunAndDeletedAfter()
	{
		string keyDir = Path.Combine(_tempDir, "private_keys");
		byte[] runKey = [1, 2, 3];

		InstalledAppStoreConnectKey key = await _service.InstallAppStoreConnectKeyAsync(keyDir, runKey, "ABC123", TestContext.CancellationToken).ConfigureAwait(false);

		Assert.AreEqual(Path.Combine(keyDir, "AuthKey_ABC123.p8"), key.Path);
		CollectionAssert.AreEqual(runKey, await File.ReadAllBytesAsync(key.Path, TestContext.CancellationToken).ConfigureAwait(false));

		IosService.RemoveAppStoreConnectKey(key);

		Assert.IsFalse(File.Exists(key.Path), "An ephemeral runner must not be left holding the key.");
	}

	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public async Task AppStoreConnectKey_ExistingDifferentKey_IsRestoredAfterTheUpload(bool uploadFails)
	{
		string keyDir = Path.Combine(_tempDir, "private_keys");
		Directory.CreateDirectory(keyDir);
		string keyPath = Path.Combine(keyDir, "AuthKey_ABC123.p8");
		byte[] developerKey = [9, 9, 9, 9];
		await File.WriteAllBytesAsync(keyPath, developerKey, TestContext.CancellationToken).ConfigureAwait(false);
		byte[] runKey = [1, 2, 3];

		InstalledAppStoreConnectKey key = await _service.InstallAppStoreConnectKeyAsync(keyDir, runKey, "ABC123", TestContext.CancellationToken).ConfigureAwait(false);
		try
		{
			// altool reads the run's key during the upload.
			CollectionAssert.AreEqual(runKey, await File.ReadAllBytesAsync(keyPath, TestContext.CancellationToken).ConfigureAwait(false));
			if (uploadFails)
			{
				throw new InvalidOperationException("upload failed");
			}
		}
		catch (InvalidOperationException ex) when (uploadFails)
		{
			// The simulated upload failure; the restore in finally is what is under test.
			Assert.AreEqual("upload failed", ex.Message);
		}
		finally
		{
			IosService.RemoveAppStoreConnectKey(key);
		}

		Assert.IsTrue(File.Exists(keyPath));
		CollectionAssert.AreEqual(developerKey, await File.ReadAllBytesAsync(keyPath, TestContext.CancellationToken).ConfigureAwait(false));
	}

	[TestMethod]
	public void AppStoreConnectKey_DefaultDirectory_IsWhereAltoolLooks()
	{
		string expected = Path.Combine(".appstoreconnect", "private_keys");
		Assert.IsTrue(
			IosService.DefaultAppStoreConnectKeyDirectory.EndsWith(expected, StringComparison.Ordinal),
			IosService.DefaultAppStoreConnectKeyDirectory);
	}

	[TestMethod]
	public async Task AppStoreConnectKey_ExistingSameKey_IsLeftInPlace()
	{
		string keyDir = Path.Combine(_tempDir, "private_keys");
		Directory.CreateDirectory(keyDir);
		string keyPath = Path.Combine(keyDir, "AuthKey_ABC123.p8");
		byte[] sameKey = [1, 2, 3];
		await File.WriteAllBytesAsync(keyPath, sameKey, TestContext.CancellationToken).ConfigureAwait(false);

		InstalledAppStoreConnectKey key = await _service.InstallAppStoreConnectKeyAsync(keyDir, sameKey, "ABC123", TestContext.CancellationToken).ConfigureAwait(false);
		IosService.RemoveAppStoreConnectKey(key);

		CollectionAssert.AreEqual(sameKey, await File.ReadAllBytesAsync(keyPath, TestContext.CancellationToken).ConfigureAwait(false));
	}

	[TestMethod]
	public void LocateIpas_FindsArchiveUnderHeadBin()
	{
		string head = CreateHead("MyApp.iOS");
		string ipa = Path.Combine(_tempDir, "MyApp.iOS", "bin", "Release", "net10.0-ios", "ios-arm64", "publish", "MyApp.ipa");
		Directory.CreateDirectory(Path.GetDirectoryName(ipa)!);
		File.WriteAllText(ipa, "archive");

		_dotNetService.GetIosHeads(_tempDir).Returns([head]);

		IReadOnlyList<string> located = _service.LocateIpas(new IosUploadOptions
		{
			WorkingDirectory = _tempDir,
		});

		Assert.AreEqual(1, located.Count);
		Assert.AreEqual(ipa, located[0]);
	}

	[TestMethod]
	public void LocateIpas_NoArchiveUnderAnyHead_ThrowsNamingTheHeads()
	{
		string head = CreateHead("MyApp.iOS");
		_dotNetService.GetIosHeads(_tempDir).Returns([head]);

		InvalidOperationException ex = Assert.ThrowsExactly<InvalidOperationException>(() => _service.LocateIpas(new IosUploadOptions
		{
			WorkingDirectory = _tempDir,
		}));

		StringAssert.Contains(ex.Message, head);
		StringAssert.Contains(ex.Message, Path.Combine(_tempDir, "MyApp.iOS", "bin"));
	}

	[TestMethod]
	public void LocateIpas_NoHeads_Throws()
	{
		_dotNetService.GetIosHeads(_tempDir).Returns([]);

		Assert.ThrowsExactly<InvalidOperationException>(() => _service.LocateIpas(new IosUploadOptions
		{
			WorkingDirectory = _tempDir,
		}));
	}

	// Relative --project resolves against the workspace, not the process directory

	private const string RelativeHead = "src/MyApp.iOS/MyApp.iOS.csproj";

	private string CreateHeadUnderSrc()
	{
		string headDir = Path.Combine(_tempDir, "src", "MyApp.iOS");
		Directory.CreateDirectory(headDir);
		string head = Path.Combine(headDir, "MyApp.iOS.csproj");
		File.WriteAllText(head, "<Project><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");
		return head;
	}

	[TestMethod]
	public void ResolveHeads_RelativeProject_ResolvesUnderWorkspace()
	{
		string head = CreateHeadUnderSrc();
		File.WriteAllText(Path.Combine(Path.GetDirectoryName(head)!, "Info.plist"), "<plist />");
		Assert.AreNotEqual(Path.GetFullPath(_tempDir), Path.GetFullPath(Directory.GetCurrentDirectory()));

		IReadOnlyList<string> heads = _service.ResolveHeads(_tempDir, RelativeHead);

		Assert.AreEqual(1, heads.Count);
		Assert.AreEqual(Path.GetFullPath(head), heads[0]);
		Assert.AreEqual(Path.Combine(Path.GetDirectoryName(head)!, "Info.plist"), IosService.ResolveInfoPlist(heads[0]));
		Assert.AreEqual("net10.0-ios", IosService.ResolveIosFramework(heads[0]));
		_dotNetService.DidNotReceive().GetIosHeads(Arg.Any<string>());
	}

	[TestMethod]
	public void LocateIpas_RelativeProject_FindsArchiveUnderWorkspace()
	{
		CreateHeadUnderSrc();
		string ipa = Path.Combine(_tempDir, "src", "MyApp.iOS", "bin", "Release", "net10.0-ios", "ios-arm64", "publish", "MyApp.ipa");
		Directory.CreateDirectory(Path.GetDirectoryName(ipa)!);
		File.WriteAllText(ipa, "archive");

		IReadOnlyList<string> located = _service.LocateIpas(new IosUploadOptions
		{
			WorkingDirectory = _tempDir,
			Project = RelativeHead,
		});

		Assert.AreEqual(1, located.Count);
		Assert.AreEqual(Path.GetFullPath(ipa), Path.GetFullPath(located[0]));
	}

	[TestMethod]
	public async Task ArchiveAsync_RelativeProject_FindsIpaUnderWorkspace()
	{
		CreateHeadUnderSrc();
		string ipa = Path.Combine(_tempDir, "src", "MyApp.iOS", "bin", "Release", "net10.0-ios", "ios-arm64", "publish", "MyApp.ipa");
		Directory.CreateDirectory(Path.GetDirectoryName(ipa)!);
		await File.WriteAllTextAsync(ipa, "archive", TestContext.CancellationToken).ConfigureAwait(false);

		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		string produced = await _service.ArchiveAsync(ArchiveOpts(_tempDir, RelativeHead, "net10.0-ios"), TestContext.CancellationToken).ConfigureAwait(false);

		Assert.AreEqual(Path.GetFullPath(ipa), Path.GetFullPath(produced));
	}

	[TestMethod]
	public async Task PackageAsync_DryRunRelativeProject_ReportsHeadAndFrameworkFromWorkspace()
	{
		string head = CreateHeadUnderSrc();
		Assert.AreNotEqual(Path.GetFullPath(_tempDir), Path.GetFullPath(Directory.GetCurrentDirectory()));
		RecordingBuildLogger logger = new();
		IosService service = new(_dotNetService, _processRunner, logger);

		IosPackageResult result = await service.PackageAsync(new IosPackageOptions
		{
			WorkingDirectory = _tempDir,
			Project = RelativeHead,
			ShortVersion = "1.0.0",
			SigningAvailable = true,
			DryRun = true,
		}, TestContext.CancellationToken).ConfigureAwait(false);

		Assert.IsTrue(result.Success);
		Assert.IsTrue(result.Skipped);
		await AssertNoProcessStartedAsync().ConfigureAwait(false);
		string packageLine = logger.Infos.Single(m => m.Contains("Would package", StringComparison.Ordinal));
		Assert.Contains(Path.GetFullPath(head), packageLine);
		Assert.Contains("net10.0-ios", packageLine);
		Assert.DoesNotContain("no iOS target framework found", packageLine);
	}

	// ArchiveAsync — command-string construction

	private static IosArchiveOptions ArchiveOpts(string workingDirectory, string head, string? framework, string codesignKey = "key", string provisionName = "profile") => new()
	{
		WorkingDirectory = workingDirectory,
		ProjectPath = head,
		RuntimeIdentifier = "ios-arm64",
		Configuration = "Release",
		Framework = framework,
		CodesignKey = codesignKey,
		ProvisionName = provisionName,
	};

	[TestMethod]
	public async Task ArchiveAsync_BuildsSignedPublishArgs_AndReturnsIpa()
	{
		string head = CreateHead("MyApp.iOS");
		string ipa = Path.Combine(_tempDir, "MyApp.iOS", "bin", "Release", "net10.0-ios", "ios-arm64", "publish", "MyApp.ipa");
		Directory.CreateDirectory(Path.GetDirectoryName(ipa)!);
		await File.WriteAllTextAsync(ipa, "archive").ConfigureAwait(false);

		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		string produced = await _service.ArchiveAsync(ArchiveOpts(_tempDir, head, "net10.0-ios", "Apple Distribution: ktsu", "ktsu profile")).ConfigureAwait(false);

		Assert.AreEqual(ipa, produced);
		await _processRunner.Received(1).RunWithCallbackAsync(
			"dotnet",
			ArgMatch.NotNull<string>(a =>
				a.Contains("publish") &&
				a.Contains("--configuration Release") &&
				a.Contains("-f net10.0-ios") &&
				a.Contains("-p:RuntimeIdentifier=ios-arm64") &&
				a.Contains("-p:ArchiveOnBuild=true") &&
				a.Contains("-p:BuildIpa=true") &&
				a.Contains("-p:CodesignKey=\"Apple Distribution: ktsu\"") &&
				a.Contains("-p:CodesignProvision=\"ktsu profile\"")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task ArchiveAsync_SigningValuesWithCommaOrSemicolon_ReachMsBuildEscaped()
	{
		string head = CreateHead("MyApp.iOS");
		string ipa = Path.Combine(_tempDir, "MyApp.iOS", "bin", "Release", "net10.0-ios", "ios-arm64", "publish", "MyApp.ipa");
		Directory.CreateDirectory(Path.GetDirectoryName(ipa)!);
		await File.WriteAllTextAsync(ipa, "archive").ConfigureAwait(false);

		string? captured = null;
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Do<string>(a => captured = a), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.ArchiveAsync(ArchiveOpts(_tempDir, head, "net10.0-ios", "Apple Distribution: Acme, Inc. (ABCDE12345)", "Acme;App 100%"), TestContext.CancellationToken).ConfigureAwait(false);

		// The process runner splits the string into argv, so assert on the elements MSBuild
		// receives: each property is one element, with ',' ';' and '%' MSBuild-escaped so
		// MSBuild neither splits the value (MSB1006) nor unescapes it into something else.
		Assert.IsNotNull(captured);
		List<string> argv = KtsuBuild.Utilities.CommandLineArguments.Split(captured);
		CollectionAssert.Contains(argv, "-p:CodesignKey=Apple Distribution: Acme%2C Inc. (ABCDE12345)");
		CollectionAssert.Contains(argv, "-p:CodesignProvision=Acme%3BApp 100%25");
	}

	[TestMethod]
	[DataRow("Apple Distribution: ktsu", "Apple Distribution: ktsu")]
	[DataRow("Acme, Inc.", "Acme%2C Inc.")]
	[DataRow("a;b", "a%3Bb")]
	[DataRow("100%", "100%25")]
	[DataRow("%3B", "%253B")]
	public void EscapeMsBuildPropertyValue_EscapesSeparatorsAndPercent(string value, string expected) =>
		Assert.AreEqual(expected, IosService.EscapeMsBuildPropertyValue(value));

	[TestMethod]
	public async Task ArchiveAsync_WithBundleId_PassesApplicationId()
	{
		string head = CreateHead("MyApp.iOS");
		string ipa = Path.Combine(_tempDir, "MyApp.iOS", "bin", "MyApp.ipa");
		Directory.CreateDirectory(Path.GetDirectoryName(ipa)!);
		await File.WriteAllTextAsync(ipa, "archive", TestContext.CancellationToken).ConfigureAwait(false);

		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		IosArchiveOptions options = ArchiveOpts(_tempDir, head, "net10.0-ios");
		options.BundleId = "com.example.app.beta";
		await _service.ArchiveAsync(options, TestContext.CancellationToken).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync(
			"dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("-p:ApplicationId=com.example.app.beta")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task ArchiveAsync_WithoutBundleId_LeavesApplicationIdToTheProject()
	{
		string head = CreateHead("MyApp.iOS");
		string ipa = Path.Combine(_tempDir, "MyApp.iOS", "bin", "MyApp.ipa");
		Directory.CreateDirectory(Path.GetDirectoryName(ipa)!);
		await File.WriteAllTextAsync(ipa, "archive", TestContext.CancellationToken).ConfigureAwait(false);

		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		IosArchiveOptions options = ArchiveOpts(_tempDir, head, "net10.0-ios");
		await _service.ArchiveAsync(options, TestContext.CancellationToken).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync(
			"dotnet",
			ArgMatch.NotNull<string>(a => !a.Contains("ApplicationId")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task ArchiveAsync_OmitsFrameworkFlag_WhenFrameworkNull()
	{
		string head = CreateHead("MyApp.iOS");
		string ipa = Path.Combine(_tempDir, "MyApp.iOS", "bin", "MyApp.ipa");
		Directory.CreateDirectory(Path.GetDirectoryName(ipa)!);
		await File.WriteAllTextAsync(ipa, "archive").ConfigureAwait(false);

		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.ArchiveAsync(ArchiveOpts(_tempDir, head, framework: null)).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync(
			"dotnet",
			ArgMatch.NotNull<string>(a => !a.Contains(" -f ")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task ArchiveAsync_NonZeroExit_Throws()
	{
		string head = CreateHead("MyApp.iOS");
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(1);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.ArchiveAsync(ArchiveOpts(_tempDir, head, framework: null))).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task ArchiveAsync_NoIpaProduced_Throws()
	{
		string head = CreateHead("MyApp.iOS");
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.ArchiveAsync(ArchiveOpts(_tempDir, head, framework: null))).ConfigureAwait(false);
	}

	// StampVersionAsync

	[TestMethod]
	public async Task StampVersionAsync_SetsBothKeys_WhenPresent()
	{
		string plist = Path.Combine(_tempDir, "Info.plist");
		await File.WriteAllTextAsync(plist, "<plist/>").ConfigureAwait(false);

		// Set succeeds, so the Add fallback is never reached.
		_processRunner.RunAsync("/usr/libexec/PlistBuddy", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult());

		await _service.StampVersionAsync(plist, "1.2.3", "42").ConfigureAwait(false);

		await _processRunner.Received(1).RunAsync(
			"/usr/libexec/PlistBuddy",
			ArgMatch.NotNull<string>(a => a.Contains("Set :CFBundleShortVersionString 1.2.3")),
			Arg.Any<string?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
		await _processRunner.Received(1).RunAsync(
			"/usr/libexec/PlistBuddy",
			ArgMatch.NotNull<string>(a => a.Contains("Set :CFBundleVersion 42")),
			Arg.Any<string?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);

		// Both keys exist, so no Add is issued.
		await _processRunner.DidNotReceive().RunWithCallbackAsync(
			"/usr/libexec/PlistBuddy", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task StampVersionAsync_AddsKey_WhenSetFails()
	{
		string plist = Path.Combine(_tempDir, "Info.plist");
		await File.WriteAllTextAsync(plist, "<plist/>").ConfigureAwait(false);

		// Set fails ("Does Not Exist"), so the service falls back to Add.
		_processRunner.RunAsync("/usr/libexec/PlistBuddy", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.FailureResult());
		_processRunner.RunWithCallbackAsync("/usr/libexec/PlistBuddy", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.StampVersionAsync(plist, "1.2.3", "42").ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync(
			"/usr/libexec/PlistBuddy",
			ArgMatch.NotNull<string>(a => a.Contains("Add :CFBundleShortVersionString string 1.2.3")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
		await _processRunner.Received(1).RunWithCallbackAsync(
			"/usr/libexec/PlistBuddy",
			ArgMatch.NotNull<string>(a => a.Contains("Add :CFBundleVersion string 42")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	// ProvisionToolchainAsync

	[TestMethod]
	public async Task ProvisionToolchainAsync_EmptyPins_MakesNoProcessCalls()
	{
		await _service.ProvisionToolchainAsync(string.Empty, string.Empty).ConfigureAwait(false);

		await _processRunner.DidNotReceive().RunWithCallbackAsync(
			Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
		await _processRunner.DidNotReceive().RunAsync(
			Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task ProvisionToolchainAsync_WorkloadPin_InstallsViaRollbackFile()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		// No Xcode pin, so only the workload install runs (Xcode selection touches /Applications).
		await _service.ProvisionToolchainAsync(string.Empty, "26.2.10233/10.0.100").ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync(
			"dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("workload install ios --from-rollback-file")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	// SignAndArchiveHeadsAsync — the signing material is torn down after archiving (#177)

	private const string LoginKeychain = "/Users/me/Library/Keychains/login.keychain-db";

	private List<string[]> ArrangeSecurityForTeardown()
	{
		List<string[]> securityCalls = [];
		_processRunner.RunWithCallbackAsync("security", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(callInfo =>
			{
				securityCalls.Add([.. callInfo.ArgAt<IReadOnlyList<string>>(1)]);
				return 0;
			});
		_processRunner.RunAsync("security", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(callInfo =>
			{
				string[] arguments = [.. callInfo.ArgAt<IReadOnlyList<string>>(1)];
				securityCalls.Add(arguments);
				string output = arguments is ["default-keychain"] ? $"    \"{LoginKeychain}\"\n" : string.Empty;

				// The `security import` succeeds directly, so no openssl transcode runs.
				return new ProcessResult { ExitCode = 0, StandardOutput = output, StandardError = string.Empty };
			});
		return securityCalls;
	}

	private IosService CreateServiceWithProfilesIn(string profilesDir) =>
		new(_dotNetService, _processRunner, new MockBuildLogger()) { ProvisioningProfilesDirectory = profilesDir };

	private IosPackageOptions SigningOptions() => new()
	{
		WorkingDirectory = _tempDir,
		ShortVersion = "1.0.0",
		CertificateP12Base64 = Convert.ToBase64String([1, 2, 3]),
		ProvisioningProfileBase64 = Convert.ToBase64String([4, 5, 6]),
		CertificatePassword = "cert",
		KeychainPassword = "kc",
	};

	private static void AssertTornDown(List<string[]> securityCalls, string profilesDir)
	{
		// The host's default keychain is recorded before the signing keychain replaces it.
		int recorded = securityCalls.FindIndex(c => c is ["default-keychain"]);
		int created = securityCalls.FindIndex(c => c.Length > 0 && c[0] == "create-keychain");
		Assert.IsTrue(recorded >= 0 && recorded < created, "The previous default keychain must be read before create-keychain.");

		// A stale signing keychain is deleted before creating a fresh one.
		int staleDelete = securityCalls.FindIndex(c => c is ["delete-keychain", "build.keychain"]);
		Assert.IsTrue(staleDelete >= 0 && staleDelete < created, "A stale build.keychain must be deleted before create-keychain.");

		// After archiving: the previous default comes back, and the signing keychain is deleted.
		int restored = securityCalls.FindIndex(c => c is ["default-keychain", "-s", LoginKeychain]);
		int deleted = securityCalls.FindLastIndex(c => c is ["delete-keychain", "build.keychain"]);
		Assert.IsGreaterThan(created, restored, "The previous default keychain must be restored after signing.");
		Assert.IsGreaterThan(created, deleted, "build.keychain must be deleted after signing.");

		Assert.IsFalse(File.Exists(Path.Combine(profilesDir, IosService.ProvisioningProfileFileName)), "The installed provisioning profile must be deleted.");
	}

	[TestMethod]
	public async Task SignAndArchiveHeadsAsync_ArchiveSucceeds_TearsDownKeychainAndProfile()
	{
		List<string[]> securityCalls = ArrangeSecurityForTeardown();
		string profilesDir = Path.Combine(_tempDir, "profiles");
		string head = Path.Combine(_tempDir, "MyApp.iOS", "MyApp.iOS.csproj");
		string ipa = Path.Combine(_tempDir, "MyApp.iOS", "bin", "MyApp.ipa");
		Directory.CreateDirectory(Path.GetDirectoryName(ipa)!);
		await File.WriteAllTextAsync(ipa, "ipa", TestContext.CancellationToken).ConfigureAwait(false);
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		List<string> ipas = await CreateServiceWithProfilesIn(profilesDir)
			.SignAndArchiveHeadsAsync(SigningOptions(), [head], TestContext.CancellationToken).ConfigureAwait(false);

		CollectionAssert.AreEqual(new[] { ipa }, ipas);
		AssertTornDown(securityCalls, profilesDir);
	}

	[TestMethod]
	public async Task SignAndArchiveHeadsAsync_ArchiveFails_TearsDownAndKeepsTheArchiveError()
	{
		List<string[]> securityCalls = ArrangeSecurityForTeardown();
		string profilesDir = Path.Combine(_tempDir, "profiles");
		string head = Path.Combine(_tempDir, "MyApp.iOS", "MyApp.iOS.csproj");
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(1);

		InvalidOperationException ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => CreateServiceWithProfilesIn(profilesDir).SignAndArchiveHeadsAsync(SigningOptions(), [head], TestContext.CancellationToken)).ConfigureAwait(false);

		StringAssert.Contains(ex.Message, "iOS archive failed");
		AssertTornDown(securityCalls, profilesDir);
	}

	[TestMethod]
	public async Task SignAndArchiveHeadsAsync_SigningSetupFails_StillDeletesTheKeychain()
	{
		List<string[]> securityCalls = ArrangeSecurityForTeardown();
		_processRunner.RunWithCallbackAsync("security", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(callInfo =>
			{
				string[] arguments = [.. callInfo.ArgAt<IReadOnlyList<string>>(1)];
				securityCalls.Add(arguments);
				return arguments[0] == "set-key-partition-list" ? 1 : 0;
			});
		string profilesDir = Path.Combine(_tempDir, "profiles");

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => CreateServiceWithProfilesIn(profilesDir).SignAndArchiveHeadsAsync(SigningOptions(), [Path.Combine(_tempDir, "x.csproj")], TestContext.CancellationToken)).ConfigureAwait(false);

		Assert.IsTrue(securityCalls.Any(c => c is ["default-keychain", "-s", LoginKeychain]));
		Assert.IsTrue(securityCalls.Last() is ["delete-keychain", "build.keychain"]);
		await _processRunner.DidNotReceive().RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task SignAndArchiveHeadsAsync_StaleSigningKeychainWasDefault_DoesNotRestoreIt()
	{
		List<string[]> securityCalls = [];
		_processRunner.RunWithCallbackAsync("security", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);
		_processRunner.RunAsync("security", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(callInfo =>
			{
				string[] arguments = [.. callInfo.ArgAt<IReadOnlyList<string>>(1)];
				securityCalls.Add(arguments);
				string output = arguments is ["default-keychain"] ? "    \"/Users/me/Library/Keychains/build.keychain-db\"\n" : string.Empty;
				return new ProcessResult { ExitCode = 0, StandardOutput = output, StandardError = string.Empty };
			});
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(1);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => CreateServiceWithProfilesIn(Path.Combine(_tempDir, "profiles")).SignAndArchiveHeadsAsync(SigningOptions(), [Path.Combine(_tempDir, "x.csproj")], TestContext.CancellationToken)).ConfigureAwait(false);

		Assert.IsFalse(securityCalls.Any(c => c.Length == 3 && c[0] == "default-keychain"), "A stale build.keychain must not be restored as the default.");
		Assert.IsTrue(securityCalls.Last() is ["delete-keychain", "build.keychain"]);
	}

	[TestMethod]
	[DataRow("    \"/Users/me/Library/Keychains/login.keychain-db\"\n", "/Users/me/Library/Keychains/login.keychain-db")]
	[DataRow("\"/Library/Keychains/My Keys.keychain\"", "/Library/Keychains/My Keys.keychain")]
	[DataRow("", null)]
	[DataRow("   \n", null)]
	public void ParseKeychainPath_ReadsTheQuotedPath(string output, string? expected) =>
		Assert.AreEqual(expected, IosService.ParseKeychainPath(output));

	// SetupSigningAsync — empty certificate

	[TestMethod]
	public async Task SetupSigningAsync_EmptyCertificate_Throws()
	{
		// The keychain steps succeed (default mock), then the empty cert fails the decode.
		_processRunner.RunWithCallbackAsync("security", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.SetupSigningAsync(new IosPackageOptions
			{
				WorkingDirectory = _tempDir,
				ShortVersion = "1.0.0",
				CertificateP12Base64 = string.Empty,
			})).ConfigureAwait(false);
	}

	// SetupSigningAsync — secret passwords stay one argument each

	[TestMethod]
	[DataRow("ab\"cd")]
	[DataRow("abc\\")]
	[DataRow("pass word \\\" x")]
	public async Task SetupSigningAsync_PassesEachPasswordAsOneArgument(string password)
	{
		List<(string FileName, string[] Arguments)> calls = [];
		_processRunner.RunWithCallbackAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(callInfo =>
			{
				string[] arguments = [.. callInfo.ArgAt<IReadOnlyList<string>>(1)];
				calls.Add((callInfo.ArgAt<string>(0), arguments));

				// Stop at the partition list, before the profile is written under the user's home.
				return arguments[0] == "set-key-partition-list" ? 1 : 0;
			});

		// The direct import fails, so the openssl transcode and the second import run too.
		_processRunner.RunAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(callInfo =>
			{
				calls.Add((callInfo.ArgAt<string>(0), [.. callInfo.ArgAt<IReadOnlyList<string>>(1)]));
				return new ProcessResult { ExitCode = 1, StandardOutput = string.Empty, StandardError = string.Empty };
			});
		_processRunner.RunAsync("brew", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(new ProcessResult { ExitCode = 1, StandardOutput = string.Empty, StandardError = string.Empty });

		InvalidOperationException ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.SetupSigningAsync(new IosPackageOptions
			{
				WorkingDirectory = _tempDir,
				ShortVersion = "1.0.0",
				CertificateP12Base64 = Convert.ToBase64String([1, 2, 3]),
				ProvisioningProfileBase64 = Convert.ToBase64String([4, 5, 6]),
				CertificatePassword = password,
				KeychainPassword = password,
			}, TestContext.CancellationToken)).ConfigureAwait(false);
		StringAssert.Contains(ex.Message, "partition list");

		string[] Find(string first, int occurrence = 0) => calls.Where(c => c.Arguments[0] == first).Select(c => c.Arguments).ElementAt(occurrence);

		CollectionAssert.AreEqual(new[] { "create-keychain", "-p", password, "build.keychain" }, Find("create-keychain"));
		CollectionAssert.AreEqual(new[] { "unlock-keychain", "-p", password, "build.keychain" }, Find("unlock-keychain"));
		for (int i = 0; i < 2; i++)
		{
			string[] import = Find("import", i);
			Assert.HasCount(12, import);
			CollectionAssert.AreEqual(new[] { "-P", password, "-T", "/usr/bin/codesign", "-T", "/usr/bin/security" }, import[6..]);
		}

		string[] read = Find("pkcs12", 0);
		Assert.AreEqual("pass:" + password, read[Array.IndexOf(read, "-passin") + 1]);
		string[] write = Find("pkcs12", 1);
		Assert.AreEqual("pass:" + password, write[^1]);
		Assert.AreEqual("-passout", write[^2]);
		CollectionAssert.AreEqual(new[] { "-k", password, "build.keychain" }, Find("set-key-partition-list")[^3..]);
	}

	// Static helpers

	[TestMethod]
	public void ResolveIosFramework_ReturnsIosTfm()
	{
		string head = Path.Combine(_tempDir, "MyApp.iOS.csproj");
		File.WriteAllText(head, "<Project><PropertyGroup><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");

		Assert.AreEqual("net10.0-ios", IosService.ResolveIosFramework(head));
	}

	[TestMethod]
	public void ResolveIosFramework_MultiTarget_PicksIosTfm()
	{
		string head = Path.Combine(_tempDir, "MyApp.csproj");
		File.WriteAllText(head, "<Project><PropertyGroup><TargetFrameworks>net10.0;net10.0-ios</TargetFrameworks></PropertyGroup></Project>");

		Assert.AreEqual("net10.0-ios", IosService.ResolveIosFramework(head));
	}

	[TestMethod]
	public void ResolveIosFramework_NoIosTfm_ReturnsNull()
	{
		string head = Path.Combine(_tempDir, "MyLib.csproj");
		File.WriteAllText(head, "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		Assert.IsNull(IosService.ResolveIosFramework(head));
	}

	[TestMethod]
	public void ResolveInfoPlist_FindsPlistNextToProject()
	{
		string headDir = Path.Combine(_tempDir, "MyApp.iOS");
		Directory.CreateDirectory(headDir);
		string head = Path.Combine(headDir, "MyApp.iOS.csproj");
		File.WriteAllText(head, "<Project />");
		string plist = Path.Combine(headDir, "Info.plist");
		File.WriteAllText(plist, "<plist/>");

		Assert.AreEqual(plist, IosService.ResolveInfoPlist(head));
	}

	[TestMethod]
	public void ResolveInfoPlist_NoPlist_ReturnsNull()
	{
		string headDir = Path.Combine(_tempDir, "MyApp.iOS");
		Directory.CreateDirectory(headDir);
		string head = Path.Combine(headDir, "MyApp.iOS.csproj");
		File.WriteAllText(head, "<Project />");

		Assert.IsNull(IosService.ResolveInfoPlist(head));
	}

	[TestMethod]
	public void FindIpa_LocatesArchive()
	{
		string binDir = Path.Combine(_tempDir, "bin", "Release");
		Directory.CreateDirectory(binDir);
		string ipa = Path.Combine(binDir, "MyApp.ipa");
		File.WriteAllText(ipa, "archive");

		Assert.AreEqual(ipa, IosService.FindIpa(Path.Combine(_tempDir, "bin")));
	}

	[TestMethod]
	public void FindIpa_MissingRoot_ReturnsNull() =>
		Assert.IsNull(IosService.FindIpa(Path.Combine(_tempDir, "does-not-exist")));

	// Creates an iOS head project file and returns its path.
	private string CreateHead(string name)
	{
		string headDir = Path.Combine(_tempDir, name);
		Directory.CreateDirectory(headDir);
		string head = Path.Combine(headDir, $"{name}.csproj");
		File.WriteAllText(head, "<Project><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");
		return head;
	}

	// Xcode selection (#353): the pin names one Xcode exactly, and the machine-wide selection is
	// put back afterwards.

	internal const string HostDeveloperDirectory = "/Applications/Xcode_15.4.app/Contents/Developer";

	internal static string CreateFakeXcodes(string root, params string[] names)
	{
		string applications = Path.Combine(root, "Applications");
		foreach (string name in names)
		{
			Directory.CreateDirectory(Path.Combine(applications, name, "Contents", "Developer", "Platforms", "MacOSX.platform", "Developer", "SDKs", "MacOSX.sdk"));
		}

		return applications;
	}

	// readlink resolves each path to itself, xcode-select -p reports the host's Xcode, and every
	// sudo xcode-select -s succeeds and is recorded in order.
	internal static List<string> ArrangeXcodeSelect(IProcessRunner processRunner, string? hostDeveloperDirectory = HostDeveloperDirectory)
	{
		List<string> selections = [];
		processRunner.RunAsync("readlink", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(callInfo => TestHelpers.SuccessResult(callInfo.ArgAt<string>(1)[4..^1]));
		processRunner.RunAsync("xcode-select", "-p", Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(hostDeveloperDirectory is null ? TestHelpers.FailureResult() : TestHelpers.SuccessResult(hostDeveloperDirectory + "\n"));
		processRunner.RunWithCallbackAsync("sudo", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(callInfo =>
			{
				selections.Add(callInfo.ArgAt<string>(1));
				return 0;
			});
		return selections;
	}

	[TestMethod]
	[DataRow("26.0", "Xcode_26.0.app,Xcode_26.0.1.app,Xcode_26.1_beta.app", "Xcode_26.0.app")]
	[DataRow("26.0", "Xcode_26.0.1.app,Xcode_26.0.app", "Xcode_26.0.app")]
	[DataRow("26.0", "Xcode_26.0.0.app,Xcode_26.0.1.app", "Xcode_26.0.0.app")]
	[DataRow("26.0", "Xcode_26.0.0.app,Xcode_26.0.app", "Xcode_26.0.app,Xcode_26.0.0.app")]
	[DataRow("26.1", "Xcode_26.1_beta.app,Xcode_26.10.app", "")]
	[DataRow("26.0.1", "Xcode_26.0.1.app,Xcode_26.0.app", "Xcode_26.0.1.app")]
	public void MatchPinnedXcodes_MatchesThePinExactly(string pin, string present, string expected)
	{
		ArgumentNullException.ThrowIfNull(present);
		IEnumerable<string> directories = present.Split(',').Select(name => $"/Applications/{name}");

		IReadOnlyList<string> matched = IosService.MatchPinnedXcodes(directories, pin);

		Assert.AreEqual(expected, string.Join(",", matched.Select(Path.GetFileName)));
	}

	[TestMethod]
	public async Task ProvisionToolchainAsync_PatchReleaseAlsoPresent_SelectsTheExactXcode()
	{
		List<string> selections = ArrangeXcodeSelect(_processRunner);
		_service.ApplicationsDirectory = CreateFakeXcodes(_tempDir, "Xcode_26.0.1.app", "Xcode_26.0.app");

		await _service.ProvisionToolchainAsync("26.0", string.Empty, TestContext.CancellationToken).ConfigureAwait(false);

		Assert.HasCount(1, selections);
		StringAssert.Contains(selections[0], Path.Combine("Xcode_26.0.app", "Contents", "Developer"));
	}

	[TestMethod]
	public async Task ProvisionToolchainAsync_OnlyABetaStartsWithThePin_FailsAndNamesIt()
	{
		List<string> selections = ArrangeXcodeSelect(_processRunner);
		_service.ApplicationsDirectory = CreateFakeXcodes(_tempDir, "Xcode_26.1_beta.app");

		InvalidOperationException ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.ProvisionToolchainAsync("26.1", string.Empty, TestContext.CancellationToken)).ConfigureAwait(false);

		StringAssert.Contains(ex.Message, "Xcode_26.1_beta.app");
		Assert.IsEmpty(selections);
	}

	[TestMethod]
	public async Task RestoreXcodeSelectionAsync_AfterSelecting_RestoresTheHostXcodeOnce()
	{
		List<string> selections = ArrangeXcodeSelect(_processRunner);
		_service.ApplicationsDirectory = CreateFakeXcodes(_tempDir, "Xcode_26.0.app");

		await _service.ProvisionToolchainAsync("26.0", string.Empty, TestContext.CancellationToken).ConfigureAwait(false);
		await _service.RestoreXcodeSelectionAsync().ConfigureAwait(false);
		await _service.RestoreXcodeSelectionAsync().ConfigureAwait(false);

		Assert.HasCount(2, selections);
		Assert.AreEqual($"xcode-select -s \"{HostDeveloperDirectory}\"", selections[1]);
	}

	[TestMethod]
	public async Task RestoreXcodeSelectionAsync_PinnedXcodeAlreadySelected_ChangesNothing()
	{
		_service.ApplicationsDirectory = CreateFakeXcodes(_tempDir, "Xcode_26.0.app");
		List<string> selections = ArrangeXcodeSelect(_processRunner, Path.Combine(_service.ApplicationsDirectory, "Xcode_26.0.app", "Contents", "Developer"));

		await _service.ProvisionToolchainAsync("26.0", string.Empty, TestContext.CancellationToken).ConfigureAwait(false);
		await _service.RestoreXcodeSelectionAsync().ConfigureAwait(false);

		Assert.IsEmpty(selections);
	}

	[TestMethod]
	public async Task ProvisionAndArchiveHeadsAsync_ArchiveFails_RestoresTheHostXcode()
	{
		ArrangeSecurityForTeardown();
		List<string> selections = ArrangeXcodeSelect(_processRunner);
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(1);
		IosService service = CreateServiceWithProfilesIn(Path.Combine(_tempDir, "profiles"));
		service.ApplicationsDirectory = CreateFakeXcodes(_tempDir, "Xcode_26.0.app");
		IosPackageOptions options = SigningOptions();
		options.XcodeVersion = "26.0";

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => service.ProvisionAndArchiveHeadsAsync(options, [Path.Combine(_tempDir, "MyApp.iOS", "MyApp.iOS.csproj")], TestContext.CancellationToken)).ConfigureAwait(false);

		Assert.HasCount(2, selections);
		Assert.AreEqual($"xcode-select -s \"{HostDeveloperDirectory}\"", selections[1]);
	}
}
