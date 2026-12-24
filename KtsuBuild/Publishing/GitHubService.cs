// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Publishing;

using System.Text.Json;
using KtsuBuild.Abstractions;
using KtsuBuild.Git;
using KtsuBuild.Utilities;
#if !NET10_0_OR_GREATER
using static Polyfill;
#endif

/// <summary>
/// Implementation of GitHub operations using the gh CLI.
/// </summary>
/// <param name="processRunner">The process runner.</param>
/// <param name="gitService">The Git service.</param>
/// <param name="logger">The build logger.</param>
public class GitHubService(IProcessRunner processRunner, IGitService gitService, IBuildLogger logger) : IGitHubService
{
	/// <inheritdoc/>
	public async Task CreateReleaseAsync(ReleaseOptions options, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(options);
		logger.WriteStepHeader($"Creating GitHub Release v{options.Version}");

		// Hand gh the token, but never with an empty value: setting a variable to "" removes it, which
		// would delete a GH_TOKEN the process was started with and leave gh with no credentials.
		if (!string.IsNullOrWhiteSpace(options.GithubToken))
		{
			Environment.SetEnvironmentVariable("GH_TOKEN", options.GithubToken);
		}

		// Configure git identity, without disturbing one the repository or the developer already has
		await gitService.EnsureIdentityAsync(options.WorkingDirectory, AutomationIdentity.Name, AutomationIdentity.Email, cancellationToken).ConfigureAwait(false);

		// Create and push tag
		string tagName = $"v{options.Version}";
		logger.WriteInfo($"Creating and pushing tag {tagName}...");
		await gitService.CreateAndPushTagAsync(
			options.WorkingDirectory,
			tagName,
			options.CommitHash,
			$"Release {tagName}",
			cancellationToken).ConfigureAwait(false);

		// Build release command
		List<string> args =
		[
			"release",
			"create",
			tagName,
			"--target",
			options.CommitHash,
		];

		if (options.GenerateNotes)
		{
			args.Add("--generate-notes");
		}

		string? notesFile = ResolveReleaseNotesFile(options);
		if (notesFile is not null)
		{
			args.Add("--notes-file");
			args.Add(notesFile);
		}

		if (options.IsPrerelease)
		{
			args.Add("--prerelease");
		}

		args.AddRange(ResolveAssetPaths(options.AssetPaths));

		int exitCode;
		try
		{
			exitCode = await processRunner.RunWithCallbackAsync(
				"gh",
				args,
				options.WorkingDirectory,
				logger.WriteInfo,
				logger.WriteError,
				cancellationToken).ConfigureAwait(false);
		}
		catch (Exception)
		{
			await RollBackTagAsync(options.WorkingDirectory, tagName).ConfigureAwait(false);
			throw;
		}

		if (exitCode != 0)
		{
			await RollBackTagAsync(options.WorkingDirectory, tagName).ConfigureAwait(false);
			throw new InvalidOperationException($"Failed to create GitHub release with exit code {exitCode}");
		}
	}

	/// <summary>
	/// Removes a tag pushed for a release that was not created. Left in place, the tag becomes the
	/// newest version, so a rerun finds no commits since it, skips the release, and that version never
	/// gets one. Without it, a rerun calculates the same version and releases it.
	/// </summary>
	/// <param name="workingDirectory">The repository directory.</param>
	/// <param name="tagName">The tag to remove.</param>
	private async Task RollBackTagAsync(string workingDirectory, string tagName)
	{
		logger.WriteWarning($"GitHub release {tagName} was not created; deleting tag {tagName} so a rerun can release it.");
		try
		{
			// Not the caller's token: a cancelled run is exactly the one that must not leave the tag behind.
			await gitService.DeleteTagAsync(workingDirectory, tagName, CancellationToken.None).ConfigureAwait(false);
		}
#pragma warning disable CA1031 // The release failure is the error to report; a failed cleanup must not replace it.
		catch (Exception ex)
#pragma warning restore CA1031
		{
			logger.WriteError($"Could not delete tag {tagName}: {ex.Message}. Delete it from origin (git push origin --delete refs/tags/{tagName}) before rerunning, or the rerun will skip this release.");
		}
	}

	/// <summary>
	/// Picks the changelog file to use as release notes, preferring the latest-version
	/// changelog over the full one.
	/// </summary>
	/// <param name="options">The release options.</param>
	/// <returns>The notes file path, or <see langword="null"/> when neither file exists.</returns>
	private string? ResolveReleaseNotesFile(ReleaseOptions options)
	{
		if (!string.IsNullOrEmpty(options.LatestChangelogFile) && File.Exists(options.LatestChangelogFile))
		{
			logger.WriteInfo($"Using latest version changelog from {options.LatestChangelogFile}");
			return options.LatestChangelogFile;
		}

		if (!string.IsNullOrEmpty(options.ChangelogFile) && File.Exists(options.ChangelogFile))
		{
			logger.WriteInfo($"Using full changelog from {options.ChangelogFile}");
			return options.ChangelogFile;
		}

		return null;
	}

	/// <summary>
	/// Expands the configured asset paths, resolving any that are glob patterns rather
	/// than existing files.
	/// </summary>
	/// <param name="assetPaths">The configured asset paths.</param>
	/// <returns>The concrete file paths to attach to the release.</returns>
	private static List<string> ResolveAssetPaths(IEnumerable<string> assetPaths)
	{
		List<string> resolved = [];
		foreach (string assetPath in assetPaths)
		{
			if (File.Exists(assetPath))
			{
				resolved.Add(assetPath);
				continue;
			}

			// Handle glob patterns
			string? directory = Path.GetDirectoryName(assetPath);
			string pattern = Path.GetFileName(assetPath);
			if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
			{
				resolved.AddRange(Directory.GetFiles(directory, pattern));
			}
		}

		return resolved;
	}

	/// <inheritdoc/>
	public async Task UploadReleaseAssetsAsync(string version, IEnumerable<string> assetPaths, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(version);
		Ensure.NotNull(assetPaths);
		string tagName = $"v{version}";
		List<string> assets = [.. assetPaths];

		if (assets.Count == 0)
		{
			logger.WriteInfo("No assets to upload");
			return;
		}

		logger.WriteInfo($"Uploading {assets.Count} assets to release {tagName}");

		foreach (string assetPath in assets)
		{
			if (!File.Exists(assetPath))
			{
				logger.WriteWarning($"Asset file not found: {assetPath}");
				continue;
			}

			List<string> args = ["release", "upload", tagName, assetPath];

			int exitCode = await processRunner.RunWithCallbackAsync(
				"gh",
				args,
				null,
				logger.WriteInfo,
				logger.WriteError,
				cancellationToken).ConfigureAwait(false);

			if (exitCode != 0)
			{
				logger.WriteWarning($"Failed to upload asset: {assetPath}");
			}
		}
	}

	/// <inheritdoc/>
	public async Task SetRepositoryTopicsAsync(string workingDirectory, IReadOnlyList<string> topics, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(workingDirectory);
		Ensure.NotNull(topics);

		if (topics.Count == 0)
		{
			logger.WriteInfo("No topics to set, skipping.");
			return;
		}

		RepositoryInfo? repoInfo = await GetRepositoryInfoAsync(workingDirectory, cancellationToken).ConfigureAwait(false);
		if (repoInfo is null)
		{
			logger.WriteWarning("Could not retrieve repository information. Skipping topic update.");
			return;
		}

		logger.WriteInfo($"Setting {topics.Count} repository topics on {repoInfo.Owner}/{repoInfo.Name}...");

		// Build gh api command to replace all topics atomically
		List<string> args = ["api", "-X", "PUT", $"repos/{repoInfo.Owner}/{repoInfo.Name}/topics"];
		foreach (string topic in topics)
		{
			args.Add("-f");
			args.Add($"names[]={topic}");
		}

		int exitCode = await processRunner.RunWithCallbackAsync(
			"gh",
			args,
			workingDirectory,
			logger.WriteVerbose,
			logger.WriteError,
			cancellationToken).ConfigureAwait(false);

		if (exitCode != 0)
		{
			logger.WriteWarning($"Failed to set repository topics (exit code {exitCode}). This is non-fatal.");
		}
		else
		{
			logger.WriteInfo("Repository topics updated successfully.");
		}
	}

	/// <inheritdoc/>
	public async Task<RepositoryInfo?> GetRepositoryInfoAsync(string workingDirectory, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(workingDirectory);
		ProcessResult result = await processRunner.RunAsync("gh", "repo view --json owner,nameWithOwner,isFork", workingDirectory, cancellationToken).ConfigureAwait(false);

		if (!result.Success || string.IsNullOrWhiteSpace(result.StandardOutput))
		{
			return null;
		}

		try
		{
			using JsonDocument doc = JsonDocument.Parse(result.StandardOutput);
			JsonElement root = doc.RootElement;

			string owner = root.GetProperty("owner").GetProperty("login").GetString() ?? string.Empty;
			string nameWithOwner = root.GetProperty("nameWithOwner").GetString() ?? string.Empty;
			bool isFork = root.GetProperty("isFork").GetBoolean();

			string name = nameWithOwner.Contains('/')
				? nameWithOwner.Split('/')[1]
				: nameWithOwner;

			return new RepositoryInfo(owner, name, isFork);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	/// <inheritdoc/>
	public async Task<bool> IsOfficialRepositoryAsync(string workingDirectory, string expectedOwner, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(workingDirectory);
		Ensure.NotNull(expectedOwner);
		RepositoryInfo? repoInfo = await GetRepositoryInfoAsync(workingDirectory, cancellationToken).ConfigureAwait(false);

		if (repoInfo is null)
		{
			logger.WriteInfo("Could not retrieve repository information. Assuming unofficial build.");
			return false;
		}

		logger.WriteInfo($"Repository: {repoInfo.Owner}/{repoInfo.Name}, Is Fork: {repoInfo.IsFork}");

		bool isOfficial = !repoInfo.IsFork && string.Equals(repoInfo.Owner, expectedOwner, StringComparison.OrdinalIgnoreCase);
		logger.WriteInfo($"Is Official: {isOfficial}");

		return isOfficial;
	}
}
