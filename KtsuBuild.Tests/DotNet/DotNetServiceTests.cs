// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Tests.DotNet;

using System.Linq;
using System.Runtime.InteropServices;
using KtsuBuild.Abstractions;
using KtsuBuild.DotNet;
using KtsuBuild.Tests.Helpers;
using KtsuBuild.Tests.Mocks;
using NSubstitute;

[TestClass]
public class DotNetServiceTests
{
	private IProcessRunner _processRunner = null!;
	private DotNetService _service = null!;
	private string _tempDir = null!;
	private string _toolsDir = null!;
	private string? _mergeArguments;

	public TestContext TestContext { get; set; } = null!;

	[TestInitialize]
	public void Setup()
	{
		_processRunner = Substitute.For<IProcessRunner>();
		_tempDir = TestHelpers.CreateTempDir("DotNetSvc");

		// Helper tools go to a directory this run owns, so a tool already installed on the machine
		// cannot make the install path look as though it had run when it had not.
		_toolsDir = Path.Combine(_tempDir, "tools");
		_service = new DotNetService(_processRunner, new MockBuildLogger(), _toolsDir);
		_mergeArguments = null;
	}

	[TestCleanup]
	public void Cleanup()
	{
		if (Directory.Exists(_tempDir))
		{
			Directory.Delete(_tempDir, recursive: true);
		}
	}

	// RestoreAsync

	[TestMethod]
	public async Task RestoreAsync_Success_Completes()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.RestoreAsync(_tempDir).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("restore")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task RestoreAsync_LockedMode_IncludesLockedModeFlag()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.RestoreAsync(_tempDir, lockedMode: true).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("--locked-mode")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task RestoreAsync_NotLockedMode_OmitsLockedModeFlag()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.RestoreAsync(_tempDir, lockedMode: false).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => !a.Contains("--locked-mode")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task RestoreAsync_Failure_ThrowsInvalidOperationException()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(1);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.RestoreAsync(_tempDir)).ConfigureAwait(false);
	}

	// BuildAsync

	[TestMethod]
	public async Task BuildAsync_Success_Completes()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.BuildAsync(_tempDir).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("build") && a.Contains("--configuration Release")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task BuildAsync_AdditionalArgs_AppendsToCommand()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.BuildAsync(_tempDir, additionalArgs: "-maxCpuCount:1").ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("-maxCpuCount:1")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task BuildAsync_FirstFailRetrySucceeds_Completes()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(1, 0);

		await _service.BuildAsync(_tempDir).ConfigureAwait(false);

		// Should have been called twice (first attempt + retry)
		await _processRunner.Received(2).RunWithCallbackAsync("dotnet",
			Arg.Any<string>(),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task BuildAsync_RetryIsVerboseAndIncremental()
	{
		List<string> invocations = [];
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Do<string>(invocations.Add), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(1, 0);

		await _service.BuildAsync(_tempDir, additionalArgs: "-maxCpuCount:1", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

		Assert.HasCount(2, invocations);
		Assert.Contains("Verbosity=quiet", invocations[0]);
		Assert.Contains("--no-incremental", invocations[0]);

		// The retry announces detailed verbosity, so it has to deliver it, and the first pass already did
		// the full rebuild, so repeating --no-incremental would only cost time.
		string retry = invocations[1];
		Assert.Contains("-v:detailed", retry);
		Assert.DoesNotContain("Verbosity=quiet", retry);
		Assert.DoesNotContain("--no-incremental", retry);
		Assert.Contains("--configuration Release", retry);
		Assert.Contains("--no-restore", retry);
		Assert.Contains("-maxCpuCount:1", retry);
	}

	[TestMethod]
	public async Task BuildAsync_BothAttemptsFail_ThrowsInvalidOperationException()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(1);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.BuildAsync(_tempDir)).ConfigureAwait(false);
	}

	// TestAsync

	[TestMethod]
	public async Task TestAsync_NoTestProjects_SkipsExecution()
	{
		// No .csproj files in tempDir, so no test projects to find
		await _service.TestAsync(_tempDir).ConfigureAwait(false);

		// RunWithCallbackAsync should not be called for dotnet test
		await _processRunner.DidNotReceive().RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("test")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestAsync_WithTestProjects_RunsDotnetTest()
	{
		// Create a test project file
		string projDir = Path.Combine(_tempDir, "MyProject.Tests");
		Directory.CreateDirectory(projDir);
		await File.WriteAllTextAsync(Path.Combine(projDir, "MyProject.Tests.csproj"),
			"<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>").ConfigureAwait(false);

		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.TestAsync(_tempDir).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("test")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestAsync_Failure_ThrowsInvalidOperationException()
	{
		string projDir = Path.Combine(_tempDir, "MyProject.Tests");
		Directory.CreateDirectory(projDir);
		await File.WriteAllTextAsync(Path.Combine(projDir, "MyProject.Tests.csproj"),
			"<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>").ConfigureAwait(false);

		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(1);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.TestAsync(_tempDir)).ConfigureAwait(false);
	}

	// What Microsoft.Testing.Platform writes for a test project: its ResultSummary outcome and counters.
	// A project whose test host died is still given a TRX by the orchestrator, marked Failed with
	// nothing counted, which is what tells a crash apart from the coverage collector's teardown flake.
	private const string CompletedTrx = """
		<?xml version="1.0" encoding="utf-8"?>
		<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
		  <ResultSummary outcome="Completed">
		    <Counters total="3" executed="2" passed="2" failed="0" error="0" timeout="0" aborted="0" inconclusive="0" passedButRunAborted="0" notRunnable="0" notExecuted="1" disconnected="0" warning="0" completed="0" inProgress="0" pending="0" />
		  </ResultSummary>
		</TestRun>
		""";

	private const string CrashedTrx = """
		<?xml version="1.0" encoding="utf-8"?>
		<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
		  <ResultSummary outcome="Failed">
		    <Counters total="0" executed="0" passed="0" failed="0" error="0" timeout="0" aborted="0" inconclusive="0" passedButRunAborted="0" notRunnable="0" notExecuted="0" disconnected="0" warning="0" completed="0" inProgress="0" pending="0" />
		  </ResultSummary>
		</TestRun>
		""";

	private const string FailedTestTrx = """
		<?xml version="1.0" encoding="utf-8"?>
		<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
		  <ResultSummary outcome="Completed">
		    <Counters total="2" executed="2" passed="1" failed="1" error="0" timeout="0" aborted="0" inconclusive="0" passedButRunAborted="0" notRunnable="0" notExecuted="0" disconnected="0" warning="0" completed="0" inProgress="0" pending="0" />
		  </ResultSummary>
		</TestRun>
		""";

	private async Task CreateTestProjectAsync()
	{
		string projDir = Path.Combine(_tempDir, "MyProject.Tests");
		Directory.CreateDirectory(projDir);
		await File.WriteAllTextAsync(Path.Combine(projDir, "MyProject.Tests.csproj"),
			"<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>").ConfigureAwait(false);
	}

	// Each run writes the given TRX files into the results directory, as the test platform does, and
	// exits with the given code. The directory is emptied at the start of the run, so they have to be
	// written while it runs rather than before.
	private void TestRunWrites(int exitCode, params (string Name, string Content)[] trxFiles) =>
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(_ =>
			{
				string testResults = Path.Combine(_tempDir, "coverage", "TestResults");
				foreach ((string name, string content) in trxFiles)
				{
					File.WriteAllText(Path.Combine(testResults, name), content);
				}

				return exitCode;
			});

	private Task<int> ReceivedTestRuns(int count) =>
		_processRunner.Received(count).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("test")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>());

	[TestMethod]
	public async Task TestAsync_ExitCode7WithEveryProjectCompleted_AcceptsTheRunWithoutRetrying()
	{
		await CreateTestProjectAsync().ConfigureAwait(false);

		// Exit code 7 after every project's results came back complete is the coverage collector
		// dropping its pipe at teardown. A skipped test counts as not executed and does not change that.
		TestRunWrites(7, ("A.Tests_net10.0_x64.trx", CompletedTrx), ("B.Tests_net10.0_x64.trx", CompletedTrx));

		await _service.TestAsync(_tempDir).ConfigureAwait(false);

		await ReceivedTestRuns(1).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestAsync_ExitCode7WithACrashedTestHost_FailsNamingTheProjectWithoutRetrying()
	{
		await CreateTestProjectAsync().ConfigureAwait(false);

		// One project's test host died part of the way through, so some of its tests never ran.
		TestRunWrites(7, ("A.Tests_net10.0_x64.trx", CompletedTrx), ("B.Tests_net10.0_x64.trx", CrashedTrx));

		InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.TestAsync(_tempDir)).ConfigureAwait(false);

		StringAssert.Contains(exception.Message, "test host");
		StringAssert.Contains(exception.Message, "B.Tests_net10.0_x64");
		Assert.IsFalse(exception.Message.Contains("A.Tests_net10.0_x64", StringComparison.Ordinal), "A.Tests completed.");
		await ReceivedTestRuns(1).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestAsync_ExitCode7WithAFailedTest_Fails()
	{
		await CreateTestProjectAsync().ConfigureAwait(false);
		TestRunWrites(7, ("A.Tests_net10.0_x64.trx", FailedTestTrx));

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.TestAsync(_tempDir)).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestAsync_ExitCode7WithNoTestResults_Fails()
	{
		await CreateTestProjectAsync().ConfigureAwait(false);
		TestRunWrites(7);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.TestAsync(_tempDir)).ConfigureAwait(false);

		await ReceivedTestRuns(1).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestAsync_ExitCode7WithUnreadableTestResults_Fails()
	{
		await CreateTestProjectAsync().ConfigureAwait(false);
		TestRunWrites(7, ("A.Tests_net10.0_x64.trx", "<TestRun"));

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.TestAsync(_tempDir)).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestAsync_RealFailure_ThrowsImmediatelyWithoutRetry()
	{
		string projDir = Path.Combine(_tempDir, "MyProject.Tests");
		Directory.CreateDirectory(projDir);
		await File.WriteAllTextAsync(Path.Combine(projDir, "MyProject.Tests.csproj"),
			"<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>").ConfigureAwait(false);

		// Exit code 2 is a genuine test failure (non-zero failed count) and must not be retried.
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(2);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.TestAsync(_tempDir)).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("test")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	// TestProjectAsync

	[TestMethod]
	public async Task TestProjectAsync_PassesTheProjectPathToDotnet()
	{
		string project = Path.Combine(_tempDir, "Foo.Tests", "Foo.Tests.csproj");
		string? captured = null;
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Do<string>(a => captured = a), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.TestProjectAsync(project, _tempDir, "Release", "coverage").ConfigureAwait(false);

		Assert.IsNotNull(captured);
		StringAssert.Contains(captured, $"test --project \"{project}\" --configuration");
		StringAssert.Contains(captured, "--coverage --coverage-output-format");
	}

	[TestMethod]
	public async Task TestProjectAsync_EmptyProjectPath_ThrowsWithoutRunningAnyTests()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await Assert.ThrowsExactlyAsync<ArgumentException>(
			() => _service.TestProjectAsync(string.Empty, _tempDir, "Release", "coverage")).ConfigureAwait(false);

		await _processRunner.DidNotReceive().RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestProjectAsync_AcceptsTheCoverageCollectorFlakeWhenTheProjectCompleted()
	{
		// Exit code 7 with the project's results complete is the coverage collector dropping its
		// instrumentation pipe during teardown, not a test failure, and the run is not repeated.
		string project = Path.Combine(_tempDir, "Foo.Tests", "Foo.Tests.csproj");
		TestRunWrites(7, ("Foo.Tests_net10.0_x64.trx", CompletedTrx));

		await _service.TestProjectAsync(project, _tempDir, "Release", "coverage").ConfigureAwait(false);

		await ReceivedTestRuns(1).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestProjectAsync_FailsWhenItsTestHostCrashed()
	{
		string project = Path.Combine(_tempDir, "Foo.Tests", "Foo.Tests.csproj");
		TestRunWrites(7, ("Foo.Tests_net10.0_x64.trx", CrashedTrx));

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.TestProjectAsync(project, _tempDir, "Release", "coverage")).ConfigureAwait(false);

		await ReceivedTestRuns(1).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestProjectAsync_ThrowsOnAGenuineTestFailure()
	{
		string project = Path.Combine(_tempDir, "Foo.Tests", "Foo.Tests.csproj");
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(2);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.TestProjectAsync(project, _tempDir, "Release", "coverage")).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestProjectAsyncAddsNoBuildWhenAsked()
	{
		string captured = await CaptureTestProjectArgsAsync(noBuild: true).ConfigureAwait(false);

		StringAssert.Contains(captured, "--no-build");
	}

	// The default must stay a building run. A caller that forgets the option and silently skips
	// the build would test whatever happened to be in bin from a previous run.
	[TestMethod]
	public async Task TestProjectAsyncOmitsNoBuildByDefault()
	{
		string captured = await CaptureTestProjectArgsAsync(noBuild: false).ConfigureAwait(false);

		Assert.IsFalse(captured.Contains("--no-build", StringComparison.Ordinal), captured);
	}

	// `dotnet test` silently ignores a positional path it cannot resolve and falls back to the
	// current directory, so a scoped run would quietly test the whole solution and report zero
	// tests with one error per assembly. `--project` rejects a bad path instead. This was not
	// hypothetical: it failed 13 of 14 projects in CI while passing locally.
	[TestMethod]
	public async Task TestProjectAsyncSelectsTheProjectWithTheProjectOption()
	{
		string captured = await CaptureTestProjectArgsAsync(noBuild: false).ConfigureAwait(false);

		StringAssert.Contains(captured, "--project ");
	}

	[TestMethod]
	public async Task TestProjectAsyncDoesNotPassThePathPositionally()
	{
		string captured = await CaptureTestProjectArgsAsync(noBuild: false).ConfigureAwait(false);

		Assert.IsFalse(captured.Contains("test \"", StringComparison.Ordinal), captured);
	}

	// A test run needs the host's native assets and nothing else. Without the pin, every project's
	// output carries natives for all sixteen runtime identifiers the packages ship, which measured
	// 115 MB for the smallest test project in ImGuiApp against 39 MB pinned.
	[TestMethod]
	public async Task TestProjectAsyncPinsTheHostRuntimeWhenAsked()
	{
		string captured = await CaptureTestProjectArgsAsync(hostRuntimeOnly: true).ConfigureAwait(false);

		StringAssert.Contains(captured, $"-p:RuntimeIdentifier={RuntimeInformation.RuntimeIdentifier}");
		StringAssert.Contains(captured, "-p:SelfContained=false");
	}

	// The default must stay runtime-agnostic. Pinning by default would change what every existing
	// caller produces, including the whole-workspace run that `ci` depends on.
	[TestMethod]
	public async Task TestProjectAsyncIsRuntimeAgnosticByDefault()
	{
		string captured = await CaptureTestProjectArgsAsync(hostRuntimeOnly: false).ConfigureAwait(false);

		Assert.IsFalse(captured.Contains("RuntimeIdentifier", StringComparison.Ordinal), captured);
		Assert.IsFalse(captured.Contains("SelfContained", StringComparison.Ordinal), captured);
	}

	// The whole-workspace run must not gain a selector, because it deliberately tests everything
	// the host can build and `dotnet test` defaults to the current directory for that.
	[TestMethod]
	public async Task TestAsyncPassesNoProjectSelector()
	{
		Directory.CreateDirectory(Path.Combine(_tempDir, "Foo.Tests"));
		await File.WriteAllTextAsync(
			Path.Combine(_tempDir, "Foo.Tests", "Foo.Tests.csproj"),
			"<Project><PropertyGroup><IsTestProject>true</IsTestProject><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>").ConfigureAwait(false);
		string? captured = null;
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Do<string>(a => captured = a), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.TestAsync(_tempDir, "Release", "coverage").ConfigureAwait(false);

		Assert.IsNotNull(captured);
		Assert.IsFalse(captured.Contains("--project", StringComparison.Ordinal), captured);
	}

	// KtsuHostRuntimeOnly is what `test all` sets to ask ktsu.Sdk for a per-project runtime identifier
	// on the whole-workspace run. This is the property test all switched to after the per-project loop
	// it replaced measured slower than an unpinned single invocation.
	[TestMethod]
	public async Task TestAsyncSetsKtsuHostRuntimeOnlyWhenAsked()
	{
		string captured = await CaptureTestArgsAsync(hostRuntimeOnly: true).ConfigureAwait(false);

		StringAssert.Contains(captured, "-p:KtsuHostRuntimeOnly=true");
	}

	// The default must stay exactly what every existing caller, including `ci`, already produces.
	[TestMethod]
	public async Task TestAsyncOmitsKtsuHostRuntimeOnlyByDefault()
	{
		string captured = await CaptureTestArgsAsync(hostRuntimeOnly: false).ConfigureAwait(false);

		Assert.IsFalse(captured.Contains("KtsuHostRuntimeOnly", StringComparison.Ordinal), captured);
	}

	// This is the failure mode the whole design exists to avoid. A workspace-wide run must never pass
	// -p:RuntimeIdentifier: MSBuild rejects a global runtime identifier on a solution build with
	// NETSDK1134 ("Building a solution with a specific RuntimeIdentifier is not supported"), whether or
	// not the host runtime pin is requested.
	[TestMethod]
	public async Task TestAsyncNeverPassesRuntimeIdentifier()
	{
		string captured = await CaptureTestArgsAsync(hostRuntimeOnly: true).ConfigureAwait(false);

		Assert.IsFalse(captured.Contains("RuntimeIdentifier", StringComparison.Ordinal), captured);
	}

	private async Task<string> CaptureTestArgsAsync(bool hostRuntimeOnly)
	{
		Directory.CreateDirectory(Path.Combine(_tempDir, "Foo.Tests"));
		await File.WriteAllTextAsync(
			Path.Combine(_tempDir, "Foo.Tests", "Foo.Tests.csproj"),
			"<Project><PropertyGroup><IsTestProject>true</IsTestProject><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>", TestContext.CancellationToken).ConfigureAwait(false);
		string? captured = null;
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Do<string>(a => captured = a), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.TestAsync(_tempDir, "Release", "coverage", hostRuntimeOnly, cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

		Assert.IsNotNull(captured);
		return captured;
	}

	private async Task<string> CaptureTestProjectArgsAsync(bool noBuild = false, bool hostRuntimeOnly = false)
	{
		string project = Path.Combine(_tempDir, "Foo.Tests", "Foo.Tests.csproj");
		string? captured = null;
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Do<string>(a => captured = a), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.TestProjectAsync(project, _tempDir, "Release", "coverage", noBuild, hostRuntimeOnly, cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

		Assert.IsNotNull(captured);
		return captured;
	}

	// PackAsync

	[TestMethod]
	public async Task PackAsync_NoProjects_SkipsExecution()
	{
		string outputPath = Path.Combine(_tempDir, "output");

		await _service.PackAsync(_tempDir, outputPath).ConfigureAwait(false);

		await _processRunner.DidNotReceive().RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("pack")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task PackAsync_ExcludesTestProjects_FromPacking()
	{
		// Create a library project and a test project
		string libDir = Path.Combine(_tempDir, "MyLib");
		Directory.CreateDirectory(libDir);
		await File.WriteAllTextAsync(Path.Combine(libDir, "MyLib.csproj"),
			"<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>").ConfigureAwait(false);

		string testDir = Path.Combine(_tempDir, "MyLib.Tests");
		Directory.CreateDirectory(testDir);
		await File.WriteAllTextAsync(Path.Combine(testDir, "MyLib.Tests.csproj"),
			"<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>").ConfigureAwait(false);

		string outputPath = Path.Combine(_tempDir, "output");
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.PackAsync(_tempDir, outputPath).ConfigureAwait(false);

		// Should only pack the library, not the test project
		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("pack") && a.Contains("MyLib.csproj") && !a.Contains("Tests")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task PackAsync_ExcludesSampleAndDemoLibraries_FromPacking()
	{
		const string Library = "<Project Sdk=\"ktsu.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>";

		string libDir = Path.Combine(_tempDir, "MyLib");
		Directory.CreateDirectory(libDir);
		await File.WriteAllTextAsync(Path.Combine(libDir, "MyLib.csproj"), Library).ConfigureAwait(false);

		string sampleDir = Path.Combine(_tempDir, "samples", "Foo");
		Directory.CreateDirectory(sampleDir);
		await File.WriteAllTextAsync(Path.Combine(sampleDir, "Foo.csproj"), Library).ConfigureAwait(false);

		string demoDir = Path.Combine(_tempDir, "MyLib.Demo");
		Directory.CreateDirectory(demoDir);
		await File.WriteAllTextAsync(Path.Combine(demoDir, "MyLib.Demo.csproj"), Library).ConfigureAwait(false);

		string outputPath = Path.Combine(_tempDir, "output");
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.PackAsync(_tempDir, outputPath).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.StartsWith("pack ", StringComparison.Ordinal) && a.Contains("MyLib.csproj", StringComparison.Ordinal)),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
		await _processRunner.DidNotReceive().RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("Foo.csproj", StringComparison.Ordinal) || a.Contains("MyLib.Demo.csproj", StringComparison.Ordinal)),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task PackAsync_PassesSolutionContext_DiscoveringSlnx()
	{
		// A nested library plus a .slnx solution at the workspace root.
		string libDir = Path.Combine(_tempDir, "Providers", "Json");
		Directory.CreateDirectory(libDir);
		await File.WriteAllTextAsync(Path.Combine(libDir, "Json.csproj"),
			"<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>").ConfigureAwait(false);
		await File.WriteAllTextAsync(Path.Combine(_tempDir, "MySolution.slnx"), "<Solution><Project Path=\"Providers/Json/Json.csproj\" /></Solution>").ConfigureAwait(false);

		string outputPath = Path.Combine(_tempDir, "output");
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.PackAsync(_tempDir, outputPath).ConfigureAwait(false);

		// Pack must carry solution context so ktsu.Sdk resolves LICENSE.md/version/PackageId,
		// and must discover the .slnx solution for SolutionName.
		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("pack") && a.Contains("-p:SolutionDir=") && a.Contains("-p:SolutionName=\"MySolution\"")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	// Restore and build run at the workspace root, so they cover only the solution's projects. Pack
	// used to pick every .csproj on disk, and dotnet pack --no-build failed one outside the solution
	// with NETSDK1004 (no assets file), aborting the release after a green build and test.

	[TestMethod]
	public async Task PackAsync_ProjectOutsideTheSlnx_IsSkippedAndNamed()
	{
		const string Library = "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>";
		Directory.CreateDirectory(Path.Combine(_tempDir, "Lib"));
		await File.WriteAllTextAsync(Path.Combine(_tempDir, "Lib", "Lib.csproj"), Library, TestContext.CancellationToken).ConfigureAwait(false);
		Directory.CreateDirectory(Path.Combine(_tempDir, "stray"));
		await File.WriteAllTextAsync(Path.Combine(_tempDir, "stray", "Stray.csproj"), Library, TestContext.CancellationToken).ConfigureAwait(false);
		await File.WriteAllTextAsync(Path.Combine(_tempDir, "Repro.slnx"), "<Solution><Folder Name=\"/src/\"><Project Path=\"Lib/Lib.csproj\" /></Folder></Solution>", TestContext.CancellationToken).ConfigureAwait(false);

		RecordingBuildLogger logger = new();
		DotNetService service = new(_processRunner, logger, _toolsDir);
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await service.PackAsync(_tempDir, Path.Combine(_tempDir, "staging"), cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.StartsWith("pack ", StringComparison.Ordinal) && a.Contains("Lib.csproj", StringComparison.Ordinal)),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
		await _processRunner.DidNotReceive().RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("Stray.csproj", StringComparison.Ordinal)),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
		Assert.IsTrue(RecordingBuildLogger.Any(logger.Infos, "Skipping Stray: it is not in the solution"));
	}

	[TestMethod]
	public async Task PackAsync_ProjectOutsideTheSln_WithBackslashPaths_IsSkipped()
	{
		const string Library = "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>";
		Directory.CreateDirectory(Path.Combine(_tempDir, "src", "Lib"));
		await File.WriteAllTextAsync(Path.Combine(_tempDir, "src", "Lib", "Lib.csproj"), Library, TestContext.CancellationToken).ConfigureAwait(false);
		Directory.CreateDirectory(Path.Combine(_tempDir, "templates", "Template"));
		await File.WriteAllTextAsync(Path.Combine(_tempDir, "templates", "Template", "Template.csproj"), Library, TestContext.CancellationToken).ConfigureAwait(false);
		await File.WriteAllTextAsync(Path.Combine(_tempDir, "Repro.sln"),
			"Microsoft Visual Studio Solution File, Format Version 12.00\n" +
			"Project(\"{9A19103F-16F7-4668-BE54-9A1E7A4F7556}\") = \"Lib\", \"src\\Lib\\Lib.csproj\", \"{11111111-1111-1111-1111-111111111111}\"\nEndProject\n",
			TestContext.CancellationToken).ConfigureAwait(false);
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.PackAsync(_tempDir, Path.Combine(_tempDir, "staging"), cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.StartsWith("pack ", StringComparison.Ordinal) && a.Contains("Lib.csproj", StringComparison.Ordinal)),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
		await _processRunner.DidNotReceive().RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("Template.csproj", StringComparison.Ordinal)),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	// A failed pack used to be logged as a warning and skipped, so the release tagged and published
	// without that package on a green run, and the next run had no commits to release it from. Every
	// project is still attempted, so one run names every failure, and then the pack fails.
	[TestMethod]
	public async Task PackAsync_PackFailure_PacksTheRestThenThrowsNamingEveryFailure()
	{
		foreach (string name in new[] { "Alpha", "Beta", "Gamma" })
		{
			string dir = Path.Combine(_tempDir, name);
			Directory.CreateDirectory(dir);
			await File.WriteAllTextAsync(Path.Combine(dir, $"{name}.csproj"),
				"<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>").ConfigureAwait(false);
		}

		string outputPath = Path.Combine(_tempDir, "output");
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(call => ((string)call[1]).Contains("Gamma.csproj") ? 0 : 1);

		InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.PackAsync(_tempDir, outputPath)).ConfigureAwait(false);

		StringAssert.Contains(exception.Message, "Alpha (exit code 1)");
		StringAssert.Contains(exception.Message, "Beta (exit code 1)");
		Assert.DoesNotContain("Gamma", exception.Message);
		await _processRunner.Received(3).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.StartsWith("pack ", StringComparison.Ordinal)),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task PackAsync_SuccessfulPackThatProducesNoPackage_DoesNotThrow()
	{
		string libDir = Path.Combine(_tempDir, "NotPackable");
		Directory.CreateDirectory(libDir);
		await File.WriteAllTextAsync(Path.Combine(libDir, "NotPackable.csproj"),
			"<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>").ConfigureAwait(false);

		string outputPath = Path.Combine(_tempDir, "output");
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		// IsPackable=false makes dotnet pack a no-op that exits 0, which is not a failure.
		await _service.PackAsync(_tempDir, outputPath).ConfigureAwait(false);

		Assert.IsEmpty(Directory.GetFiles(outputPath, "*.nupkg"));
	}

	[TestMethod]
	public async Task PackAsync_CreatesOutputDirectory()
	{
		string outputPath = Path.Combine(_tempDir, "staging", "packages");

		await _service.PackAsync(_tempDir, outputPath).ConfigureAwait(false);

		Assert.IsTrue(Directory.Exists(outputPath), "Output directory should be created");
	}

	// PublishAsync

	private static PublishOptions PublishOpts(string workingDirectory, string outputPath, bool selfContained = true, bool singleFile = false) => new()
	{
		WorkingDirectory = workingDirectory,
		ProjectPath = "project.csproj",
		OutputPath = outputPath,
		Runtime = "win-x64",
		SelfContained = selfContained,
		SingleFile = singleFile,
	};

	[TestMethod]
	public async Task PublishAsync_Success_Completes()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		string outputPath = Path.Combine(_tempDir, "publish");
		await _service.PublishAsync(PublishOpts(_tempDir, outputPath)).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("publish") && a.Contains("--runtime win-x64")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task PublishAsync_SelfContained_IncludesSelfContainedFlag()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		string outputPath = Path.Combine(_tempDir, "publish");
		await _service.PublishAsync(PublishOpts(_tempDir, outputPath, selfContained: true)).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("--self-contained true")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task PublishAsync_NotSelfContained_IncludesNotSelfContainedFlag()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		string outputPath = Path.Combine(_tempDir, "publish");
		await _service.PublishAsync(PublishOpts(_tempDir, outputPath, selfContained: false)).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("--self-contained false")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task PublishAsync_SingleFile_IncludesSingleFileFlag()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		string outputPath = Path.Combine(_tempDir, "publish");
		await _service.PublishAsync(PublishOpts(_tempDir, outputPath, singleFile: true)).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("PublishSingleFile=true")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	// A multi-targeted project cannot be published without -f (NETSDK1129, #351).
	[TestMethod]
	public async Task PublishAsync_WithFramework_PassesFramework()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		PublishOptions options = PublishOpts(_tempDir, Path.Combine(_tempDir, "publish"));
		options.Framework = "net10.0";
		await _service.PublishAsync(options).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("publish \"project.csproj\" -f net10.0 --configuration")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task PublishAsync_WithoutFramework_PassesNoFramework()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.PublishAsync(PublishOpts(_tempDir, Path.Combine(_tempDir, "publish"))).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("publish \"project.csproj\" --configuration") && !a.Contains(" -f ")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	[DataRow("net10.0;net10.0-ios", "net10.0")]
	[DataRow("net9.0;net10.0", "net10.0")]
	[DataRow("net8.0;net10.0;net9.0", "net10.0")]
	[DataRow("net10.0-ios;net9.0", "net9.0")]
	[DataRow("netstandard2.0;net8.0", "net8.0")]
	[DataRow("net10.0-ios;net10.0-android", null)]
	[DataRow("netstandard2.0;netstandard2.1", null)]
	public void SelectDesktopPublishFramework_ChoosesHighestNeutralFramework(string targetFrameworks, string? expected)
	{
		ArgumentNullException.ThrowIfNull(targetFrameworks);
		Assert.AreEqual(expected, DotNetService.SelectDesktopPublishFramework(targetFrameworks.Split(';')));
	}

	[TestMethod]
	public async Task GetLiteralTargetFrameworks_SkipsPropertyReferences()
	{
		string project = Path.Combine(_tempDir, "Head.csproj");
		await File.WriteAllTextAsync(project, "<Project><PropertyGroup><TargetFrameworks>$(KtsuTfms);net10.0;net10.0-ios</TargetFrameworks></PropertyGroup></Project>").ConfigureAwait(false);

		Assert.AreEqual("net10.0;net10.0-ios", string.Join(";", DotNetService.GetLiteralTargetFrameworks(project)));
	}

	[TestMethod]
	public async Task PublishAsync_Failure_ThrowsInvalidOperationException()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(1);

		string outputPath = Path.Combine(_tempDir, "publish");
		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.PublishAsync(PublishOpts(_tempDir, outputPath))).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task PublishAsync_CreatesOutputDirectory()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		string outputPath = Path.Combine(_tempDir, "deep", "publish", "dir");
		await _service.PublishAsync(PublishOpts(_tempDir, outputPath)).ConfigureAwait(false);

		Assert.IsTrue(Directory.Exists(outputPath));
	}

	// GetProjectFiles

	[TestMethod]
	public void GetProjectFiles_FindsCsprojFiles()
	{
		string dir = Path.Combine(_tempDir, "MyProject");
		Directory.CreateDirectory(dir);
		File.WriteAllText(Path.Combine(dir, "MyProject.csproj"), "<Project />");

		IReadOnlyList<string> files = _service.GetProjectFiles(_tempDir);

		Assert.AreEqual(1, files.Count);
		Assert.IsTrue(files[0].EndsWith("MyProject.csproj", StringComparison.Ordinal));
	}

	// The paths go to dotnet running inside the workspace, so a relative one was resolved a second
	// time there: dotnet pack "repo/src/Lib/Lib.csproj" from repo failed with MSB1009.
	[TestMethod]
	[DoNotParallelize]
	public void GetProjectFiles_RelativeDirectory_ReturnsAbsolutePaths()
	{
		string dir = Path.Combine(_tempDir, "MyProject");
		Directory.CreateDirectory(dir);
		File.WriteAllText(Path.Combine(dir, "MyProject.csproj"), "<Project />");
		string original = Directory.GetCurrentDirectory();

		// Expected as the process directory reports it: on macOS the temp path is reached through a
		// symlink (/var to /private/var), so it can differ from _tempDir.
		string project;
		IReadOnlyList<string> files;
		try
		{
			Directory.SetCurrentDirectory(Path.GetDirectoryName(_tempDir)!);
			project = Path.Combine(Directory.GetCurrentDirectory(), Path.GetFileName(_tempDir), "MyProject", "MyProject.csproj");
			files = _service.GetProjectFiles(Path.GetFileName(_tempDir));
		}
		finally
		{
			Directory.SetCurrentDirectory(original);
		}

		Assert.HasCount(1, files);
		Assert.AreEqual(project, files[0]);
	}

	[TestMethod]
	public void GetProjectFiles_ReturnsEmptyForNoProjects()
	{
		IReadOnlyList<string> files = _service.GetProjectFiles(_tempDir);

		Assert.AreEqual(0, files.Count);
	}

	// IsExecutableProject

	[TestMethod]
	public void IsExecutableProject_OutputTypeExe_ReturnsTrue()
	{
		string projPath = Path.Combine(_tempDir, "App.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><OutputType>Exe</OutputType></PropertyGroup></Project>");

		Assert.IsTrue(_service.IsExecutableProject(projPath));
	}

	[TestMethod]
	public void IsExecutableProject_OutputTypeWinExe_ReturnsTrue()
	{
		string projPath = Path.Combine(_tempDir, "App.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><OutputType>WinExe</OutputType></PropertyGroup></Project>");

		Assert.IsTrue(_service.IsExecutableProject(projPath));
	}

	[TestMethod]
	public void IsExecutableProject_SdkApp_ReturnsTrue()
	{
		string projPath = Path.Combine(_tempDir, "App.csproj");
		File.WriteAllText(projPath, "<Project Sdk=\"ktsu.Sdk.App/1.0.0\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		Assert.IsTrue(_service.IsExecutableProject(projPath));
	}

	[TestMethod]
	public void IsExecutableProject_SdkAppElementForm_ReturnsTrue()
	{
		// The standard ktsu.dev shape: multiple <Sdk Name="..." /> elements rather than a
		// single Sdk="..." attribute on <Project>.
		string projPath = Path.Combine(_tempDir, "App.csproj");
		File.WriteAllText(projPath, """
			<Project>
				<Sdk Name="Microsoft.NET.Sdk" />
				<Sdk Name="ktsu.Sdk" />
				<Sdk Name="ktsu.Sdk.App" />
				<PropertyGroup>
					<TargetFramework>net10.0</TargetFramework>
				</PropertyGroup>
			</Project>
			""");

		Assert.IsTrue(_service.IsExecutableProject(projPath));
	}

	// Every executable ktsu.Sdk suffix, across both reference forms. These SDKs set OutputType
	// themselves, so a consuming project carries no literal <OutputType> element and the SDK
	// reference is the only signal that the project produces a binary. The two axes — the form
	// of the reference and the set of names recognised — have drifted apart once already, so
	// both are covered for every suffix.

	[TestMethod]
	[DataRow("ktsu.Sdk.App")]
	[DataRow("ktsu.Sdk.ConsoleApp")]
	[DataRow("ktsu.Sdk.iOS")]
	[DataRow("ktsu.Sdk.Windows")]
	[DataRow("ktsu.Sdk.Linux")]
	[DataRow("ktsu.Sdk.macOS")]
	public void IsExecutableProject_ExecutableSdkAttributeForm_ReturnsTrue(string sdk)
	{
		string projPath = Path.Combine(_tempDir, "App.csproj");
		File.WriteAllText(projPath, $"<Project Sdk=\"{sdk}/1.0.0\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		Assert.IsTrue(_service.IsExecutableProject(projPath), $"{sdk} produces an executable");
	}

	[TestMethod]
	[DataRow("ktsu.Sdk.App")]
	[DataRow("ktsu.Sdk.ConsoleApp")]
	[DataRow("ktsu.Sdk.iOS")]
	[DataRow("ktsu.Sdk.Windows")]
	[DataRow("ktsu.Sdk.Linux")]
	[DataRow("ktsu.Sdk.macOS")]
	public void IsExecutableProject_ExecutableSdkElementForm_ReturnsTrue(string sdk)
	{
		string projPath = Path.Combine(_tempDir, "App.csproj");
		File.WriteAllText(projPath, $"""
			<Project>
				<Sdk Name="Microsoft.NET.Sdk" />
				<Sdk Name="ktsu.Sdk" />
				<Sdk Name="{sdk}" />
				<PropertyGroup>
					<TargetFramework>net10.0</TargetFramework>
				</PropertyGroup>
			</Project>
			""");

		Assert.IsTrue(_service.IsExecutableProject(projPath), $"{sdk} produces an executable");
	}

	[TestMethod]
	public void IsExecutableProject_SdkToolAttributeForm_ReturnsFalse()
	{
		// ktsu.Sdk.Tool is deliberately excluded: tool packages are framework-dependent and
		// RID-agnostic, so RID zips would be wrong for them.
		string projPath = Path.Combine(_tempDir, "Cli.csproj");
		File.WriteAllText(projPath, "<Project Sdk=\"ktsu.Sdk.Tool/1.0.0\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		Assert.IsFalse(_service.IsExecutableProject(projPath));
	}

	[TestMethod]
	public void IsExecutableProject_SdkToolElementForm_ReturnsFalse()
	{
		string projPath = Path.Combine(_tempDir, "Cli.csproj");
		File.WriteAllText(projPath, """
			<Project>
				<Sdk Name="Microsoft.NET.Sdk" />
				<Sdk Name="ktsu.Sdk" />
				<Sdk Name="ktsu.Sdk.Tool" />
				<PropertyGroup>
					<TargetFramework>net10.0</TargetFramework>
				</PropertyGroup>
			</Project>
			""");

		Assert.IsFalse(_service.IsExecutableProject(projPath));
	}

	[TestMethod]
	public void IsExecutableProject_LibraryProject_ReturnsFalse()
	{
		string projPath = Path.Combine(_tempDir, "Lib.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		Assert.IsFalse(_service.IsExecutableProject(projPath));
	}

	[TestMethod]
	public void IsExecutableProject_FileNotFound_ReturnsFalse() =>
		Assert.IsFalse(_service.IsExecutableProject(Path.Combine(_tempDir, "nonexistent.csproj")));

	[TestMethod]
	public void IsExecutableProject_CaseInsensitive_ReturnsTrue()
	{
		string projPath = Path.Combine(_tempDir, "App.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><OutputType>exe</OutputType></PropertyGroup></Project>");

		Assert.IsTrue(_service.IsExecutableProject(projPath));
	}

	// IsTestProject

	[TestMethod]
	public void IsTestProject_EndingWithTest_ReturnsTrue()
	{
		string dir = Path.Combine(_tempDir, "MyProject.Test");
		Directory.CreateDirectory(dir);
		string projPath = Path.Combine(dir, "MyProject.Test.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		Assert.IsTrue(_service.IsTestProject(projPath));
	}

	[TestMethod]
	public void IsTestProject_EndingWithTests_ReturnsTrue()
	{
		string dir = Path.Combine(_tempDir, "MyProject.Tests");
		Directory.CreateDirectory(dir);
		string projPath = Path.Combine(dir, "MyProject.Tests.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		Assert.IsTrue(_service.IsTestProject(projPath));
	}

	[TestMethod]
	public void IsTestProject_TestSdk_ReturnsTrue()
	{
		string dir = Path.Combine(_tempDir, "MyProj");
		Directory.CreateDirectory(dir);
		string projPath = Path.Combine(dir, "MyProj.csproj");
		File.WriteAllText(projPath, "<Project Sdk=\"Microsoft.NET.Sdk.Test\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		Assert.IsTrue(_service.IsTestProject(projPath));
	}

	[TestMethod]
	public void IsTestProject_SdkTestElementForm_ReturnsTrue()
	{
		// A file name/directory that does not itself look like a test project (so the name-pattern
		// checks can't short-circuit), using the standard multi-<Sdk Name> element form.
		string dir = Path.Combine(_tempDir, "MyProj");
		Directory.CreateDirectory(dir);
		string projPath = Path.Combine(dir, "MyProj.csproj");
		File.WriteAllText(projPath, """
			<Project>
				<Sdk Name="Microsoft.NET.Sdk" />
				<Sdk Name="ktsu.Sdk" />
				<Sdk Name="ktsu.Sdk.Test" />
				<PropertyGroup>
					<TargetFramework>net10.0</TargetFramework>
				</PropertyGroup>
			</Project>
			""");

		Assert.IsTrue(_service.IsTestProject(projPath));
	}

	[TestMethod]
	public void IsTestProject_IsTestProjectElement_ReturnsTrue()
	{
		string dir = Path.Combine(_tempDir, "MyProj");
		Directory.CreateDirectory(dir);
		string projPath = Path.Combine(dir, "MyProj.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><IsTestProject>true</IsTestProject></PropertyGroup></Project>");

		Assert.IsTrue(_service.IsTestProject(projPath));
	}

	[TestMethod]
	[DataRow("<Project Sdk=\"MSTest.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>")]
	[DataRow("<Project Sdk=\"MSTest.Sdk/4.5.2\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>")]
	[DataRow("<Project><Sdk Name=\"MSTest.Sdk\" /><Sdk Name=\"ktsu.Sdk\" /><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>")]
	[DataRow("<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"17.14.1\" /></ItemGroup></Project>")]
	[DataRow("<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><PackageReference Version=\"17.14.1\" Include=\"Microsoft.NET.Test.Sdk\" /></ItemGroup></Project>")]
	public void IsTestProject_TestSdkWithoutTestName_ReturnsTrue(string projectContent)
	{
		// Foo.Specs matches none of the name patterns, so only the content can identify it.
		string dir = Path.Combine(_tempDir, "Foo.Specs");
		Directory.CreateDirectory(dir);
		string projPath = Path.Combine(dir, "Foo.Specs.csproj");
		File.WriteAllText(projPath, projectContent);

		Assert.IsTrue(_service.IsTestProject(projPath));
	}

	[TestMethod]
	[DataRow("<Project Sdk=\"MSTest.Sdk.Extras\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>")]
	[DataRow("<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><PackageReference Include=\"Microsoft.NET.Test.Sdk.Extras\" Version=\"1.0.0\" /></ItemGroup></Project>")]
	public void IsTestProject_SimilarlyNamedReferences_ReturnFalse(string projectContent)
	{
		string dir = Path.Combine(_tempDir, "MyLib");
		Directory.CreateDirectory(dir);
		string projPath = Path.Combine(dir, "MyLib.csproj");
		File.WriteAllText(projPath, projectContent);

		Assert.IsFalse(_service.IsTestProject(projPath));
	}

	[TestMethod]
	public void IsTestProject_RegularProject_ReturnsFalse()
	{
		string dir = Path.Combine(_tempDir, "MyLib");
		Directory.CreateDirectory(dir);
		string projPath = Path.Combine(dir, "MyLib.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		Assert.IsFalse(_service.IsTestProject(projPath));
	}

	[TestMethod]
	public void IsTestProject_FileNotFound_ReturnsFalse() =>
		Assert.IsFalse(_service.IsTestProject(Path.Combine(_tempDir, "nonexistent.csproj")));

	// IsExecutableProject - iOS

	[TestMethod]
	public void IsExecutableProject_SdkIos_ReturnsTrue()
	{
		string projPath = Path.Combine(_tempDir, "App.csproj");
		File.WriteAllText(projPath, "<Project Sdk=\"ktsu.Sdk.Ios/1.0.0\"><PropertyGroup><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");

		Assert.IsTrue(_service.IsExecutableProject(projPath));
	}

	[TestMethod]
	public void IsExecutableProject_SdkIosElementForm_ReturnsTrue()
	{
		// The standard ktsu.dev shape, per CLAUDE.md: ktsu.Sdk.iOS is layered via multiple
		// <Sdk Name="..." /> elements, with no literal <OutputType> written into the project.
		string projPath = Path.Combine(_tempDir, "App.csproj");
		File.WriteAllText(projPath, """
			<Project>
				<Sdk Name="Microsoft.NET.Sdk" />
				<Sdk Name="ktsu.Sdk" />
				<Sdk Name="ktsu.Sdk.iOS" />
				<PropertyGroup>
					<TargetFramework>net10.0-ios</TargetFramework>
				</PropertyGroup>
			</Project>
			""");

		Assert.IsTrue(_service.IsExecutableProject(projPath));
	}

	[TestMethod]
	public void IsExecutableProject_IosHeadWithOutputTypeExe_ReturnsTrue()
	{
		string projPath = Path.Combine(_tempDir, "App.iOS.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");

		Assert.IsTrue(_service.IsExecutableProject(projPath));
	}

	// ClassifyTargetFrameworks

	[TestMethod]
	public void ClassifyTargetFrameworks_Neutral_ReturnsNeutral() =>
		Assert.AreEqual(ProjectPlatform.Neutral, DotNetService.ClassifyTargetFrameworks(["net10.0"]));

	[TestMethod]
	public void ClassifyTargetFrameworks_NetStandard_ReturnsNeutral() =>
		Assert.AreEqual(ProjectPlatform.Neutral, DotNetService.ClassifyTargetFrameworks(["netstandard2.0"]));

	[TestMethod]
	public void ClassifyTargetFrameworks_IosOnly_ReturnsIos() =>
		Assert.AreEqual(ProjectPlatform.Ios, DotNetService.ClassifyTargetFrameworks(["net10.0-ios"]));

	[TestMethod]
	public void ClassifyTargetFrameworks_IosWithVersion_ReturnsIos() =>
		Assert.AreEqual(ProjectPlatform.Ios, DotNetService.ClassifyTargetFrameworks(["net10.0-ios17.0"]));

	[TestMethod]
	public void ClassifyTargetFrameworks_WindowsOnly_ReturnsWindows() =>
		Assert.AreEqual(ProjectPlatform.Windows, DotNetService.ClassifyTargetFrameworks(["net10.0-windows10.0.19041.0"]));

	[TestMethod]
	public void ClassifyTargetFrameworks_NeutralAndIos_ReturnsNeutral() =>
		Assert.AreEqual(ProjectPlatform.Neutral, DotNetService.ClassifyTargetFrameworks(["net10.0", "net10.0-ios"]));

	[TestMethod]
	public void ClassifyTargetFrameworks_IosAndWindows_ReturnsNeutral() =>
		Assert.AreEqual(ProjectPlatform.Neutral, DotNetService.ClassifyTargetFrameworks(["net10.0-ios", "net10.0-windows10.0.19041.0"]));

	[TestMethod]
	public void ClassifyTargetFrameworks_Empty_ReturnsNeutral() =>
		Assert.AreEqual(ProjectPlatform.Neutral, DotNetService.ClassifyTargetFrameworks([]));

	[TestMethod]
	public void ClassifyTargetFrameworks_PropertyTokenAndIos_ReturnsIos() =>
		Assert.AreEqual(ProjectPlatform.Ios, DotNetService.ClassifyTargetFrameworks(["$(TargetFrameworks)", "net10.0-ios"]));

	// GetProjectPlatform

	[TestMethod]
	public void GetProjectPlatform_NeutralProject_ReturnsNeutral()
	{
		string projPath = Path.Combine(_tempDir, "Lib.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		Assert.AreEqual(ProjectPlatform.Neutral, _service.GetProjectPlatform(projPath));
	}

	[TestMethod]
	public void GetProjectPlatform_IosProject_ReturnsIos()
	{
		string projPath = Path.Combine(_tempDir, "App.iOS.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");

		Assert.AreEqual(ProjectPlatform.Ios, _service.GetProjectPlatform(projPath));
	}

	[TestMethod]
	public void GetProjectPlatform_WindowsProject_ReturnsWindows()
	{
		string projPath = Path.Combine(_tempDir, "App.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><TargetFramework>net10.0-windows10.0.19041.0</TargetFramework></PropertyGroup></Project>");

		Assert.AreEqual(ProjectPlatform.Windows, _service.GetProjectPlatform(projPath));
	}

	[TestMethod]
	public void GetProjectPlatform_MultiTargetWithNeutral_ReturnsNeutral()
	{
		string projPath = Path.Combine(_tempDir, "Lib.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><TargetFrameworks>net10.0;net10.0-ios</TargetFrameworks></PropertyGroup></Project>");

		Assert.AreEqual(ProjectPlatform.Neutral, _service.GetProjectPlatform(projPath));
	}

	private const string IosSdkElementHead =
		"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <Sdk Name=\"ktsu.Sdk\" />\n  <Sdk Name=\"ktsu.Sdk.iOS\" />\n</Project>";

	private const string IosSdkAttributeHead = "<Project Sdk=\"ktsu.Sdk.iOS/2.31.4\">\n</Project>";

	[TestMethod]
	public void GetProjectPlatform_IosSdkElementWithoutTargetFramework_ReturnsIos()
	{
		string projPath = Path.Combine(_tempDir, "Demo.iOS.csproj");
		File.WriteAllText(projPath, IosSdkElementHead);

		Assert.AreEqual(ProjectPlatform.Ios, _service.GetProjectPlatform(projPath));
	}

	[TestMethod]
	public void GetProjectPlatform_IosSdkAttributeWithoutTargetFramework_ReturnsIos()
	{
		string projPath = Path.Combine(_tempDir, "Demo.iOS.csproj");
		File.WriteAllText(projPath, IosSdkAttributeHead);

		Assert.AreEqual(ProjectPlatform.Ios, _service.GetProjectPlatform(projPath));
	}

	[TestMethod]
	public void GetProjectPlatform_PropertyTokenAndIosTargetFramework_ReturnsIos()
	{
		string projPath = Path.Combine(_tempDir, "App.iOS.csproj");
		File.WriteAllText(projPath, "<Project><PropertyGroup><TargetFrameworks>$(TargetFrameworks);net10.0-ios</TargetFrameworks></PropertyGroup></Project>");

		Assert.AreEqual(ProjectPlatform.Ios, _service.GetProjectPlatform(projPath));
	}

	[TestMethod]
	public void GetProjectPlatform_IosSdkWithNeutralTargetFramework_ReturnsNeutral()
	{
		string projPath = Path.Combine(_tempDir, "Shared.csproj");
		File.WriteAllText(projPath, "<Project Sdk=\"ktsu.Sdk.iOS/2.31.4\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		Assert.AreEqual(ProjectPlatform.Neutral, _service.GetProjectPlatform(projPath));
	}

	[TestMethod]
	public void GetProjectPlatform_NoTargetFrameworkWithoutIosSdk_ReturnsNeutral()
	{
		string projPath = Path.Combine(_tempDir, "Tool.csproj");
		File.WriteAllText(projPath, "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <Sdk Name=\"ktsu.Sdk.ConsoleApp\" />\n</Project>");

		Assert.AreEqual(ProjectPlatform.Neutral, _service.GetProjectPlatform(projPath));
	}

	[TestMethod]
	public void GetProjectPlatform_FileNotFound_ReturnsNeutral() =>
		Assert.AreEqual(ProjectPlatform.Neutral, _service.GetProjectPlatform(Path.Combine(_tempDir, "nonexistent.csproj")));

	// CanPlatformBuildOnHost

	[TestMethod]
	public void CanPlatformBuildOnHost_Neutral_AlwaysTrue()
	{
		Assert.IsTrue(DotNetService.CanPlatformBuildOnHost(ProjectPlatform.Neutral, hostIsWindows: true, hostIsMacOs: false));
		Assert.IsTrue(DotNetService.CanPlatformBuildOnHost(ProjectPlatform.Neutral, hostIsWindows: false, hostIsMacOs: true));
		Assert.IsTrue(DotNetService.CanPlatformBuildOnHost(ProjectPlatform.Neutral, hostIsWindows: false, hostIsMacOs: false));
	}

	[TestMethod]
	public void CanPlatformBuildOnHost_Windows_OnlyOnWindows()
	{
		Assert.IsTrue(DotNetService.CanPlatformBuildOnHost(ProjectPlatform.Windows, hostIsWindows: true, hostIsMacOs: false));
		Assert.IsFalse(DotNetService.CanPlatformBuildOnHost(ProjectPlatform.Windows, hostIsWindows: false, hostIsMacOs: true));
		Assert.IsFalse(DotNetService.CanPlatformBuildOnHost(ProjectPlatform.Windows, hostIsWindows: false, hostIsMacOs: false));
	}

	[TestMethod]
	public void CanPlatformBuildOnHost_Ios_OnlyOnMacOs()
	{
		Assert.IsTrue(DotNetService.CanPlatformBuildOnHost(ProjectPlatform.Ios, hostIsWindows: false, hostIsMacOs: true));
		Assert.IsFalse(DotNetService.CanPlatformBuildOnHost(ProjectPlatform.Ios, hostIsWindows: true, hostIsMacOs: false));
		Assert.IsFalse(DotNetService.CanPlatformBuildOnHost(ProjectPlatform.Ios, hostIsWindows: false, hostIsMacOs: false));
	}

	// GetBuildableProjects

	[TestMethod]
	public void GetBuildableProjects_AlwaysIncludesNeutralProjects()
	{
		string libDir = Path.Combine(_tempDir, "MyLib");
		Directory.CreateDirectory(libDir);
		File.WriteAllText(Path.Combine(libDir, "MyLib.csproj"),
			"<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		IReadOnlyList<string> buildable = _service.GetBuildableProjects(_tempDir);

		Assert.AreEqual(1, buildable.Count);
		Assert.IsTrue(buildable[0].EndsWith("MyLib.csproj", StringComparison.Ordinal));
	}

	[TestMethod]
	public void GetBuildableProjects_IosProjectIncludedOnlyOnMacOs()
	{
		string iosDir = Path.Combine(_tempDir, "MyApp.iOS");
		Directory.CreateDirectory(iosDir);
		string iosProj = Path.Combine(iosDir, "MyApp.iOS.csproj");
		File.WriteAllText(iosProj,
			"<Project><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");

		IReadOnlyList<string> buildable = _service.GetBuildableProjects(_tempDir);

		bool expected = RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
		Assert.AreEqual(expected, buildable.Any(p => p.EndsWith("MyApp.iOS.csproj", StringComparison.Ordinal)));
	}

	[TestMethod]
	public void GetBuildableProjects_IsSubsetOfAllProjects()
	{
		string libDir = Path.Combine(_tempDir, "MyLib");
		Directory.CreateDirectory(libDir);
		File.WriteAllText(Path.Combine(libDir, "MyLib.csproj"),
			"<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		string iosDir = Path.Combine(_tempDir, "MyApp.iOS");
		Directory.CreateDirectory(iosDir);
		File.WriteAllText(Path.Combine(iosDir, "MyApp.iOS.csproj"),
			"<Project><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");

		IReadOnlyList<string> all = _service.GetProjectFiles(_tempDir);
		IReadOnlyList<string> buildable = _service.GetBuildableProjects(_tempDir);

		Assert.IsTrue(buildable.Count <= all.Count);
		Assert.IsTrue(buildable.All(all.Contains));
	}

	// GetTestProjects

	[TestMethod]
	public void GetTestProjects_ReturnsProjectsMatchingOnName()
	{
		string dir = Path.Combine(_tempDir, "Foo.Tests");
		Directory.CreateDirectory(dir);
		File.WriteAllText(Path.Combine(dir, "Foo.Tests.csproj"), "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		IReadOnlyList<TestProjectInfo> result = _service.GetTestProjects(_tempDir);

		Assert.AreEqual(1, result.Count);
		Assert.AreEqual(ProjectPlatform.Neutral, result[0].Platform);
	}

	[TestMethod]
	public void GetTestProjects_ReturnsProjectsMatchingOnContentOnly()
	{
		// The name ends in neither .Test nor .Tests. ImGuiApp's five *.UITests projects are exactly
		// this shape, and a name-based filter silently drops every test they contain.
		string dir = Path.Combine(_tempDir, "Demo.UITests");
		Directory.CreateDirectory(dir);
		File.WriteAllText(Path.Combine(dir, "Demo.UITests.csproj"), "<Project><PropertyGroup><IsTestProject>true</IsTestProject><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		IReadOnlyList<TestProjectInfo> result = _service.GetTestProjects(_tempDir);

		Assert.AreEqual(1, result.Count);
		StringAssert.Contains(result[0].Project, "Demo.UITests");
	}

	[TestMethod]
	public void GetTestProjects_ExcludesNonTestProjects()
	{
		string dir = Path.Combine(_tempDir, "Library");
		Directory.CreateDirectory(dir);
		File.WriteAllText(Path.Combine(dir, "Library.csproj"), "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		IReadOnlyList<TestProjectInfo> result = _service.GetTestProjects(_tempDir);

		Assert.AreEqual(0, result.Count);
	}

	[TestMethod]
	public void GetTestProjects_ReportsPlatformTiedProjectsRegardlessOfHost()
	{
		// Deliberately not host-filtered: the caller builds a matrix covering hosts it is not
		// running on. Both a Windows-tied and an iOS-tied project are asserted, because either one
		// alone stops discriminating on the host that can build it. On Windows the iOS project is
		// the one GetBuildableProjects would drop, on macOS the Windows project is, and on Linux
		// both are, so a regression to host filtering fails this test everywhere.
		string winDir = Path.Combine(_tempDir, "Win.Tests");
		Directory.CreateDirectory(winDir);
		File.WriteAllText(Path.Combine(winDir, "Win.Tests.csproj"), "<Project><PropertyGroup><TargetFramework>net10.0-windows</TargetFramework></PropertyGroup></Project>");

		string iosDir = Path.Combine(_tempDir, "Ios.Tests");
		Directory.CreateDirectory(iosDir);
		File.WriteAllText(Path.Combine(iosDir, "Ios.Tests.csproj"), "<Project><PropertyGroup><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");

		IReadOnlyList<TestProjectInfo> result = _service.GetTestProjects(_tempDir);

		Assert.AreEqual(2, result.Count);
		Assert.AreEqual(1, result.Count(p => p.Platform == ProjectPlatform.Windows));
		Assert.AreEqual(1, result.Count(p => p.Platform == ProjectPlatform.Ios));
	}

	[TestMethod]
	public void GetTestProjects_ReturnsEmptyWhenThereAreNone()
	{
		IReadOnlyList<TestProjectInfo> result = _service.GetTestProjects(_tempDir);

		Assert.AreEqual(0, result.Count);
	}

	// BuildIosAsync

	[TestMethod]
	public async Task BuildIosAsync_Success_BuildsForRuntime()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.BuildIosAsync(_tempDir, "App.iOS.csproj", "ios-arm64").ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("build") && a.Contains("App.iOS.csproj") && a.Contains("-p:RuntimeIdentifier=ios-arm64")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task BuildIosAsync_MultiTargetedHead_PinsTheIosFramework()
	{
		await File.WriteAllTextAsync(Path.Combine(_tempDir, "App.csproj"),
			"<Project><PropertyGroup><OutputType>Exe</OutputType><TargetFrameworks>net10.0;net10.0-ios</TargetFrameworks></PropertyGroup></Project>", TestContext.CancellationToken).ConfigureAwait(false);
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		// Relative to the workspace, as the build service passes heads that came from an explicit --project.
		await _service.BuildIosAsync(_tempDir, "App.csproj", "ios-arm64").ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains(" -f net10.0-ios ")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task BuildIosAsync_SdkProvidedFramework_PassesNoFrameworkFlag()
	{
		await File.WriteAllTextAsync(Path.Combine(_tempDir, "Demo.iOS.csproj"), IosSdkElementHead, TestContext.CancellationToken).ConfigureAwait(false);
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.BuildIosAsync(_tempDir, "Demo.iOS.csproj", "ios-arm64").ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => !a.Contains(" -f ")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task BuildIosAsync_Unsigned_DisablesCodeSigning()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.BuildIosAsync(_tempDir, "App.iOS.csproj", "iossimulator-arm64").ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("-p:EnableCodeSigning=false") && a.Contains("-p:CodesignKey=") && a.Contains("-p:CodesignProvision=")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task BuildIosAsync_Unsigned_LeavesIpaOff()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.BuildIosAsync(_tempDir, "App.iOS.csproj", "ios-arm64").ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("-p:BuildIpa=false")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task BuildIosAsync_CodeSigning_OmitsSigningDisableProps()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.BuildIosAsync(_tempDir, "App.iOS.csproj", "ios-arm64", codeSigning: true).ConfigureAwait(false);

		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => !a.Contains("-p:EnableCodeSigning=false")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task BuildIosAsync_DoesNotPassNoRestore()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(0);

		await _service.BuildIosAsync(_tempDir, "App.iOS.csproj", "ios-arm64").ConfigureAwait(false);

		// The iOS head must restore its own project graph; a solution-wide restore
		// would drag in Windows-only heads on a macOS host.
		await _processRunner.Received(1).RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => !a.Contains("--no-restore")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task BuildIosAsync_Failure_ThrowsInvalidOperationException()
	{
		_processRunner.RunWithCallbackAsync("dotnet", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(1);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.BuildIosAsync(_tempDir, "App.iOS.csproj", "ios-arm64")).ConfigureAwait(false);
	}

	// GetIosHeads

	[TestMethod]
	public void GetIosHeads_FindsIosExecutableHead()
	{
		string headDir = Path.Combine(_tempDir, "MyApp.iOS");
		Directory.CreateDirectory(headDir);
		File.WriteAllText(Path.Combine(headDir, "MyApp.iOS.csproj"),
			"<Project><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");

		IReadOnlyList<string> heads = _service.GetIosHeads(_tempDir);

		Assert.AreEqual(1, heads.Count);
		Assert.IsTrue(heads[0].EndsWith("MyApp.iOS.csproj", StringComparison.Ordinal));
	}

	[TestMethod]
	[DataRow("MyApp.Demo")]
	[DataRow("MyApp.Sample")]
	public void GetIosHeads_FindsHeadNamedLikeASupportingProject(string name)
	{
		// #216: the iOS path keys on TFM and OutputType, never on the Demo/Sample names that
		// SupportingProjects and ProjectDetector.IsTestOrDemoProject filter out. A repository
		// whose only iOS head is a demo would otherwise build and package nothing, and exit green.
		string headDir = Path.Combine(_tempDir, name);
		Directory.CreateDirectory(headDir);
		string projPath = Path.Combine(headDir, $"{name}.csproj");
		File.WriteAllText(projPath,
			"<Project><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");

		IReadOnlyList<string> heads = _service.GetIosHeads(_tempDir);

		Assert.AreEqual(1, heads.Count, name);
		Assert.IsTrue(heads[0].EndsWith($"{name}.csproj", StringComparison.Ordinal), heads[0]);
		Assert.AreEqual(ProjectPlatform.Ios, _service.GetProjectPlatform(projPath), name);
	}

	[TestMethod]
	[DataRow(IosSdkElementHead)]
	[DataRow(IosSdkAttributeHead)]
	public void GetIosHeads_FindsHeadWhoseTargetFrameworkComesFromTheSdk(string projectContent)
	{
		string headDir = Path.Combine(_tempDir, "Demo.iOS");
		Directory.CreateDirectory(headDir);
		File.WriteAllText(Path.Combine(headDir, "Demo.iOS.csproj"), projectContent);

		IReadOnlyList<string> heads = _service.GetIosHeads(_tempDir);

		Assert.AreEqual(1, heads.Count);
		Assert.IsTrue(heads[0].EndsWith("Demo.iOS.csproj", StringComparison.Ordinal));
	}

	[TestMethod]
	public void GetIosHeads_FindsMultiTargetedHeadAndLeavesItNeutralForHostGating()
	{
		string headDir = Path.Combine(_tempDir, "MyApp");
		Directory.CreateDirectory(headDir);
		string projPath = Path.Combine(headDir, "MyApp.csproj");
		File.WriteAllText(projPath,
			"<Project><PropertyGroup><OutputType>Exe</OutputType><TargetFrameworks>net10.0;net10.0-ios</TargetFrameworks></PropertyGroup></Project>");

		IReadOnlyList<string> heads = _service.GetIosHeads(_tempDir);

		Assert.AreEqual(1, heads.Count);
		Assert.IsTrue(heads[0].EndsWith("MyApp.csproj", StringComparison.Ordinal));

		// Host gating is unchanged: the desktop target still builds on any host.
		Assert.AreEqual(ProjectPlatform.Neutral, _service.GetProjectPlatform(projPath));
	}

	[TestMethod]
	public void GetIosHeads_ExcludesMultiTargetedLibrary()
	{
		string libDir = Path.Combine(_tempDir, "MyLib");
		Directory.CreateDirectory(libDir);
		File.WriteAllText(Path.Combine(libDir, "MyLib.csproj"),
			"<Project><PropertyGroup><TargetFrameworks>net10.0;net10.0-ios</TargetFrameworks></PropertyGroup></Project>");

		Assert.AreEqual(0, _service.GetIosHeads(_tempDir).Count);
	}

	[TestMethod]
	public void GetIosHeads_IgnoresPropertyTokenThatMentionsIos()
	{
		string appDir = Path.Combine(_tempDir, "MyApp.CLI");
		Directory.CreateDirectory(appDir);
		File.WriteAllText(Path.Combine(appDir, "MyApp.CLI.csproj"),
			"<Project><PropertyGroup><OutputType>Exe</OutputType><TargetFrameworks>net10.0;$(Tfm-ios)</TargetFrameworks></PropertyGroup></Project>");

		Assert.AreEqual(0, _service.GetIosHeads(_tempDir).Count);
	}

	[TestMethod]
	public void GetIosHeads_ExcludesIosLibrary()
	{
		string libDir = Path.Combine(_tempDir, "MyApp.Ble.Apple");
		Directory.CreateDirectory(libDir);
		File.WriteAllText(Path.Combine(libDir, "MyApp.Ble.Apple.csproj"),
			"<Project><PropertyGroup><TargetFramework>net10.0-ios</TargetFramework></PropertyGroup></Project>");

		IReadOnlyList<string> heads = _service.GetIosHeads(_tempDir);

		Assert.AreEqual(0, heads.Count);
	}

	[TestMethod]
	public void GetIosHeads_ExcludesNeutralExecutable()
	{
		string appDir = Path.Combine(_tempDir, "MyApp.CLI");
		Directory.CreateDirectory(appDir);
		File.WriteAllText(Path.Combine(appDir, "MyApp.CLI.csproj"),
			"<Project><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");

		IReadOnlyList<string> heads = _service.GetIosHeads(_tempDir);

		Assert.AreEqual(0, heads.Count);
	}

	// FindAppBundles

	[TestMethod]
	public void FindAppBundles_NonexistentRoot_ReturnsEmpty() =>
		Assert.AreEqual(0, DotNetService.FindAppBundles(Path.Combine(_tempDir, "nope")).Count);

	[TestMethod]
	public void FindAppBundles_FindsAllAppBundles()
	{
		string deviceApp = Path.Combine(_tempDir, "bin", "Release", "net10.0-ios", "ios-arm64", "MyApp.app");
		string simApp = Path.Combine(_tempDir, "bin", "Release", "net10.0-ios", "iossimulator-arm64", "MyApp.app");
		Directory.CreateDirectory(deviceApp);
		Directory.CreateDirectory(simApp);

		IReadOnlyList<string> bundles = DotNetService.FindAppBundles(Path.Combine(_tempDir, "bin", "Release"));

		Assert.AreEqual(2, bundles.Count);
	}

	[TestMethod]
	public void FindAppBundles_RidSegment_FiltersToDevice()
	{
		string deviceApp = Path.Combine(_tempDir, "bin", "Release", "net10.0-ios", "ios-arm64", "MyApp.app");
		string simApp = Path.Combine(_tempDir, "bin", "Release", "net10.0-ios", "iossimulator-arm64", "MyApp.app");
		Directory.CreateDirectory(deviceApp);
		Directory.CreateDirectory(simApp);

		IReadOnlyList<string> bundles = DotNetService.FindAppBundles(Path.Combine(_tempDir, "bin", "Release"), "ios-arm64");

		Assert.AreEqual(1, bundles.Count);
		Assert.IsTrue(bundles[0].Contains("ios-arm64", StringComparison.Ordinal));
	}

	// GetEmbeddedNativeFrameworks

	[TestMethod]
	public void GetEmbeddedNativeFrameworks_NoFrameworksDir_ReturnsEmpty()
	{
		string bundle = Path.Combine(_tempDir, "MyApp.app");
		Directory.CreateDirectory(bundle);

		Assert.AreEqual(0, DotNetService.GetEmbeddedNativeFrameworks(bundle).Count);
	}

	[TestMethod]
	public void GetEmbeddedNativeFrameworks_ListsTopLevelEntries()
	{
		string frameworks = Path.Combine(_tempDir, "MyApp.app", "Frameworks");
		Directory.CreateDirectory(Path.Combine(frameworks, "libSkiaSharp.framework"));
		File.WriteAllText(Path.Combine(frameworks, "libHarfBuzzSharp.dylib"), "native");

		IReadOnlyList<string> frameworkNames = DotNetService.GetEmbeddedNativeFrameworks(Path.Combine(_tempDir, "MyApp.app"));

		Assert.AreEqual(2, frameworkNames.Count);
		Assert.IsTrue(frameworkNames.Contains("libSkiaSharp.framework"));
		Assert.IsTrue(frameworkNames.Contains("libHarfBuzzSharp.dylib"));
	}

	// BundleContainsNativeLibrary

	[TestMethod]
	public void BundleContainsNativeLibrary_FindsNestedFrameworkBinary()
	{
		string frameworkDir = Path.Combine(_tempDir, "MyApp.app", "Frameworks", "libSkiaSharp.framework");
		Directory.CreateDirectory(frameworkDir);
		File.WriteAllText(Path.Combine(frameworkDir, "libSkiaSharp"), "native");

		Assert.IsTrue(DotNetService.BundleContainsNativeLibrary(Path.Combine(_tempDir, "MyApp.app"), "libSkiaSharp"));
	}

	[TestMethod]
	public void BundleContainsNativeLibrary_MissingLibrary_ReturnsFalse()
	{
		string bundle = Path.Combine(_tempDir, "MyApp.app");
		Directory.CreateDirectory(Path.Combine(bundle, "Frameworks"));

		Assert.IsFalse(DotNetService.BundleContainsNativeLibrary(bundle, "libSkiaSharp"));
	}

	[TestMethod]
	public void BundleContainsNativeLibrary_NonexistentBundle_ReturnsFalse() =>
		Assert.IsFalse(DotNetService.BundleContainsNativeLibrary(Path.Combine(_tempDir, "nope.app"), "libSkiaSharp"));

	// Coverage collection
	//
	// One `dotnet test` invocation runs every test project and hands each the same arguments. A
	// fixed --coverage-output or --report-trx-filename therefore had every project overwrite the
	// project before it, leaving one project's coverage and one project's test results standing in
	// for the whole repository. What the scanner reported then depended on which project finished
	// last, and moved between runs of the same commit.

	[TestMethod]
	public async Task TestProjectAsync_DoesNotName_TheCoverageFile()
	{
		string captured = await CaptureTestProjectArgsAsync().ConfigureAwait(false);

		// --coverage-output-format shares this prefix and is still wanted, so the quote is what
		// separates the format option from the filename option.
		Assert.IsFalse(captured.Contains("--coverage-output \"", StringComparison.Ordinal), captured);
	}

	[TestMethod]
	public async Task TestProjectAsync_DoesNotName_TheTrxFile()
	{
		string captured = await CaptureTestProjectArgsAsync().ConfigureAwait(false);

		StringAssert.Contains(captured, "--report-trx");
		Assert.IsFalse(captured.Contains("--report-trx-filename", StringComparison.Ordinal), captured);
	}

	[TestMethod]
	public async Task TestAsync_OneReport_CopiesItAndInstallsNothing()
	{
		ArrangeWorkspaceWithTestProject();
		StubTestRunProducing("a1b2.xml");

		await _service.TestAsync(_tempDir, "Release", "coverage").ConfigureAwait(false);

		Assert.IsTrue(File.Exists(Path.Combine(_tempDir, "coverage", "coverage.xml")));
		await _processRunner.DidNotReceive().RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("tool install")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestAsync_SeveralReports_MergesEveryOneOfThem()
	{
		ArrangeWorkspaceWithTestProject();
		StubTestRunProducing("a1b2.xml", "c3d4.xml", "e5f6.xml");
		StubCoverageMergeTool(exitCode: 0);

		await _service.TestAsync(_tempDir, "Release", "coverage").ConfigureAwait(false);

		Assert.IsNotNull(_mergeArguments, "The merge tool was never invoked.");
		StringAssert.Contains(_mergeArguments, "a1b2.xml");
		StringAssert.Contains(_mergeArguments, "c3d4.xml");
		StringAssert.Contains(_mergeArguments, "e5f6.xml");
		StringAssert.Contains(_mergeArguments, Path.Combine(_tempDir, "coverage", "coverage.xml"));
	}

	// Falling back to one project's report is exactly the defect this replaced: it reported a
	// plausible-looking number that was wrong, and gated releases on it.
	[TestMethod]
	public async Task TestAsync_MergeFails_ThrowsRatherThanReportingOneProject()
	{
		ArrangeWorkspaceWithTestProject();
		StubTestRunProducing("a1b2.xml", "c3d4.xml");
		StubCoverageMergeTool(exitCode: 1);

		await Assert.ThrowsExactlyAsync<InvalidOperationException>(
			() => _service.TestAsync(_tempDir, "Release", "coverage")).ConfigureAwait(false);
	}

	[TestMethod]
	public async Task TestAsync_IgnoresXmlThatIsNotACoverageReport()
	{
		ArrangeWorkspaceWithTestProject();
		StubTestRunProducing("a1b2.xml");
		WriteResultsFile("notes.xml", "<?xml version=\"1.0\"?><scratch />");

		await _service.TestAsync(_tempDir, "Release", "coverage").ConfigureAwait(false);

		// One report left after the filter, so the merge tool is never needed.
		await _processRunner.DidNotReceive().RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("tool install")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	// A report an earlier run left behind describes code this run did not execute, and merging it in
	// would credit coverage to tests that never ran.
	[TestMethod]
	public async Task TestAsync_DiscardsReportsFromAnEarlierRun()
	{
		ArrangeWorkspaceWithTestProject();
		WriteResultsFile("stale.xml", "<?xml version=\"1.0\"?><results><modules /></results>");
		StubTestRunProducing("a1b2.xml");

		await _service.TestAsync(_tempDir, "Release", "coverage").ConfigureAwait(false);

		Assert.IsFalse(File.Exists(Path.Combine(_tempDir, "coverage", "TestResults", "stale.xml")));
		await _processRunner.DidNotReceive().RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("tool install")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
	}

	private void ArrangeWorkspaceWithTestProject()
	{
		Directory.CreateDirectory(Path.Combine(_tempDir, "Foo.Tests"));
		File.WriteAllText(
			Path.Combine(_tempDir, "Foo.Tests", "Foo.Tests.csproj"),
			"<Project><PropertyGroup><IsTestProject>true</IsTestProject><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
	}

	private void WriteResultsFile(string name, string content)
	{
		string dir = Path.Combine(_tempDir, "coverage", "TestResults");
		Directory.CreateDirectory(dir);
		File.WriteAllText(Path.Combine(dir, name), content);
	}

	/// <summary>
	/// Makes the stubbed test run write the reports the real test platform would have written.
	/// </summary>
	/// <param name="reportNames">The report file names to produce, one per test project.</param>
	private void StubTestRunProducing(params string[] reportNames)
	{
		_processRunner.RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.StartsWith("test", StringComparison.Ordinal)),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(_ =>
			{
				foreach (string name in reportNames)
				{
					WriteResultsFile(name, "<?xml version=\"1.0\"?><results><modules /></results>");
				}

				return 0;
			});
	}

	/// <summary>
	/// Stands in for installing and running the merge tool, and records the arguments it was given.
	/// </summary>
	/// <param name="exitCode">The exit code the merge should report.</param>
	private void StubCoverageMergeTool(int exitCode)
	{
		string executable = Path.Combine(_toolsDir, OperatingSystem.IsWindows() ? "dotnet-coverage.exe" : "dotnet-coverage");

		_processRunner.RunWithCallbackAsync("dotnet",
			ArgMatch.NotNull<string>(a => a.Contains("tool install")),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(_ =>
			{
				Directory.CreateDirectory(_toolsDir);
				File.WriteAllText(executable, "stand-in for the installed tool");
				return 0;
			});

		_processRunner.RunWithCallbackAsync(executable, Arg.Do<string>(a => _mergeArguments = a),
			Arg.Any<string?>(), Arg.Any<Action<string>?>(), Arg.Any<Action<string>?>(), Arg.Any<CancellationToken>())
			.Returns(exitCode);
	}
}
