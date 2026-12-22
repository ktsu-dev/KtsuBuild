// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Tests.Commands;

using KtsuBuild.Tool;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Pins the retirement of Winget publishing (ktsu-dev/KtsuBuild#162).
/// </summary>
/// <remarks>
/// <c>winget generate</c> looked for release zips named for the repository, while the release names
/// them for the executable project, so every app repository following the <c>&lt;Repo&gt;.App</c> /
/// <c>.ConsoleApp</c> / <c>.Tool</c> convention published nothing and the step still succeeded. The
/// decision was to retire it rather than fix it, so neither the command nor the service may return.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class WingetRetiredTests
{
	[TestMethod]
	public async Task Help_ListsNoWingetCommand()
	{
		(int exitCode, string stdout) = await InvokeMainAsync("--help").ConfigureAwait(false);

		Assert.AreEqual(0, exitCode, stdout);
		// A command that is still there, so an empty or failed help output cannot pass this test.
		Assert.Contains("ios", stdout);
		Assert.DoesNotContain("winget", stdout, StringComparison.OrdinalIgnoreCase);
	}

	[TestMethod]
	public async Task WingetGenerate_IsNotACommand()
	{
		// No --version here: System.CommandLine answers its built-in --version with exit code 0
		// before it reports an unknown command.
		(int exitCode, string output) = await InvokeMainAsync("winget", "generate").ConfigureAwait(false);

		Assert.AreNotEqual(0, exitCode, $"Expected 'winget generate' to be rejected, got:\n{output}");
		// The exit code alone cannot tell the two apart: the old command also failed here, for its
		// missing --version. Rejecting 'winget' itself is what shows the command is gone.
		Assert.Contains("Unrecognized command or argument 'winget'", output);
	}

	[TestMethod]
	public void Library_HasNoWingetNamespace()
	{
		string[] wingetTypes = [.. typeof(KtsuBuild.Utilities.TestProjects).Assembly.GetTypes()
			.Where(t => t.Namespace?.StartsWith("KtsuBuild.Winget", StringComparison.Ordinal) == true
				|| t.Name.Contains("Winget", StringComparison.Ordinal))
			.Select(t => t.FullName!)];

		Assert.IsEmpty(wingetTypes, $"Winget types are still in KtsuBuild: {string.Join(", ", wingetTypes)}");
	}

	private static async Task<(int ExitCode, string Output)> InvokeMainAsync(params string[] args)
	{
		TextWriter originalOut = Console.Out;
		TextWriter originalError = Console.Error;
		using StringWriter output = new();
		Console.SetOut(output);
		Console.SetError(output);
		try
		{
			int exitCode = await Program.Main(args).ConfigureAwait(false);
			return (exitCode, output.ToString());
		}
		finally
		{
			Console.SetOut(originalOut);
			Console.SetError(originalError);
		}
	}
}
