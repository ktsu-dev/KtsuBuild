// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Tests.Publishing;

using KtsuBuild.Abstractions;
using KtsuBuild.Publishing;
using KtsuBuild.Tests.Helpers;
using KtsuBuild.Tests.Mocks;

using NSubstitute;

[TestClass]
public class GitHubServiceTests
{
	private IProcessRunner _processRunner = null!;
	private IGitService _gitService = null!;
	private GitHubService _service = null!;
	private string _tempDir = null!;

	[TestInitialize]
	public void Setup()
	{
		_processRunner = Substitute.For<IProcessRunner>();
		_gitService = Substitute.For<IGitService>();
		_service = new GitHubService(_processRunner, _gitService, new MockBuildLogger());
		_tempDir = TestHelpers.CreateTempDir("GitHubSvc");

		// Default setup for git identity and tag operations
		_gitService.SetIdentityAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.CompletedTask);
		_gitService.CreateAndPushTagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.CompletedTask);
	}

	[TestCleanup]
	public void Cleanup()
	{
		if (Directory.Exists(_tempDir))
		{
			Directory.Delete(_tempDir, recursive: true);
		}
	}

	// CreateReleaseAsync

	[TestMethod]
	public async Task CreateReleaseAsync_Success_CreatesTagAndRelease()
	{
		StubGh(0);

		ReleaseOptions options = CreateReleaseOptions();
		await _service.CreateReleaseAsync(options).ConfigureAwait(false);

		await _gitService.Received(1).CreateAndPushTagAsync(
			Arg.Any<string>(), "v1.0.0", "abc123", Arg.Any<string>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task CreateReleaseAsync_EmptyToken_KeepsExistingGH_TOKEN()
	{
		StubGh(0);
		string? original = Environment.GetEnvironmentVariable("GH_TOKEN");
		Environment.SetEnvironmentVariable("GH_TOKEN", "pre-existing-token");

		try
		{
			ReleaseOptions options = CreateReleaseOptions();
			options.GithubToken = string.Empty;
			await _service.CreateReleaseAsync(options).ConfigureAwait(false);

			Assert.AreEqual("pre-existing-token", Environment.GetEnvironmentVariable("GH_TOKEN"));
		}
		finally
		{
			Environment.SetEnvironmentVariable("GH_TOKEN", original);
		}
	}

	[TestMethod]
	public async Task CreateReleaseAsync_WithGenerateNotes_IncludesGenerateNotesFlag()
	{
		StubGh(0);

		ReleaseOptions options = CreateReleaseOptions();
		options.GenerateNotes = true;
		await _service.CreateReleaseAsync(options).ConfigureAwait(false);

		await ReceivedGhWith(1, a => a.Contains("--generate-notes")).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task CreateReleaseAsync_WithLatestChangelogFile_UsesLatestChangelog()
	{
		StubGh(0);

		string changelogFile = Path.Combine(_tempDir, "LATEST_CHANGELOG.md");
		await File.WriteAllTextAsync(changelogFile, "## Changes\n- Fix bug").ConfigureAwait(false);

		ReleaseOptions options = CreateReleaseOptions();
		options.LatestChangelogFile = changelogFile;
		await _service.CreateReleaseAsync(options).ConfigureAwait(false);

		await ReceivedGhWith(1, a => a.Contains("--notes-file")).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task CreateReleaseAsync_WithPrerelease_IncludesPrereleaseFlag()
	{
		StubGh(0);

		ReleaseOptions options = CreateReleaseOptions();
		options.IsPrerelease = true;
		await _service.CreateReleaseAsync(options).ConfigureAwait(false);

		await ReceivedGhWith(1, a => a.Contains("--prerelease")).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task CreateReleaseAsync_WithAssetFiles_IncludesAssetPaths()
	{
		StubGh(0);

		string assetFile = Path.Combine(_tempDir, "mypackage.nupkg");
		await File.WriteAllTextAsync(assetFile, "fake-package").ConfigureAwait(false);

		ReleaseOptions options = CreateReleaseOptions();
		options.AssetPaths = [assetFile];
		await _service.CreateReleaseAsync(options).ConfigureAwait(false);

		await ReceivedGhWith(1, a => a.Contains(assetFile)).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task CreateReleaseAsync_AssetPathContainingSpaces_IsPassedAsOneUnquotedArgument()
	{
		// The release command used to be flattened into a single string, wrapping any value
		// containing a space in quotes by hand. gh then received the quotes as part of the path and
		// could not find the file. Each argument now travels as its own value, so the path arrives
		// exactly as it is on disk — no quoting to add, and none to strip.
		StubGh(0);

		string spacedDir = Path.Combine(_tempDir, "release assets");
		Directory.CreateDirectory(spacedDir);
		string assetFile = Path.Combine(spacedDir, "my package.nupkg");
		await File.WriteAllTextAsync(assetFile, "fake-package").ConfigureAwait(false);

		ReleaseOptions options = CreateReleaseOptions();
		options.AssetPaths = [assetFile];
		await _service.CreateReleaseAsync(options).ConfigureAwait(false);

		await ReceivedGhWith(1, a => a.Contains(assetFile) && !a.Any(v => v.Contains('"'))).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task CreateReleaseAsync_Failure_ThrowsInvalidOperationException()
	{
		StubGh(1);

		ReleaseOptions options = CreateReleaseOptions();
		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.CreateReleaseAsync(options)).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task CreateReleaseAsync_Failure_DeletesThePushedTag()
	{
		StubGh(1);

		ReleaseOptions options = CreateReleaseOptions();
		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.CreateReleaseAsync(options)).ConfigureAwait(false);

		// A tag with no release makes a rerun skip this version, so it must not stay on origin
		await _gitService.Received(1).DeleteTagAsync(options.WorkingDirectory, "v1.0.0", Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task CreateReleaseAsync_GhThrows_DeletesThePushedTagAndRethrows()
	{
		_processRunner.RunWithCallbackAsync("gh", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns<int>(_ => throw new OperationCanceledException());

		ReleaseOptions options = CreateReleaseOptions();
		await Assert.ThrowsExactlyAsync<OperationCanceledException>(
			() => _service.CreateReleaseAsync(options)).ConfigureAwait(false);

		await _gitService.Received(1).DeleteTagAsync(options.WorkingDirectory, "v1.0.0", CancellationToken.None).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task CreateReleaseAsync_FailureAndTagDeleteFails_ReportsTheReleaseFailure()
	{
		StubGh(1);
		_gitService.DeleteTagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns<Task>(_ => throw new InvalidOperationException("delete failed"));

		ReleaseOptions options = CreateReleaseOptions();
		InvalidOperationException ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.CreateReleaseAsync(options)).ConfigureAwait(false);

		StringAssert.Contains(ex.Message, "Failed to create GitHub release");
	}

	[TestMethod]
	public async Task CreateReleaseAsync_Success_KeepsTheTag()
	{
		StubGh(0);

		await _service.CreateReleaseAsync(CreateReleaseOptions()).ConfigureAwait(false);

		await _gitService.DidNotReceive().DeleteTagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	/// <summary>Stubs the gh invocation, which takes its arguments as a list.</summary>
	private void StubGh(int exitCode) =>
		_processRunner.RunWithCallbackAsync("gh", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(exitCode);

	/// <summary>Asserts gh was invoked <paramref name="times"/> times with arguments satisfying the predicate.</summary>
	private Task<int> ReceivedGhWith(int times, Func<IReadOnlyList<string>, bool> predicate) =>
		_processRunner.Received(times).RunWithCallbackAsync("gh",
			ArgMatch.NotNull(predicate),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>());

	/// <summary>Asserts gh was not invoked at all.</summary>
	private Task<int> DidNotReceiveGh() =>
		_processRunner.DidNotReceive().RunWithCallbackAsync("gh",
			Arg.Any<IReadOnlyList<string>>(),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>());

	// UploadReleaseAssetsAsync

	[TestMethod]
	public async Task UploadReleaseAssetsAsync_NoAssets_ReturnsEarly()
	{
		await _service.UploadReleaseAssetsAsync("1.0.0", []).ConfigureAwait(false);

		await DidNotReceiveGh().ConfigureAwait(false);
	}

	[TestMethod]
	public async Task UploadReleaseAssetsAsync_WithAssets_UploadsEach()
	{
		StubGh(0);

		string asset1 = Path.Combine(_tempDir, "file1.nupkg");
		string asset2 = Path.Combine(_tempDir, "file2.nupkg");
		await File.WriteAllTextAsync(asset1, "pkg1").ConfigureAwait(false);
		await File.WriteAllTextAsync(asset2, "pkg2").ConfigureAwait(false);

		await _service.UploadReleaseAssetsAsync("1.0.0", [asset1, asset2]).ConfigureAwait(false);

		await ReceivedGhWith(2, a => a.Count == 4 && a[0] == "release" && a[1] == "upload" && a[2] == "v1.0.0").ConfigureAwait(false);
	}

	[TestMethod]
	public async Task UploadReleaseAssetsAsync_MissingAssetFile_SkipsIt()
	{
		await _service.UploadReleaseAssetsAsync("1.0.0", ["/nonexistent/file.nupkg"]).ConfigureAwait(false);

		await DidNotReceiveGh().ConfigureAwait(false);
	}

	[TestMethod]
	public async Task UploadReleaseAssetsAsync_UploadFailure_ContinuesWithNext()
	{
		StubGh(1);

		string asset = Path.Combine(_tempDir, "file.nupkg");
		await File.WriteAllTextAsync(asset, "pkg").ConfigureAwait(false);

		// Should not throw even on upload failure
		await _service.UploadReleaseAssetsAsync("1.0.0", [asset]).ConfigureAwait(false);

		// The failing upload was still attempted.
		await ReceivedGhWith(1, a => a.Count == 4 && a[0] == "release" && a[1] == "upload" && a[2] == "v1.0.0").ConfigureAwait(false);
	}

	// GetRepositoryInfoAsync

	[TestMethod]
	public async Task GetRepositoryInfoAsync_ValidJson_ReturnsRepositoryInfo()
	{
		string json = """{"owner":{"login":"ktsu-dev"},"nameWithOwner":"ktsu-dev/KtsuBuild","isFork":false}""";
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult(json));

		RepositoryInfo? info = await _service.GetRepositoryInfoAsync("/repo").ConfigureAwait(false);

		Assert.IsNotNull(info);
		Assert.AreEqual("ktsu-dev", info.Owner);
		Assert.AreEqual("KtsuBuild", info.Name);
		Assert.IsFalse(info.IsFork);
	}

	[TestMethod]
	public async Task GetRepositoryInfoAsync_FailedProcess_ReturnsNull()
	{
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.FailureResult());

		RepositoryInfo? info = await _service.GetRepositoryInfoAsync("/repo").ConfigureAwait(false);

		Assert.IsNull(info);
	}

	[TestMethod]
	public async Task GetRepositoryInfoAsync_InvalidJson_ReturnsNull()
	{
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult("not-json"));

		RepositoryInfo? info = await _service.GetRepositoryInfoAsync("/repo").ConfigureAwait(false);

		Assert.IsNull(info);
	}

	[TestMethod]
	public async Task GetRepositoryInfoAsync_EmptyOutput_ReturnsNull()
	{
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult(""));

		RepositoryInfo? info = await _service.GetRepositoryInfoAsync("/repo").ConfigureAwait(false);

		Assert.IsNull(info);
	}

	[TestMethod]
	public async Task GetRepositoryInfoAsync_ParsesNameFromNameWithOwner()
	{
		string json = """{"owner":{"login":"myorg"},"nameWithOwner":"myorg/my-repo","isFork":false}""";
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult(json));

		RepositoryInfo? info = await _service.GetRepositoryInfoAsync("/repo").ConfigureAwait(false);

		Assert.IsNotNull(info);
		Assert.AreEqual("my-repo", info.Name);
	}

	// IsOfficialRepositoryAsync

	[TestMethod]
	public async Task IsOfficialRepositoryAsync_OfficialRepo_ReturnsTrue()
	{
		string json = """{"owner":{"login":"ktsu-dev"},"nameWithOwner":"ktsu-dev/KtsuBuild","isFork":false}""";
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult(json));

		bool result = await _service.IsOfficialRepositoryAsync("/repo", "ktsu-dev").ConfigureAwait(false);

		Assert.IsTrue(result);
	}

	[TestMethod]
	public async Task IsOfficialRepositoryAsync_Fork_ReturnsFalse()
	{
		string json = """{"owner":{"login":"ktsu-dev"},"nameWithOwner":"ktsu-dev/KtsuBuild","isFork":true}""";
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult(json));

		bool result = await _service.IsOfficialRepositoryAsync("/repo", "ktsu-dev").ConfigureAwait(false);

		Assert.IsFalse(result);
	}

	[TestMethod]
	public async Task IsOfficialRepositoryAsync_WrongOwner_ReturnsFalse()
	{
		string json = """{"owner":{"login":"some-user"},"nameWithOwner":"some-user/KtsuBuild","isFork":false}""";
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult(json));

		bool result = await _service.IsOfficialRepositoryAsync("/repo", "ktsu-dev").ConfigureAwait(false);

		Assert.IsFalse(result);
	}

	[TestMethod]
	public async Task IsOfficialRepositoryAsync_NullRepoInfo_ReturnsFalse()
	{
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.FailureResult());

		bool result = await _service.IsOfficialRepositoryAsync("/repo", "ktsu-dev").ConfigureAwait(false);

		Assert.IsFalse(result);
	}

	[TestMethod]
	public async Task IsOfficialRepositoryAsync_CaseInsensitiveOwnerComparison()
	{
		string json = """{"owner":{"login":"Ktsu-Dev"},"nameWithOwner":"Ktsu-Dev/KtsuBuild","isFork":false}""";
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult(json));

		bool result = await _service.IsOfficialRepositoryAsync("/repo", "ktsu-dev").ConfigureAwait(false);

		Assert.IsTrue(result);
	}

	// SetRepositoryTopicsAsync

	[TestMethod]
	public async Task SetRepositoryTopicsAsync_Success_CallsGhApi()
	{
		string json = """{"owner":{"login":"ktsu-dev"},"nameWithOwner":"ktsu-dev/KtsuBuild","isFork":false}""";
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult(json));
		StubGh(0);

		await _service.SetRepositoryTopicsAsync("/repo", ["dotnet", "csharp"]).ConfigureAwait(false);

		await ReceivedGhWith(1, a => a.Contains("repos/ktsu-dev/KtsuBuild/topics") && a.Contains("names[]=dotnet") && a.Contains("names[]=csharp")).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task SetRepositoryTopicsAsync_EmptyTopics_SkipsApiCall()
	{
		await _service.SetRepositoryTopicsAsync("/repo", []).ConfigureAwait(false);

		await DidNotReceiveGh().ConfigureAwait(false);
	}

	[TestMethod]
	public async Task SetRepositoryTopicsAsync_FailedRepoInfo_LogsWarning()
	{
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.FailureResult());

		// Should not throw
		await _service.SetRepositoryTopicsAsync("/repo", ["dotnet"]).ConfigureAwait(false);

		await DidNotReceiveGh().ConfigureAwait(false);
	}

	[TestMethod]
	public async Task SetRepositoryTopicsAsync_ApiFailure_DoesNotThrow()
	{
		string json = """{"owner":{"login":"ktsu-dev"},"nameWithOwner":"ktsu-dev/KtsuBuild","isFork":false}""";
		_processRunner.RunAsync("gh", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(TestHelpers.SuccessResult(json));
		StubGh(1);

		// Should not throw even on API failure
		await _service.SetRepositoryTopicsAsync("/repo", ["dotnet"]).ConfigureAwait(false);

		// The failing topics call was still attempted.
		await ReceivedGhWith(1, a => a.Contains("repos/ktsu-dev/KtsuBuild/topics")).ConfigureAwait(false);
	}

	private ReleaseOptions CreateReleaseOptions() => new()
	{
		Version = "1.0.0",
		CommitHash = "abc123",
		GithubToken = "test-token",
		WorkingDirectory = _tempDir,
		GenerateNotes = false,
	};
}
