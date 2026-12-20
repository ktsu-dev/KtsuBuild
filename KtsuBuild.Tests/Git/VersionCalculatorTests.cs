// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Tests.Git;

using KtsuBuild.Abstractions;
using KtsuBuild.Git;
using KtsuBuild.Profile;
using KtsuBuild.Tests.Mocks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;

[TestClass]
public class VersionCalculatorTests
{
	private IGitService _gitService = null!;
	private IBuildLogger _logger = null!;
	private VersionCalculator _calculator = null!;

	[TestInitialize]
	public void Setup()
	{
		_gitService = Substitute.For<IGitService>();
		_logger = new MockBuildLogger();
		_calculator = new VersionCalculator(_gitService, _logger);
	}

	private void SetupGitServiceForVersion(string? lastTag, IReadOnlyList<string>? commitMessages = null)
	{
		if (lastTag is null)
		{
			_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IReadOnlyList<string>>([]));
		}
		else
		{
			_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IReadOnlyList<string>>([lastTag]));
			_gitService.GetTagCommitHashAsync(Arg.Any<string>(), Arg.Is(lastTag), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<string?>("aaa111"));
		}

		_gitService.GetFirstCommitAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult("000000"));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([.. (commitMessages ?? ["Some commit message"])
				.Select(static (s, i) => new CommitInfo { Hash = $"c{i}", Subject = s, Author = "developer" })]));
		_gitService.GetDiffAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult(string.Empty));
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_NoTags_UsesFallbackVersion()
	{
		// Arrange
		SetupGitServiceForVersion(null, ["Initial commit [patch]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.IsTrue(result.UsingFallbackTag);
		Assert.AreEqual("1.0.0", result.Version);
	}

	// firstCommit..HEAD leaves the root commit out (#352), so with no tags the commits and the diff
	// have to cover the whole history.
	[TestMethod]
	public async Task GetVersionInfoAsync_NoTags_AnalysesWholeHistoryIncludingRoot()
	{
		SetupGitServiceForVersion(null, ["Initial commit"]);

		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		Assert.AreEqual("abc123", result.CommitRange);
		await _gitService.Received().GetCommitsAsync("/repo", "abc123", Arg.Any<CancellationToken>()).ConfigureAwait(false);
		await _gitService.Received().GetDiffAsync("/repo", $"{CommitAnalyzer.EmptyTreeHash}..abc123", Arg.Any<string?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_WithTag_AnalysesFromTagCommit()
	{
		SetupGitServiceForVersion("v1.2.0", ["fix"]);

		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		Assert.AreEqual("aaa111..abc123", result.CommitRange);
		await _gitService.Received().GetDiffAsync("/repo", "aaa111..abc123", Arg.Any<string?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	[DataRow("New feature [minor]", "1.0.0", "1.0.0")]
	[DataRow("Breaking change [major]", "1.0.0", "1.0.0")]
	[DataRow("New feature [minor]", "0.1.0", "0.1.0")]
	public async Task GetVersionInfoAsync_NoTags_FirstReleaseIsInitialVersion(string commitMessage, string initialVersion, string expectedVersion)
	{
		// Arrange
		SetupGitServiceForVersion(null, [commitMessage]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123", initialVersion).ConfigureAwait(false);

		// Assert
		Assert.IsTrue(result.UsingFallbackTag);
		Assert.AreEqual(expectedVersion, result.Version);
		Assert.IsFalse(result.IsPrerelease);
	}

	[TestMethod]
	[DataRow("v1.3.0-pre.2", "New feature [minor]", "1.3.0")]
	[DataRow("v2.0.0-pre.1", "Breaking change [major]", "2.0.0")]
	[DataRow("v1.2.4-pre.3", "New feature [minor]", "1.3.0")]
	[DataRow("v1.3.0-pre.2", "Breaking change [major]", "2.0.0")]
	public async Task GetVersionInfoAsync_BumpFromPrerelease(string lastTag, string commitMessage, string expectedVersion)
	{
		// Arrange
		SetupGitServiceForVersion(lastTag, [commitMessage]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual(expectedVersion, result.Version);
		Assert.IsFalse(result.IsPrerelease);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_MajorBump()
	{
		// Arrange
		SetupGitServiceForVersion("v1.2.3", ["Breaking change [major]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("2.0.0", result.Version);
		Assert.AreEqual(2, result.Major);
		Assert.AreEqual(0, result.Minor);
		Assert.AreEqual(0, result.Patch);
		Assert.IsFalse(result.IsPrerelease);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_MinorBump()
	{
		// Arrange
		SetupGitServiceForVersion("v1.2.3", ["New feature [minor]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("1.3.0", result.Version);
		Assert.AreEqual(1, result.Major);
		Assert.AreEqual(3, result.Minor);
		Assert.AreEqual(0, result.Patch);
		Assert.IsFalse(result.IsPrerelease);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_PatchBump()
	{
		// Arrange
		SetupGitServiceForVersion("v1.2.3", ["Bug fix [patch]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("1.2.4", result.Version);
		Assert.AreEqual(1, result.Major);
		Assert.AreEqual(2, result.Minor);
		Assert.AreEqual(4, result.Patch);
		Assert.IsFalse(result.IsPrerelease);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_NewPrerelease()
	{
		// Arrange
		SetupGitServiceForVersion("v1.2.3", ["Experimental feature [pre]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("1.2.4-pre.1", result.Version);
		Assert.AreEqual(1, result.Major);
		Assert.AreEqual(2, result.Minor);
		Assert.AreEqual(4, result.Patch);
		Assert.IsTrue(result.IsPrerelease);
		Assert.AreEqual(1, result.PrereleaseNumber);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_BumpPrereleaseNumber()
	{
		// Arrange
		SetupGitServiceForVersion("v1.2.3-pre.1", ["More experimental work [pre]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("1.2.3-pre.2", result.Version);
		Assert.AreEqual(1, result.Major);
		Assert.AreEqual(2, result.Minor);
		Assert.AreEqual(3, result.Patch);
		Assert.IsTrue(result.IsPrerelease);
		Assert.AreEqual(2, result.PrereleaseNumber);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_ReleaseFromPrerelease()
	{
		// Arrange
		SetupGitServiceForVersion("v1.2.3-pre.1", ["Ready for release [patch]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("1.2.3", result.Version);
		Assert.AreEqual(1, result.Major);
		Assert.AreEqual(2, result.Minor);
		Assert.AreEqual(3, result.Patch);
		Assert.IsFalse(result.IsPrerelease);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_MajorFromPrerelease()
	{
		// Arrange
		SetupGitServiceForVersion("v1.2.3-pre.1", ["Breaking change [major]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("2.0.0", result.Version);
		Assert.AreEqual(2, result.Major);
		Assert.AreEqual(0, result.Minor);
		Assert.AreEqual(0, result.Patch);
		Assert.IsFalse(result.IsPrerelease);
	}

	// A prerelease label other than alpha, beta, rc or pre lost the patch (1.2.3-dev.1 read as 1.2.0) or
	// the label and number (1.2.4-preview.3 then gave 1.2.4-pre.1, below the tag it followed) (#261).

	[TestMethod]
	[DataRow("v1.2.4-dev.1", "Fix crash", "1.2.4")]
	[DataRow("v1.2.4-preview.3", "Fix crash", "1.2.4")]
	[DataRow("v1.2.4-rc1", "Fix crash", "1.2.4")]
	[DataRow("v1.2.4-dev.1", "Add feature [minor]", "1.3.0")]
	[DataRow("v1.2.4-dev.1", "try [pre]", "1.2.4-dev.2")]
	[DataRow("v1.2.4-preview.3", "try [pre]", "1.2.4-preview.4")]
	[DataRow("v1.2.4-alpha.beta.2", "try [pre]", "1.2.4-alpha.beta.3")]
	[DataRow("v1.2.4-rc1", "try [pre]", "1.2.4-rc1.1")]
	[DataRow("v1.2.4-dev", "try [pre]", "1.2.4-dev.1")]
	public async Task GetVersionInfoAsync_AnyPrereleaseLabel_NeverGoesBackwards(string lastTag, string commitMessage, string expectedVersion)
	{
		SetupGitServiceForVersion(lastTag, [commitMessage]);

		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		Assert.AreEqual(expectedVersion, result.Version);
		Assert.IsTrue(SemanticVersion.IsGreater(result.Version, lastTag), $"{result.Version} does not sort above {lastTag}");
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_AlphaPrereleaseBump()
	{
		// Arrange
		SetupGitServiceForVersion("v1.0.0-alpha.5", ["More alpha work [pre]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("1.0.0-alpha.6", result.Version);
		Assert.AreEqual(1, result.Major);
		Assert.AreEqual(0, result.Minor);
		Assert.AreEqual(0, result.Patch);
		Assert.IsTrue(result.IsPrerelease);
		Assert.AreEqual(6, result.PrereleaseNumber);
		Assert.AreEqual("alpha", result.PrereleaseLabel);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_SkipKeepsVersion()
	{
		// Arrange
		SetupGitServiceForVersion("v1.2.3", []);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("1.2.3", result.Version);
		Assert.AreEqual(VersionType.Skip, result.VersionIncrement);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_BetaPrereleaseBump()
	{
		// Arrange
		SetupGitServiceForVersion("v2.0.0-beta.3", ["Beta update [pre]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("2.0.0-beta.4", result.Version);
		Assert.AreEqual("beta", result.PrereleaseLabel);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_RcPrereleaseBump()
	{
		// Arrange
		SetupGitServiceForVersion("v3.1.0-rc.2", ["Release candidate fix [pre]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("3.1.0-rc.3", result.Version);
		Assert.AreEqual("rc", result.PrereleaseLabel);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_MinorFromPrerelease()
	{
		// Arrange
		SetupGitServiceForVersion("v1.2.3-pre.5", ["New feature [minor]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("1.3.0", result.Version);
		Assert.IsFalse(result.IsPrerelease);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_SetsVersionInfoProperties()
	{
		// Arrange
		SetupGitServiceForVersion("v1.2.3", ["Bug fix [patch]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123").ConfigureAwait(false);

		// Assert
		Assert.AreEqual("v1.2.3", result.LastTag);
		Assert.AreEqual("1.2.3", result.LastVersion);
		Assert.IsFalse(result.WasPrerelease);
		Assert.AreEqual(VersionType.Patch, result.VersionIncrement);
		Assert.IsFalse(string.IsNullOrEmpty(result.IncrementReason));
		Assert.AreEqual("abc123", result.LastCommit);
	}

	[TestMethod]
	public async Task GetVersionInfoAsync_CustomInitialVersion()
	{
		// Arrange
		SetupGitServiceForVersion(null, ["First commit [patch]"]);

		// Act
		VersionInfo result = await _calculator.GetVersionInfoAsync("/repo", "abc123", initialVersion: "0.1.0").ConfigureAwait(false);

		// Assert
		Assert.IsTrue(result.UsingFallbackTag);
		Assert.AreEqual("0.1.0", result.Version);
	}
}
