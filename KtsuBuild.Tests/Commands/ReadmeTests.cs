// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Tests.Commands;

using System.CommandLine;
using System.Text.RegularExpressions;
using KtsuBuild.Tool.Commands;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Holds README.md, the consumer-facing document, to the command tree and the environment the
/// tool reads. A command or iOS variable that exists only in CLAUDE.md is one a consumer cannot
/// find (#186).
/// </summary>
[TestClass]
public partial class ReadmeTests
{
	private static readonly Command[] TopLevelCommands =
	[
		new CiCommand(),
		new BuildCommand(),
		new ReleaseCommand(),
		new VersionCommand(),
		new TestCommand(),
		new MetadataCommand(),
		new WingetCommand(),
		new IosCommand(),
		new ProfileCommand(),
	];

	private static string RepositoryFile(params string[] relativePath)
	{
		DirectoryInfo? directory = new(AppContext.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "KtsuBuild.slnx")))
		{
			directory = directory.Parent;
		}

		Assert.IsNotNull(directory, "Could not find the repository root (KtsuBuild.slnx) above the test output.");
		return File.ReadAllText(Path.Combine([directory.FullName, .. relativePath]));
	}

	private static string ReadReadme() => RepositoryFile("README.md");

	public static IEnumerable<object[]> CommandNames => TopLevelCommands.Select(c => new object[] { c.Name });

	[TestMethod]
	[DynamicData(nameof(CommandNames))]
	public void Readme_HasASectionForEveryCommand(string command) =>
		Assert.IsTrue(ReadReadme().Contains($"### `{command}`", StringComparison.Ordinal), $"README.md has no `### `{command}`` section under CLI Commands.");

	[TestMethod]
	public void Readme_DocumentsEveryIosSubcommandAndOption()
	{
		string readme = ReadReadme();
		foreach (Command subcommand in new IosCommand().Subcommands)
		{
			string heading = $"#### `ios {subcommand.Name}`";
			int start = readme.IndexOf(heading, StringComparison.Ordinal);
			Assert.IsGreaterThanOrEqualTo(0, start, $"README.md has no `{heading}` section.");

			int end = readme.IndexOf("\n###", start + heading.Length, StringComparison.Ordinal);
			string section = end < 0 ? readme[start..] : readme[start..end];
			foreach (Option option in subcommand.Options)
			{
				Assert.IsTrue(section.Contains($"`{option.Name}`", StringComparison.Ordinal), $"README.md's `{heading}` section does not document {option.Name}.");
			}
		}
	}

	public static IEnumerable<object[]> IosEnvironmentVariables()
	{
		string source = RepositoryFile("KtsuBuild", "Configuration", "BuildConfigurationProvider.cs");
		return EnvironmentVariableRead().Matches(source)
			.Select(m => m.Groups[1].Value)
			.Where(name => name.StartsWith("IOS_", StringComparison.Ordinal) || name.StartsWith("APP_STORE_CONNECT_", StringComparison.Ordinal))
			.Distinct()
			.Select(name => new object[] { name });
	}

	[TestMethod]
	[DynamicData(nameof(IosEnvironmentVariables))]
	public void Readme_DocumentsEveryIosEnvironmentVariable(string variable) =>
		Assert.IsTrue(ReadReadme().Contains($"| `{variable}` |", StringComparison.Ordinal), $"README.md's Environment Variables do not list {variable}.");

	[TestMethod]
	public void IosEnvironmentVariables_AreFoundInTheProvider() =>
		// Guards the DynamicData above: a regex that stopped matching would pass vacuously.
		Assert.IsGreaterThanOrEqualTo(12, IosEnvironmentVariables().Count());

	[GeneratedRegex("GetEnvironmentVariable\\(\"([A-Z0-9_]+)\"\\)")]
	private static partial Regex EnvironmentVariableRead();
}
