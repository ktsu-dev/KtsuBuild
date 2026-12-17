// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Tests.Metadata;

using KtsuBuild.Abstractions;
using KtsuBuild.Git;
using KtsuBuild.Metadata;
using KtsuBuild.Tests.Mocks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;

[TestClass]
public class ChangelogGeneratorTests
{
	private IGitService _gitService = null!;
	private IBuildLogger _logger = null!;
	private ChangelogGenerator _generator = null!;
	private string _tempDir = null!;

	[TestInitialize]
	public void Setup()
	{
		_gitService = Substitute.For<IGitService>();
		_logger = new MockBuildLogger();
		_generator = new ChangelogGenerator(_gitService, _logger);
		_tempDir = Path.Combine(Path.GetTempPath(), $"ChangelogTest_{Guid.NewGuid():N}");
		Directory.CreateDirectory(_tempDir);
	}

	[TestCleanup]
	public void Cleanup()
	{
		if (Directory.Exists(_tempDir))
		{
			Directory.Delete(_tempDir, recursive: true);
		}
	}

	[TestMethod]
	public async Task GenerateAsync_WithCommits_CreatesChangelogFiles()
	{
		// Arrange
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>(["v1.0.0"]));
		_gitService.GetTagCommitHashAsync(Arg.Any<string>(), "v1.0.0", Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<string?>("abc111"));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([
				new CommitInfo { Hash = "def222", Subject = "Add new feature", Author = "testuser" },
				new CommitInfo { Hash = "ghi333", Subject = "Fix bug", Author = "testuser" },
			]));

		// Act
		await _generator.GenerateAsync(
			version: "1.1.0",
			commitHash: "abc123",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string changelogPath = Path.Combine(_tempDir, "CHANGELOG.md");
		string latestPath = Path.Combine(_tempDir, "LATEST_CHANGELOG.md");

		Assert.IsTrue(File.Exists(changelogPath), "CHANGELOG.md should be created");
		Assert.IsTrue(File.Exists(latestPath), "LATEST_CHANGELOG.md should be created");

		string changelogContent = await File.ReadAllTextAsync(changelogPath).ConfigureAwait(false);
		Assert.IsTrue(changelogContent.Contains("v1.1.0"), "Should contain new version");
		Assert.IsTrue(changelogContent.Contains("Add new feature"), "Should contain commit message");
	}

	[TestMethod]
	public async Task GenerateAsync_EmptyHistory_CreatesMinimalChangelog()
	{
		// Arrange
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>([]));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([]));

		// Act
		await _generator.GenerateAsync(
			version: "1.0.0",
			commitHash: "abc123",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string changelogPath = Path.Combine(_tempDir, "CHANGELOG.md");
		Assert.IsTrue(File.Exists(changelogPath));

		string content = await File.ReadAllTextAsync(changelogPath).ConfigureAwait(false);
		Assert.IsTrue(content.Contains("v1.0.0"));
	}

	[TestMethod]
	public async Task GenerateAsync_FiltersBotCommits()
	{
		// Arrange
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>(["v1.0.0"]));
		_gitService.GetTagCommitHashAsync(Arg.Any<string>(), "v1.0.0", Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<string?>("abc111"));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([
				new CommitInfo { Hash = "aaa", Subject = "Real commit", Author = "developer" },
				new CommitInfo { Hash = "bbb", Subject = "Update by [bot]", Author = "github-actions[bot]" },
				new CommitInfo { Hash = "ddd", Subject = "Bump Polyfill from 11.4.0 to 11.4.1", Author = "dependabot[bot]" },
				new CommitInfo { Hash = "ccc", Subject = "Merge pull request #123", Author = "developer" },
			]));

		// Act
		await _generator.GenerateAsync(
			version: "1.1.0",
			commitHash: "abc123",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		Assert.IsTrue(content.Contains("Real commit"), "Should include real commit");
		Assert.IsFalse(content.Contains("[bot]"), "Should filter bot commit");
		Assert.IsFalse(content.Contains("Bump Polyfill"), "Should filter dependabot commit");
		Assert.IsFalse(content.Contains("Merge pull request"), "Should filter PR merge");
	}

	private void SetupTaggedHistory(IReadOnlyList<string> tagsNewestFirst, Dictionary<string, IReadOnlyList<CommitInfo>> commitsByRange)
	{
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult(tagsNewestFirst));
		foreach (string tag in tagsNewestFirst)
		{
			_gitService.GetTagCommitHashAsync(Arg.Any<string>(), tag, Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<string?>($"sha-{tag}"));
		}

		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(call => Task.FromResult(commitsByRange.GetValueOrDefault(call.ArgAt<string>(1)) ?? []));
	}

	private static string GetSection(string changelog, string tag)
	{
		int start = changelog.IndexOf($"## {tag} ", StringComparison.Ordinal);
		Assert.IsTrue(start >= 0, $"Changelog should have an entry for {tag}");
		int end = changelog.IndexOf("## ", start + 3, StringComparison.Ordinal);
		return end < 0 ? changelog[start..] : changelog[start..end];
	}

	[TestMethod]
	public async Task GenerateAsync_FirstPrereleaseListsCommitsSinceThePreviousTagOnceItsStableTagExists()
	{
		// Arrange: v1.0.0, then "Add feature A" tagged v1.0.1-pre.1, then "Fix bug B" tagged v1.0.1.
		SetupTaggedHistory(
			["v1.0.1", "v1.0.1-pre.1", "v1.0.0"],
			new Dictionary<string, IReadOnlyList<CommitInfo>>
			{
				["sha-v1.0.0..sha-v1.0.1-pre.1"] = [new CommitInfo { Hash = "aaa", Subject = "Add feature A", Author = "developer" }],
				["sha-v1.0.1-pre.1..sha-v1.0.1"] = [new CommitInfo { Hash = "bbb", Subject = "Fix bug B", Author = "developer" }],
				["sha-v1.0.0..sha-v1.0.1"] =
				[
					new CommitInfo { Hash = "bbb", Subject = "Fix bug B", Author = "developer" },
					new CommitInfo { Hash = "aaa", Subject = "Add feature A", Author = "developer" },
				],
			});

		// Act
		await _generator.GenerateAsync(
			version: "1.0.2",
			commitHash: "head",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		string prerelease = GetSection(content, "v1.0.1-pre.1");
		Assert.IsTrue(prerelease.Contains("Changes since v1.0.0:"), prerelease);
		Assert.IsTrue(prerelease.Contains("Add feature A"), prerelease);
		Assert.IsFalse(prerelease.Contains("No significant changes"), prerelease);
	}

	[TestMethod]
	[DataRow("v1.0.1-rc.1")]
	[DataRow("v1.0.1-rc1")]
	[DataRow("v1.0.1-alpha.beta.1")]
	[DataRow("v1.0.1-dev")]
	public async Task GenerateAsync_PrereleaseOutsideTheLabelDotNumberFormIsStillAPrerelease(string prereleaseTag)
	{
		// Arrange: v1.0.0, then "Feature A" tagged as a prerelease of 1.0.1, then "Fix B" (untagged)
		// released as v1.0.1. Every spelling of the prerelease must give the same changelog (#322).
		SetupTaggedHistory(
			[prereleaseTag, "v1.0.0"],
			new Dictionary<string, IReadOnlyList<CommitInfo>>
			{
				[$"sha-v1.0.0..sha-{prereleaseTag}"] = [new CommitInfo { Hash = "aaa", Subject = "Feature A", Author = "developer" }],
				[$"sha-{prereleaseTag}..head"] = [new CommitInfo { Hash = "bbb", Subject = "Fix B", Author = "developer" }],
				["sha-v1.0.0..head"] =
				[
					new CommitInfo { Hash = "bbb", Subject = "Fix B", Author = "developer" },
					new CommitInfo { Hash = "aaa", Subject = "Feature A", Author = "developer" },
				],
			});

		// Act
		await _generator.GenerateAsync(
			version: "1.0.1",
			commitHash: "head",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		string stable = GetSection(content, "v1.0.1");
		Assert.IsTrue(stable.StartsWith("## v1.0.1 (patch)", StringComparison.Ordinal), content);
		Assert.IsTrue(stable.Contains("Changes since v1.0.0:"), content);
		Assert.IsTrue(stable.Contains("Fix B"), content);
		Assert.IsTrue(stable.Contains("Feature A"), content);
		string prerelease = GetSection(content, prereleaseTag);
		Assert.IsTrue(prerelease.StartsWith($"## {prereleaseTag} (prerelease)", StringComparison.Ordinal), content);
		Assert.IsTrue(prerelease.Contains("Feature A"), content);
	}

	[TestMethod]
	public async Task GenerateAsync_StartingANewPrereleaseSeriesKeepsTheEarlierSeriesNotes()
	{
		// Arrange: alpha.1-3 then beta.1-2 on the same 2.0.0, then an untagged commit released as
		// beta.3. The alpha entries must diff against the previous alpha, not the beta with the
		// same number, which comes after them (#321).
		static CommitInfo Commit(string subject) => new() { Hash = subject, Subject = subject, Author = "developer" };
		SetupTaggedHistory(
			["v2.0.0-beta.2", "v2.0.0-beta.1", "v2.0.0-alpha.3", "v2.0.0-alpha.2", "v2.0.0-alpha.1", "v1.0.0"],
			new Dictionary<string, IReadOnlyList<CommitInfo>>
			{
				["sha-v1.0.0..sha-v2.0.0-alpha.1"] = [Commit("Feature A1")],
				["sha-v2.0.0-alpha.1..sha-v2.0.0-alpha.2"] = [Commit("Feature A2")],
				["sha-v2.0.0-alpha.2..sha-v2.0.0-alpha.3"] = [Commit("Feature A3")],
				["sha-v2.0.0-alpha.3..sha-v2.0.0-beta.1"] = [Commit("Feature B1")],
				["sha-v2.0.0-beta.1..sha-v2.0.0-beta.2"] = [Commit("Feature B2")],
				["sha-v2.0.0-beta.2..head"] = [Commit("Feature B3")],
			});

		// Act
		await _generator.GenerateAsync(
			version: "2.0.0-beta.3",
			commitHash: "head",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		string alpha3 = GetSection(content, "v2.0.0-alpha.3");
		Assert.IsTrue(alpha3.Contains("Changes since v2.0.0-alpha.2:"), content);
		Assert.IsTrue(alpha3.Contains("Feature A3"), content);
		string alpha2 = GetSection(content, "v2.0.0-alpha.2");
		Assert.IsTrue(alpha2.Contains("Changes since v2.0.0-alpha.1:"), content);
		Assert.IsTrue(alpha2.Contains("Feature A2"), content);
		string beta2 = GetSection(content, "v2.0.0-beta.2");
		Assert.IsTrue(beta2.Contains("Changes since v2.0.0-beta.1:"), content);
		Assert.IsTrue(beta2.Contains("Feature B2"), content);
		string beta3 = GetSection(content, "v2.0.0-beta.3");
		Assert.IsTrue(beta3.Contains("Changes since v2.0.0-beta.2:"), content);
		Assert.IsTrue(beta3.Contains("Feature B3"), content);
		Assert.IsFalse(content.Contains("No significant changes"), content);
	}

	[TestMethod]
	public async Task GenerateAsync_FirstStableReleasePromotedFromPrereleasesListsTheWholeHistory()
	{
		// Arrange: a new repository's v1.0.0-pre.1..3, then v1.0.0. The v1.0.0 entry must cover
		// everything, not only what followed v1.0.0-pre.3 (#257).
		static CommitInfo Commit(string subject) => new() { Hash = subject, Subject = subject, Author = "developer" };
		SetupTaggedHistory(
			["v1.0.0", "v1.0.0-pre.3", "v1.0.0-pre.2", "v1.0.0-pre.1"],
			new Dictionary<string, IReadOnlyList<CommitInfo>>
			{
				["sha-v1.0.0-pre.1"] = [Commit("Feature 1")],
				["sha-v1.0.0-pre.1..sha-v1.0.0-pre.2"] = [Commit("Feature 2")],
				["sha-v1.0.0-pre.2..sha-v1.0.0-pre.3"] = [Commit("Feature 3")],
				["sha-v1.0.0-pre.3..sha-v1.0.0"] = [Commit("Fix 4")],
				["sha-v1.0.0"] = [Commit("Fix 4"), Commit("Feature 3"), Commit("Feature 2"), Commit("Feature 1")],
				["sha-v1.0.0..head"] = [Commit("Fix 5")],
			});

		// Act
		await _generator.GenerateAsync(
			version: "1.0.1",
			commitHash: "head",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		string stable = GetSection(content, "v1.0.0");
		Assert.IsTrue(stable.StartsWith("## v1.0.0 (major)", StringComparison.Ordinal), stable);
		Assert.IsFalse(stable.Contains("Changes since v1.0.0-pre.3"), stable);
		Assert.IsTrue(stable.Contains("Feature 1"), stable);
		Assert.IsTrue(stable.Contains("Feature 3"), stable);
		Assert.IsTrue(stable.Contains("Fix 4"), stable);
	}

	[TestMethod]
	public async Task GenerateAsync_MinorReleasePromotedFromPrereleasesDiffsAgainstThePreviousStableRelease()
	{
		// Arrange: v1.2.5, then v1.3.0-pre.1..2, then v1.3.0. The v1.3.0 entry diffs against v1.2.5 (#257).
		static CommitInfo Commit(string subject) => new() { Hash = subject, Subject = subject, Author = "developer" };
		SetupTaggedHistory(
			["v1.3.0", "v1.3.0-pre.2", "v1.3.0-pre.1", "v1.2.5"],
			new Dictionary<string, IReadOnlyList<CommitInfo>>
			{
				["sha-v1.2.5..sha-v1.3.0-pre.1"] = [Commit("Feature A")],
				["sha-v1.3.0-pre.1..sha-v1.3.0-pre.2"] = [Commit("Feature B")],
				["sha-v1.3.0-pre.2..sha-v1.3.0"] = [Commit("Fix C")],
				["sha-v1.2.5..sha-v1.3.0"] = [Commit("Fix C"), Commit("Feature B"), Commit("Feature A")],
				["sha-v1.3.0..head"] = [Commit("Fix D")],
			});

		// Act
		await _generator.GenerateAsync(
			version: "1.3.1",
			commitHash: "head",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		string stable = GetSection(content, "v1.3.0");
		Assert.IsTrue(stable.StartsWith("## v1.3.0 (minor)", StringComparison.Ordinal), stable);
		Assert.IsTrue(stable.Contains("Changes since v1.2.5:"), stable);
		Assert.IsTrue(stable.Contains("Feature A"), stable);
		Assert.IsTrue(stable.Contains("Fix C"), stable);
	}

	[TestMethod]
	public async Task GenerateAsync_LaterPrereleaseDiffsAgainstThePreviousPrerelease()
	{
		// Arrange
		SetupTaggedHistory(
			["v1.0.1-pre.2", "v1.0.1-pre.1", "v1.0.0"],
			new Dictionary<string, IReadOnlyList<CommitInfo>>
			{
				["sha-v1.0.0..sha-v1.0.1-pre.1"] = [new CommitInfo { Hash = "aaa", Subject = "Add feature A", Author = "developer" }],
				["sha-v1.0.1-pre.1..sha-v1.0.1-pre.2"] = [new CommitInfo { Hash = "bbb", Subject = "Add feature B", Author = "developer" }],
			});

		// Act
		await _generator.GenerateAsync(
			version: "1.0.1-pre.3",
			commitHash: "head",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		string second = GetSection(content, "v1.0.1-pre.2");
		Assert.IsTrue(second.Contains("Changes since v1.0.1-pre.1:"), second);
		Assert.IsTrue(second.Contains("Add feature B"), second);
		Assert.IsFalse(second.Contains("Add feature A"), second);
	}

	[TestMethod]
	public async Task GenerateAsync_VersionAlreadyTagged_WritesItsEntryOnceWithItsRealNotes()
	{
		// Arrange: HEAD is the released v1.0.1, as on a scheduled run with nothing new since.
		SetupTaggedHistory(
			["v1.0.1", "v1.0.0"],
			new Dictionary<string, IReadOnlyList<CommitInfo>>
			{
				["sha-v1.0.0..sha-v1.0.1"] = [new CommitInfo { Hash = "aaa", Subject = "Fix bug B", Author = "developer" }],
			});

		// Act
		await _generator.GenerateAsync(
			version: "1.0.1",
			commitHash: "sha-v1.0.1",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		int headings = content.Split('\n').Count(static line => line.StartsWith("## v1.0.1", StringComparison.Ordinal));
		Assert.AreEqual(1, headings, content);
		Assert.IsFalse(content.Contains("no significant changes", StringComparison.OrdinalIgnoreCase), content);

		string latest = await File.ReadAllTextAsync(Path.Combine(_tempDir, "LATEST_CHANGELOG.md")).ConfigureAwait(false);
		Assert.IsTrue(latest.StartsWith("## v1.0.1 ", StringComparison.Ordinal), latest);
		Assert.IsTrue(latest.Contains("Fix bug B"), latest);
		Assert.IsFalse(latest.Contains("## v1.0.0", StringComparison.Ordinal), latest);
	}

	[TestMethod]
	public async Task GenerateAsync_KeepsHumanCommitMentioningGitHub()
	{
		// Arrange
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>(["v1.0.0"]));
		_gitService.GetTagCommitHashAsync(Arg.Any<string>(), "v1.0.0", Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<string?>("abc111"));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([
				new CommitInfo { Hash = "aaa", Subject = "Fix GitHubApiClient retry", Author = "developer" },
				new CommitInfo { Hash = "bbb", Subject = "Add feature X", Author = "developer" },
			]));

		// Act
		await _generator.GenerateAsync(
			version: "1.0.1",
			commitHash: "abc123",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		Assert.IsTrue(content.Contains("Fix GitHubApiClient retry"), "A human commit that mentions GitHub is not a bot commit");
		Assert.IsTrue(content.Contains("Add feature X"));
	}

	[TestMethod]
	public async Task GenerateAsync_FormatsEntriesCorrectly()
	{
		// Arrange
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>(["v1.0.0"]));
		_gitService.GetTagCommitHashAsync(Arg.Any<string>(), "v1.0.0", Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<string?>("abc111"));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([
				new CommitInfo { Hash = "def222", Subject = "Add awesome feature", Author = "Dev Eloper", AuthorEmail = "42+developer@users.noreply.github.com" },
			]));

		// Act
		await _generator.GenerateAsync(
			version: "1.1.0",
			commitHash: "abc123",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		Assert.IsTrue(content.Contains("- Add awesome feature"), "Should format as bullet point");
		Assert.IsTrue(content.Contains("- Add awesome feature ([@developer](https://github.com/developer))"), "Should link the author's login");
	}

	[TestMethod]
	public async Task GenerateAsync_DetectsVersionType()
	{
		// Arrange
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>(["v1.0.0"]));
		_gitService.GetTagCommitHashAsync(Arg.Any<string>(), "v1.0.0", Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<string?>("abc111"));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([
				new CommitInfo { Hash = "def222", Subject = "Add feature", Author = "developer" },
			]));

		// Act
		await _generator.GenerateAsync(
			version: "1.1.0",
			commitHash: "abc123",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		Assert.IsTrue(content.Contains("(minor)"), "Should detect minor version bump");
	}

	[TestMethod]
	public async Task GenerateAsync_UsesCustomLatestChangelogFileName()
	{
		// Arrange
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>([]));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([]));

		// Act
		await _generator.GenerateAsync(
			version: "1.0.0",
			commitHash: "abc123",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n",
			latestChangelogFileName: "RELEASE_NOTES.md").ConfigureAwait(false);

		// Assert
		string customPath = Path.Combine(_tempDir, "RELEASE_NOTES.md");
		Assert.IsTrue(File.Exists(customPath), "Custom latest changelog file should be created");
	}

	[TestMethod]
	public async Task GenerateAsync_FiltersSkipCiCommits()
	{
		// Arrange
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>(["v1.0.0"]));
		_gitService.GetTagCommitHashAsync(Arg.Any<string>(), "v1.0.0", Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<string?>("abc111"));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([
				new CommitInfo { Hash = "aaa", Subject = "Real fix", Author = "developer" },
				new CommitInfo { Hash = "bbb", Subject = "Update docs [skip ci]", Author = "developer" },
			]));

		// Act
		await _generator.GenerateAsync(
			version: "1.1.0",
			commitHash: "abc123",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		// Assert
		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		Assert.IsTrue(content.Contains("Real fix"), "Should include normal commit");
		Assert.IsFalse(content.Contains("[skip ci]"), "Should filter skip ci commit");
	}

	[TestMethod]
	public async Task GenerateAsync_WhenEverySkipCiCommitIsFiltered_ReportsNoChanges()
	{
		// Regression test. The existing filter tests all leave a real commit behind, so the
		// filtered list is never empty and this path never ran. When the only commits in range are
		// [skip ci] ones, the count used to be taken before that exclusion, which emitted a
		// "Changes since" header above an empty list.
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>(["v1.0.0"]));
		_gitService.GetTagCommitHashAsync(Arg.Any<string>(), "v1.0.0", Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<string?>("abc111"));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([
				new CommitInfo { Hash = "aaa", Subject = "Tidy up [skip ci]", Author = "developer" },
			]));

		await _generator.GenerateAsync(
			version: "1.1.0",
			commitHash: "abc123",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		Assert.IsTrue(content.Contains("No significant changes detected"), "Should report that nothing happened.");
		Assert.IsFalse(content.Contains("Changes since"), "Should not write a header with no entries under it.");
	}

	[TestMethod]
	public async Task GenerateAsync_WhenOnlyTheBotsOwnMetadataCommitIsInRange_ReportsNoChanges()
	{
		// The production case. After a release the only commit since the tag is the pipeline's own
		// metadata commit, which is both a bot commit and a [skip ci] commit. Level 1 filtering
		// drops it, which empties the list, so the progressive relaxation puts it straight back.
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>(["v1.0.0"]));
		_gitService.GetTagCommitHashAsync(Arg.Any<string>(), "v1.0.0", Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<string?>("abc111"));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([
				new CommitInfo { Hash = "aaa", Subject = "[bot][skip ci] Update Metadata", Author = "github-actions[bot]" },
			]));

		await _generator.GenerateAsync(
			version: "1.1.0",
			commitHash: "abc123",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		Assert.IsTrue(content.Contains("No significant changes detected"), "Should report that nothing happened.");
		Assert.IsFalse(content.Contains("Changes since"), "Should not write a header with no entries under it.");
		Assert.IsFalse(content.Contains("Update Metadata"), "Should not list the pipeline's own commit.");
	}

	[TestMethod]
	public async Task GenerateAsync_RepeatedRunsOverTheSameHistoryAreStable()
	{
		// The churn this fixes was a file that changed every run, each change triggering another
		// metadata commit. Generating twice over identical history must produce identical output.
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>(["v1.0.0"]));
		_gitService.GetTagCommitHashAsync(Arg.Any<string>(), "v1.0.0", Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<string?>("abc111"));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([
				new CommitInfo { Hash = "aaa", Subject = "[bot][skip ci] Update Metadata", Author = "github-actions[bot]" },
			]));

		await _generator.GenerateAsync("1.1.0", "abc123", "/repo", _tempDir, lineEnding: "\n").ConfigureAwait(false);
		string first = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);

		await _generator.GenerateAsync("1.1.0", "abc123", "/repo", _tempDir, lineEnding: "\n").ConfigureAwait(false);
		string second = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);

		Assert.AreEqual(first, second, "Regenerating over unchanged history should not change the file.");
	}

	[TestMethod]
	public async Task GenerateAsync_MergeOnlyHistoryStillFallsBackToShowingCommits()
	{
		// Guards the progressive relaxation itself. Merge commits are excluded at levels 1 and 2,
		// so only the unfiltered level 3 fallback can surface them, and removing the unreachable
		// level 4 must not have disturbed that.
		_gitService.GetTagsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<string>>(["v1.0.0"]));
		_gitService.GetTagCommitHashAsync(Arg.Any<string>(), "v1.0.0", Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<string?>("abc111"));
		_gitService.GetCommitsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<CommitInfo>>([
				new CommitInfo { Hash = "aaa", Subject = "Merge pull request #7 from feature", Author = "developer" },
			]));

		await _generator.GenerateAsync(
			version: "1.1.0",
			commitHash: "abc123",
			workingDirectory: "/repo",
			outputPath: _tempDir,
			lineEnding: "\n").ConfigureAwait(false);

		string content = await File.ReadAllTextAsync(Path.Combine(_tempDir, "CHANGELOG.md")).ConfigureAwait(false);
		Assert.IsTrue(content.Contains("Merge pull request #7"), "Level 3 should still surface a merge only history.");
	}
}
