// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Git;

using System.Text.RegularExpressions;
using KtsuBuild.Abstractions;
using KtsuBuild.Utilities;
#if !NET10_0_OR_GREATER
using static Polyfill;
#endif

/// <summary>
/// Analyzes commits to determine version bump type.
/// </summary>
/// <param name="gitService">The Git service.</param>
public class CommitAnalyzer(IGitService gitService)
{
	/// <summary>
	/// Patterns to exclude PR merge commits.
	/// </summary>
	private static readonly string[] PrPatterns = ["Merge pull request", "Merge branch 'main'", "Updated packages in", "Update.*package version"];

	/// <summary>
	/// Explicit version tags, in descending order of precedence.
	/// </summary>
	private static readonly (string Tag, VersionType Type)[] ExplicitVersionTags =
	[
		("[major]", VersionType.Major),
		("[minor]", VersionType.Minor),
		("[patch]", VersionType.Patch),
		("[pre]", VersionType.Prerelease),
	];

#pragma warning disable SYSLIB1045 // GeneratedRegex not available in netstandard2.0/2.1
	private static readonly Regex SkipCiRegex = new(@"\[skip ci\]|\[ci skip\]", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexDefaults.MatchTimeout);
#pragma warning restore SYSLIB1045

	/// <summary>
	/// Analyzes the commit range and determines the version type.
	/// </summary>
	/// <param name="workingDirectory">The repository directory.</param>
	/// <param name="range">The commit range to analyze: <c>from..to</c>, or a single revision for its whole history.</param>
	/// <param name="cancellationToken">A cancellation token.</param>
	/// <returns>A tuple of version type and reason.</returns>
	public async Task<(VersionType Type, string Reason)> AnalyzeAsync(string workingDirectory, string range, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(workingDirectory);
		Ensure.NotNull(range);

		IReadOnlyList<CommitInfo> commits = await gitService.GetCommitsAsync(workingDirectory, range, cancellationToken).ConfigureAwait(false);
		IReadOnlyList<string> messages = [.. commits.Select(static c => c.Subject)];

		if (messages.Count == 0)
		{
			return (VersionType.Skip, "No commits found in the specified range");
		}

		// Check if all commits are skip-ci commits
		if (messages.All(SkipCiRegex.IsMatch))
		{
			return (VersionType.Skip, "All commits contain [skip ci] tag, skipping release");
		}

		// Check for explicit version markers
		if (FindExplicitVersionTag(messages) is { } explicitVersion)
		{
			return explicitVersion;
		}

		// Check for meaningful commits (not bot/PR merges)
		if (!HasMeaningfulCommits(commits))
		{
			return (VersionType.Prerelease, "No significant changes detected");
		}

		// Check for public API changes
		bool hasApiChanges = await CheckForApiChangesAsync(workingDirectory, range, cancellationToken).ConfigureAwait(false);

		return hasApiChanges
			? (VersionType.Minor, "Public API changes detected (additions, removals, or modifications)")
			: (VersionType.Patch, "Found changes warranting at least a patch version");
	}

	/// <summary>
	/// Finds the highest-precedence explicit version tag present in the commit messages.
	/// </summary>
	/// <param name="messages">The commit messages to scan.</param>
	/// <returns>The version type and reason, or <see langword="null"/> when no tag is present.</returns>
	private static (VersionType Type, string Reason)? FindExplicitVersionTag(IReadOnlyList<string> messages)
	{
		foreach ((string tag, VersionType type) in ExplicitVersionTags)
		{
			string? tagged = messages.FirstOrDefault(m => m.Contains(tag, StringComparison.OrdinalIgnoreCase));
			if (tagged is not null)
			{
				return (type, $"Explicit {tag} tag found in commit message: {tagged}");
			}
		}

		return null;
	}

	/// <summary>
	/// Determines whether any commit is something other than a bot commit or a PR merge.
	/// </summary>
	/// <param name="commits">The commits to scan.</param>
	/// <returns><see langword="true"/> when at least one commit is meaningful.</returns>
	private static bool HasMeaningfulCommits(IReadOnlyList<CommitInfo> commits) =>
		commits.Any(static c =>
			!BotCommitFilter.IsBotCommit(c) &&
			!PrPatterns.Any(p => Regex.IsMatch(c.Subject, p, RegexOptions.IgnoreCase, RegexDefaults.MatchTimeout)));

	/// <summary>
	/// Git's empty tree, which a diff of a whole history starts from.
	/// </summary>
	internal const string EmptyTreeHash = "4b825dc642cb6eb9a060e54bf8d69288fbee4904";

	/// <summary>
	/// Turns a commit range into the range its diff covers.
	/// </summary>
	/// <param name="range">A <c>from..to</c> range, or a single revision meaning its whole history.</param>
	/// <returns>The range unchanged, or the single revision diffed against the empty tree.</returns>
	/// <remarks>
	/// <c>git log &lt;commit&gt;</c> lists every commit reachable from it, root included, but
	/// <c>git diff &lt;commit&gt;</c> compares it with the working tree. Diffing against the empty tree
	/// makes the diff cover the same history the log does.
	/// </remarks>
	internal static string ToDiffRange(string range) =>
		range.Contains("..", StringComparison.Ordinal) ? range : $"{EmptyTreeHash}..{range}";

	private async Task<bool> CheckForApiChangesAsync(string workingDirectory, string range, CancellationToken cancellationToken)
	{
		string diff = await gitService.GetDiffAsync(workingDirectory, ToDiffRange(range), "*.cs", cancellationToken).ConfigureAwait(false);
		if (string.IsNullOrEmpty(diff))
		{
			return false;
		}

		return HasApiChanges(WithoutTestFiles(diff));
	}

	/// <summary>
	/// Whether a diff adds, removes or changes the declaration of a public or protected type or member.
	/// </summary>
	/// <param name="diff">The production part of a <c>git diff</c>.</param>
	/// <returns>
	/// <see langword="true"/> when, in some file, a declaration appears on one side of the diff and not
	/// the other. A one-line member whose body or initializer changes appears on both sides with the
	/// same declaration, so it is not an API change.
	/// </returns>
	internal static bool HasApiChanges(string diff)
	{
		MatchCollection headers = DiffFileHeader.Matches(diff);
		if (headers.Count == 0)
		{
			return SectionHasApiChanges(diff);
		}

		for (int i = 0; i < headers.Count; i++)
		{
			int sectionEnd = i + 1 < headers.Count ? headers[i + 1].Index : diff.Length;
			if (SectionHasApiChanges(diff[headers[i].Index..sectionEnd]))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Whether one file's section of a diff removes declarations it does not add back, or adds ones it
	/// did not remove.
	/// </summary>
	/// <param name="section">The diff of one file.</param>
	/// <returns><see langword="true"/> when the removed and added declarations differ.</returns>
	private static bool SectionHasApiChanges(string section)
	{
		List<string> removed = [];
		List<string> added = [];
		foreach (string line in section.Split('\n').Select(static rawLine => rawLine.TrimEnd('\r')))
		{
			if (line.StartsWith("+++", StringComparison.Ordinal) || line.StartsWith("---", StringComparison.Ordinal))
			{
				continue;
			}

			if (line.Length == 0 || (line[0] != '+' && line[0] != '-') || !ApiChangePatterns.Any(pattern => pattern.IsMatch(line)))
			{
				continue;
			}

			(line[0] == '+' ? added : removed).Add(ToDeclaration(line[1..]));
		}

		removed.Sort(StringComparer.Ordinal);
		added.Sort(StringComparer.Ordinal);
		return !removed.SequenceEqual(added, StringComparer.Ordinal);
	}

	/// <summary>
	/// Reduces a line declaring a type or member to the declaration alone: what follows <c>=&gt;</c>, a
	/// method's body, a field's or property's initializer, the closing <c>;</c> and a trailing comment
	/// are dropped, a property's accessor list is reduced to its accessors and their modifiers, and
	/// runs of whitespace become one space.
	/// </summary>
	/// <param name="line">The line, without its diff marker.</param>
	/// <returns>The declaration, which is equal for two lines exactly when their signatures are.</returns>
	internal static string ToDeclaration(string line)
	{
		Ensure.NotNull(line);

		System.Text.StringBuilder declaration = new();
		bool hasParameterList = false;
		int depth = 0;
		int i = 0;
		while (i < line.Length)
		{
			char c = line[i];
			if (depth == 0 && (EndsDeclaration(line, i) || (c == '{' && hasParameterList)))
			{
				// The end of the declaration, a comment, => or an initializer, or a method, constructor,
				// operator or type body
				break;
			}

			if (depth == 0 && c == '{')
			{
				i = AppendAccessors(line, i, declaration);
				continue;
			}

			hasParameterList |= c == '(' && depth == 0;
			depth = NextDepth(c, depth);
			declaration.Append(c);
			i++;
		}

		return WhitespaceRun.Replace(declaration.ToString(), " ").Trim();
	}

	/// <summary>
	/// Whether the character at <paramref name="index"/>, outside any parentheses or brackets, ends a
	/// declaration: a <c>;</c>, a <c>//</c> comment, or the <c>=</c> of <c>=&gt;</c> or of an initializer,
	/// but not one of <c>==</c>, <c>!=</c>, <c>&lt;=</c> or <c>&gt;=</c>.
	/// </summary>
	/// <param name="line">The line.</param>
	/// <param name="index">The position of the character.</param>
	/// <returns><see langword="true"/> when the declaration ends here.</returns>
	private static bool EndsDeclaration(string line, int index)
	{
		char c = line[index];
		char previous = index > 0 ? line[index - 1] : '\0';
		char next = index + 1 < line.Length ? line[index + 1] : '\0';
		return c == ';'
			|| (c == '/' && next == '/')
			|| (c == '=' && next != '=' && previous is not ('=' or '!' or '<' or '>'));
	}

	/// <summary>
	/// The parenthesis and bracket depth after a character.
	/// </summary>
	/// <param name="c">The character.</param>
	/// <param name="depth">The depth before it.</param>
	/// <returns>The depth after it.</returns>
	private static int NextDepth(char c, int depth) => c switch
	{
		'(' or '[' => depth + 1,
		')' or ']' => Math.Max(0, depth - 1),
		_ => depth,
	};

	/// <summary>
	/// Appends a property's accessor list, reduced to its accessors and their modifiers.
	/// </summary>
	/// <param name="line">The line.</param>
	/// <param name="open">The position of the list's <c>{</c>.</param>
	/// <param name="declaration">The declaration to append to.</param>
	/// <returns>The position after the list's <c>}</c>, or past the end of the line when it has none.</returns>
	private static int AppendAccessors(string line, int open, System.Text.StringBuilder declaration)
	{
		int close = line.IndexOf('}', open);
		int end = close < 0 ? line.Length : close;
		declaration.Append(" { ")
			.Append(string.Join(" ", AccessorWords.Matches(line[open..end]).Cast<Match>().Select(static m => m.Value)))
			.Append(" }");
		return end + 1;
	}

	/// <summary>
	/// Modifiers that may sit between the access modifier and the type or member they qualify.
	/// </summary>
	private const string ModifierChain = @"(\s+(static|async|virtual|override|abstract|sealed|readonly|partial|new|required|extern|unsafe|volatile|ref|file|internal|event|const))*";

	/// <summary>
	/// Lines in a diff that add or remove a public or protected type or member. A member's return or
	/// field type may be generic, nullable, an array or a tuple, and a method may be generic.
	/// </summary>
#pragma warning disable SYSLIB1045 // GeneratedRegex not available in netstandard2.0/2.1
	private static readonly Regex[] ApiChangePatterns =
	[
		// Types, including records with a primary constructor and delegates
		new($@"^[+-][ \t]*(public|protected){ModifierChain}[ \t]+(class|interface|enum|struct|record|delegate)\b", RegexOptions.Multiline, RegexDefaults.MatchTimeout),

		// Methods, properties, fields, constants and events: a type, a name, then (, <, {, =, => or ;,
		// or the end of the line when the body opens on the next one
		new($@"^[+-][ \t]*(public|protected){ModifierChain}[ \t]+[\w.<>\[\]?,() ]+?[ \t]+@?\w+[ \t]*(\(|<|\{{|=|;|\r?$)", RegexOptions.Multiline, RegexDefaults.MatchTimeout),

		// Indexers: a type, then this[
		new($@"^[+-][ \t]*(public|protected){ModifierChain}[ \t]+[\w.<>\[\]?,() ]+?[ \t]+this[ \t]*\[", RegexOptions.Multiline, RegexDefaults.MatchTimeout),

		// Operators, including implicit and explicit conversion operators: operator, its symbol or type, then (
		new($@"^[+-][ \t]*(public|protected){ModifierChain}[ \t]+[^\r\n(]*?(?<!@)\boperator\b[^\r\n(]*\(", RegexOptions.Multiline, RegexDefaults.MatchTimeout),

		// Constructors: an access modifier followed directly by the type name and its parameters
		new(@"^[+-][ \t]*(public|protected)[ \t]+\w+[ \t]*\(", RegexOptions.Multiline, RegexDefaults.MatchTimeout),
	];

	private static readonly Regex AccessorWords = new(@"\b(get|set|init|add|remove|public|protected|internal|private)\b", RegexOptions.Compiled, RegexDefaults.MatchTimeout);

	private static readonly Regex WhitespaceRun = new(@"\s+", RegexOptions.Compiled, RegexDefaults.MatchTimeout);

	private static readonly Regex DiffFileHeader = new(@"^diff --git a/(?<path>\S+) b/", RegexOptions.Multiline, RegexDefaults.MatchTimeout);
#pragma warning restore SYSLIB1045

	/// <summary>
	/// Drops the sections of a <c>git diff</c> that belong to test code, so a test class, whose methods
	/// MSTest requires to be public, is not mistaken for public API. A diff without file headers is
	/// returned as it is.
	/// </summary>
	/// <param name="diff">The output of <c>git diff</c>.</param>
	/// <returns>The diff without the sections for files under a test project or test folder.</returns>
	internal static string WithoutTestFiles(string diff)
	{
		MatchCollection headers = DiffFileHeader.Matches(diff);
		if (headers.Count == 0)
		{
			return diff;
		}

		System.Text.StringBuilder kept = new(diff[..headers[0].Index]);
		for (int i = 0; i < headers.Count; i++)
		{
			int sectionEnd = i + 1 < headers.Count ? headers[i + 1].Index : diff.Length;
			if (!IsTestPath(headers[i].Groups["path"].Value))
			{
				kept.Append(diff, headers[i].Index, sectionEnd - headers[i].Index);
			}
		}

		return kept.ToString();
	}

	/// <summary>
	/// Whether a repository path lies in test code: under a project named <c>*.Test</c>, <c>*.Tests</c>,
	/// <c>*.UnitTests</c> or <c>*.IntegrationTests</c>, or under a <c>test</c> or <c>tests</c> folder.
	/// </summary>
	/// <param name="path">The path as git reports it, with forward slashes.</param>
	/// <returns><see langword="true"/> when a directory in the path names test code.</returns>
	internal static bool IsTestPath(string path)
	{
		string[] directories = path.Split('/');
		return directories.Take(directories.Length - 1).Any(static d =>
			d.Equals("test", StringComparison.OrdinalIgnoreCase) ||
			d.Equals("tests", StringComparison.OrdinalIgnoreCase) ||
			d.EndsWith(".Test", StringComparison.OrdinalIgnoreCase) ||
			d.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase) ||
			d.EndsWith(".UnitTests", StringComparison.OrdinalIgnoreCase) ||
			d.EndsWith(".IntegrationTests", StringComparison.OrdinalIgnoreCase));
	}
}
