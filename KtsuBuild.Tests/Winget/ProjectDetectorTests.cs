// Copyright (c) 2023-2026 ktsu-dev contributors

namespace KtsuBuild.Tests.Winget;

using KtsuBuild.Winget;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class ProjectDetectorTests
{
	private string _tempDir = null!;

	[TestInitialize]
	public void Setup()
	{
		_tempDir = Path.Combine(Path.GetTempPath(), $"ProjDetect_{Guid.NewGuid():N}");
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
	public void Detect_CSharpProject_IdentifiesType()
	{
		// Arrange
		string csproj = @"<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <AssemblyName>MyApp</AssemblyName>
    <Description>A test application</Description>
  </PropertyGroup>
</Project>";
		File.WriteAllText(Path.Combine(_tempDir, "MyApp.csproj"), csproj);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("csharp", result.Type);
		Assert.AreEqual("MyApp", result.Name);
		Assert.AreEqual("MyApp.exe", result.ExecutableName);
		Assert.IsTrue(result.Tags.Contains("dotnet"));
		Assert.IsTrue(result.Tags.Contains("csharp"));
	}

	[TestMethod]
	public void Detect_MitLicense_IsMit()
	{
		File.WriteAllText(Path.Combine(_tempDir, "LICENSE.md"), "MIT License\n\nCopyright (c) ktsu-dev\n");

		Assert.AreEqual("MIT", ProjectDetector.Detect(_tempDir).License);
	}

	[TestMethod]
	public void Detect_CustomLicense_IsNamedByItsFirstHeading()
	{
		File.WriteAllText(Path.Combine(_tempDir, "LICENSE.md"), "\n# Freeware License\n\nAll rights reserved.\n");

		Assert.AreEqual("Freeware License", ProjectDetector.Detect(_tempDir).License);
	}

	[TestMethod]
	public void Detect_CustomLicense_PrefersADeclaredLicenseExpression()
	{
		File.WriteAllText(Path.Combine(_tempDir, "LICENSE.md"), "Apache License\nVersion 2.0\n");
		File.WriteAllText(Path.Combine(_tempDir, "MyApp.csproj"), @"<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <PackageLicenseExpression>Apache-2.0</PackageLicenseExpression>
  </PropertyGroup>
</Project>");

		Assert.AreEqual("Apache-2.0", ProjectDetector.Detect(_tempDir).License);
	}

	[TestMethod]
	public void Detect_Copyright_IsReadFromCopyrightFile()
	{
		File.WriteAllText(Path.Combine(_tempDir, "COPYRIGHT.md"), "Copyright (c) 2023-2026 ktsu-dev contributors\n");

		Assert.AreEqual("Copyright (c) 2023-2026 ktsu-dev contributors", ProjectDetector.Detect(_tempDir).Copyright);
	}

	[TestMethod]
	public void Detect_LibraryOnlyProject_DetectedCorrectly()
	{
		// Arrange
		string projectName = Path.GetFileName(_tempDir);
		string csproj = @$"<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <TargetFrameworks>net6.0;net7.0;net8.0</TargetFrameworks>
    <IsPackable>true</IsPackable>
    <GeneratePackageOnBuild>true</GeneratePackageOnBuild>
  </PropertyGroup>
</Project>";
		File.WriteAllText(Path.Combine(_tempDir, $"{projectName}.csproj"), csproj);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);
		bool isLibraryOnly = ProjectDetector.IsLibraryOnlyProject(_tempDir, result);

		// Assert
		Assert.IsTrue(isLibraryOnly, "Should detect as library-only project");
	}

	/// <summary>
	/// A repository holding its main app project plus an alphabetically earlier executable that isn't the main one, in
	/// a clone folder named <paramref name="folderName"/>.
	/// </summary>
	private string CreateAppRepository(string folderName)
	{
		string root = Path.Combine(_tempDir, folderName);
		Directory.CreateDirectory(root);
		File.WriteAllText(Path.Combine(root, "Aardvark.csproj"), """
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup>
					<OutputType>Exe</OutputType>
					<AssemblyName>Aardvark</AssemblyName>
				</PropertyGroup>
			</Project>
			""");
		File.WriteAllText(Path.Combine(root, "SomeApp.csproj"), """
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup>
					<OutputType>Exe</OutputType>
					<AssemblyName>SomeApp</AssemblyName>
				</PropertyGroup>
			</Project>
			""");
		return root;
	}

	/// <summary>
	/// A library repository whose only project is its main one, in a clone folder named <paramref name="folderName"/>.
	/// </summary>
	private string CreateLibraryRepository(string folderName)
	{
		string root = Path.Combine(_tempDir, folderName);
		Directory.CreateDirectory(root);
		File.WriteAllText(Path.Combine(root, "SomeLibrary.csproj"), """
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup>
					<OutputType>Library</OutputType>
				</PropertyGroup>
			</Project>
			""");
		return root;
	}

	/// <summary>
	/// A ktsu.Sdk library repository named Foo, plus one extra project written at <paramref name="relativePath"/>.
	/// </summary>
	private string CreateLibraryRepositoryWith(string relativePath, string projectContent)
	{
		string root = Path.Combine(_tempDir, "Foo");
		Directory.CreateDirectory(Path.Combine(root, "Foo"));
		File.WriteAllText(Path.Combine(root, "Foo", "Foo.csproj"), """
			<Project>
				<Sdk Name="Microsoft.NET.Sdk" />
				<Sdk Name="ktsu.Sdk" />
				<PropertyGroup>
					<TargetFramework>net10.0</TargetFramework>
				</PropertyGroup>
			</Project>
			""");
		string extra = Path.Combine(root, relativePath);
		Directory.CreateDirectory(Path.GetDirectoryName(extra)!);
		File.WriteAllText(extra, projectContent);
		return root;
	}

	[TestMethod]
	public void IsLibraryOnlyProject_LibraryWithBenchmarksConsoleApp_IsLibraryOnly()
	{
		// Release ships nothing for a *.Benchmarks project, so winget must not count it as an application (#300)
		string root = CreateLibraryRepositoryWith(Path.Combine("Foo.Benchmarks", "Foo.Benchmarks.csproj"), """
			<Project>
				<Sdk Name="Microsoft.NET.Sdk" />
				<Sdk Name="ktsu.Sdk" />
				<Sdk Name="ktsu.Sdk.ConsoleApp" />
			</Project>
			""");

		Assert.IsTrue(ProjectDetector.IsLibraryOnlyProject(root, ProjectDetector.Detect(root)));
	}

	[TestMethod]
	public void IsLibraryOnlyProject_LibraryWithAppUnderExamples_IsLibraryOnly()
	{
		// An app under examples/ is a supporting project whatever it is called (#300)
		string root = CreateLibraryRepositoryWith(Path.Combine("examples", "Viewer", "Viewer.csproj"), """
			<Project>
				<Sdk Name="Microsoft.NET.Sdk" />
				<Sdk Name="ktsu.Sdk" />
				<Sdk Name="ktsu.Sdk.App" />
			</Project>
			""");

		Assert.IsTrue(ProjectDetector.IsLibraryOnlyProject(root, ProjectDetector.Detect(root)));
	}

	[TestMethod]
	public void IsLibraryOnlyProject_LibraryWithMSTestSdkProjectNotNamedTest_IsLibraryOnly()
	{
		// A test project recognised only by its SDK, as release and pack recognise it (#300)
		string root = CreateLibraryRepositoryWith(Path.Combine("Foo.Checks", "Foo.Checks.csproj"), """
			<Project Sdk="MSTest.Sdk">
				<PropertyGroup>
					<OutputType>Exe</OutputType>
				</PropertyGroup>
			</Project>
			""");

		Assert.IsTrue(ProjectDetector.IsLibraryOnlyProject(root, ProjectDetector.Detect(root)));
	}

	[TestMethod]
	public void Detect_AppBesideItsBenchmarks_DescribesTheAppNotTheBenchmark()
	{
		// With no project named for the clone folder, the benchmark sorts first but is not what ships (#300)
		string root = Path.Combine(_tempDir, "checkout");
		Directory.CreateDirectory(root);
		File.WriteAllText(Path.Combine(root, "Alpha.Benchmarks.csproj"), """
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup>
					<OutputType>Exe</OutputType>
				</PropertyGroup>
			</Project>
			""");
		File.WriteAllText(Path.Combine(root, "Beta.csproj"), """
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup>
					<OutputType>Exe</OutputType>
				</PropertyGroup>
			</Project>
			""");

		Assert.AreEqual("Beta.exe", ProjectDetector.Detect(root).ExecutableName);
	}

	[TestMethod]
	public void Detect_LibraryBesideItsConsoleApp_ReadsInstallerPropertiesFromTheApp()
	{
		// The library is the primary project, but the installer ships the ConsoleApp (#302)
		string root = Path.Combine(_tempDir, "Widget");
		Directory.CreateDirectory(Path.Combine(root, "Widget"));
		Directory.CreateDirectory(Path.Combine(root, "Widget.ConsoleApp"));
		File.WriteAllText(Path.Combine(root, "Widget", "Widget.csproj"), """
			<Project Sdk="ktsu.Sdk">
			</Project>
			""");
		File.WriteAllText(Path.Combine(root, "Widget.ConsoleApp", "Widget.ConsoleApp.csproj"), """
			<Project Sdk="ktsu.Sdk.ConsoleApp">
				<PropertyGroup>
					<WinGetCommandAlias>widget</WinGetCommandAlias>
					<WinGetPackageExecutable>widget.exe</WinGetPackageExecutable>
				</PropertyGroup>
			</Project>
			""");

		ProjectInfo result = ProjectDetector.Detect(root, "Widget");

		Assert.AreEqual("widget", result.CommandAlias);
		Assert.AreEqual("widget.exe", result.ExecutableName);
		Assert.IsFalse(ProjectDetector.IsLibraryOnlyProject(root, result, "Widget"));
	}

	[TestMethod]
	public void Detect_SingleAppProject_ReadsItsOwnInstallerProperties()
	{
		string root = Path.Combine(_tempDir, "Gadget");
		Directory.CreateDirectory(root);
		File.WriteAllText(Path.Combine(root, "Gadget.csproj"), """
			<Project Sdk="ktsu.Sdk.ConsoleApp">
				<PropertyGroup>
					<WinGetCommandAlias>gdg</WinGetCommandAlias>
					<WinGetPackageExecutable>gdg.exe</WinGetPackageExecutable>
				</PropertyGroup>
			</Project>
			""");

		ProjectInfo result = ProjectDetector.Detect(root);

		Assert.AreEqual("gdg", result.CommandAlias);
		Assert.AreEqual("gdg.exe", result.ExecutableName);
	}

	[TestMethod]
	public void Detect_CanonicalFolder_PicksTheMainProject()
	{
		string root = CreateAppRepository("SomeApp");

		Assert.AreEqual("SomeApp.exe", ProjectDetector.Detect(root).ExecutableName);
	}

	[TestMethod]
	public void Detect_WorkspaceWithTrailingSeparator_PicksTheMainProject()
	{
		string root = CreateAppRepository("SomeApp") + Path.DirectorySeparatorChar;

		Assert.AreEqual("SomeApp.exe", ProjectDetector.Detect(root).ExecutableName);
	}

	[TestMethod]
	public void Detect_LowercaseCloneFolder_PicksTheMainProject()
	{
		string root = CreateAppRepository("someapp");

		Assert.AreEqual("SomeApp.exe", ProjectDetector.Detect(root).ExecutableName);
	}

	[TestMethod]
	public void Detect_GivenRepositoryName_PicksTheMainProjectWhateverTheFolderIsCalled()
	{
		string root = CreateAppRepository("checkout");

		Assert.AreEqual("SomeApp.exe", ProjectDetector.Detect(root, "SomeApp").ExecutableName);
	}

	[TestMethod]
	public void Detect_FallbackName_IgnoresTrailingSeparator()
	{
		string root = Path.Combine(_tempDir, "Empty");
		Directory.CreateDirectory(root);

		Assert.AreEqual("Empty", ProjectDetector.Detect(root + Path.DirectorySeparatorChar).Name);
	}

	[TestMethod]
	public void IsLibraryOnlyProject_WorkspaceWithTrailingSeparator_IsLibraryOnly()
	{
		string root = CreateLibraryRepository("SomeLibrary") + Path.DirectorySeparatorChar;

		Assert.IsTrue(ProjectDetector.IsLibraryOnlyProject(root, ProjectDetector.Detect(root)));
	}

	[TestMethod]
	public void IsLibraryOnlyProject_LowercaseCloneFolder_IsLibraryOnly()
	{
		string root = CreateLibraryRepository("somelibrary");

		Assert.IsTrue(ProjectDetector.IsLibraryOnlyProject(root, ProjectDetector.Detect(root)));
	}

	[TestMethod]
	public void IsLibraryOnlyProject_GivenRepositoryName_IsLibraryOnlyWhateverTheFolderIsCalled()
	{
		string root = CreateLibraryRepository("checkout");

		Assert.IsTrue(ProjectDetector.IsLibraryOnlyProject(root, ProjectDetector.Detect(root, "SomeLibrary"), "SomeLibrary"));
	}

	[TestMethod]
	public void Detect_SdkAppElementForm_NotLibraryOnly()
	{
		// Arrange - the standard ktsu.dev shape: multiple <Sdk Name="..." /> elements rather than
		// a single Sdk="..." attribute, and no literal <OutputType> (ktsu.Sdk.App sets it via its
		// own props). Project name matches the repo directory, so it is the "main" project.
		string projectName = Path.GetFileName(_tempDir);
		string csproj = $"""
			<Project>
				<Sdk Name="Microsoft.NET.Sdk" />
				<Sdk Name="ktsu.Sdk" />
				<Sdk Name="ktsu.Sdk.App" />
				<PropertyGroup>
					<TargetFramework>net10.0</TargetFramework>
				</PropertyGroup>
			</Project>
			""";
		File.WriteAllText(Path.Combine(_tempDir, $"{projectName}.csproj"), csproj);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);
		bool isLibraryOnly = ProjectDetector.IsLibraryOnlyProject(_tempDir, result);

		// Assert
		Assert.IsFalse(isLibraryOnly, "An app project using the multi-<Sdk Name> element form should be detected as executable, not library-only");
	}

	[TestMethod]
	public void Detect_TestProject_Excluded()
	{
		// Arrange
		string csproj = @"<Project Sdk=""Microsoft.NET.Sdk.Test"">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
  </PropertyGroup>
</Project>";
		File.WriteAllText(Path.Combine(_tempDir, "MyApp.Tests.csproj"), csproj);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);
		bool isLibraryOnly = ProjectDetector.IsLibraryOnlyProject(_tempDir, result);

		// Assert
		Assert.IsTrue(isLibraryOnly, "Test projects should be treated as library-only (excluded from Winget)");
	}

	[TestMethod]
	public void Detect_ReadsVersionFromVersionMd()
	{
		// Arrange
		File.WriteAllText(Path.Combine(_tempDir, "VERSION.md"), "2.5.1");
		File.WriteAllText(Path.Combine(_tempDir, "MyApp.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("2.5.1", result.Version);
	}

	[TestMethod]
	public void Detect_ReadsPublisherFromAuthorsMd()
	{
		// Arrange
		File.WriteAllText(Path.Combine(_tempDir, "AUTHORS.md"), "ktsu.dev\nOther Author");
		File.WriteAllText(Path.Combine(_tempDir, "MyApp.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("ktsu.dev", result.Publisher);
	}

	[TestMethod]
	public void Detect_ReadsNameFromReadmeMd()
	{
		// Arrange
		File.WriteAllText(Path.Combine(_tempDir, "README.md"), "# MyAwesomeProject\n\nThis is a cool project.");
		File.WriteAllText(Path.Combine(_tempDir, "MyApp.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("MyAwesomeProject", result.Name);
	}

	[TestMethod]
	public void Detect_ReadsShortDescriptionFromReadme()
	{
		// Arrange
		File.WriteAllText(Path.Combine(_tempDir, "README.md"), "# Project\n\nA short description of the project.");
		File.WriteAllText(Path.Combine(_tempDir, "MyApp.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("A short description of the project.", result.ShortDescription);
	}

	[TestMethod]
	public void Detect_ReadsQuotedDescriptionFromReadme()
	{
		// Arrange
		File.WriteAllText(Path.Combine(_tempDir, "README.md"), "# Project\n\n> A quoted description");
		File.WriteAllText(Path.Combine(_tempDir, "MyApp.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("A quoted description", result.ShortDescription);
	}

	[TestMethod]
	public void Detect_ReadsDescriptionFromDescriptionMd()
	{
		// Arrange
		File.WriteAllText(Path.Combine(_tempDir, "DESCRIPTION.md"), "A full detailed description of the project.");
		File.WriteAllText(Path.Combine(_tempDir, "MyApp.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("A full detailed description of the project.", result.Description);
	}

	[TestMethod]
	public void Detect_ReadsTagsFromTagsMd()
	{
		// Arrange
		File.WriteAllText(Path.Combine(_tempDir, "TAGS.md"), "utility;cli;tool");
		File.WriteAllText(Path.Combine(_tempDir, "MyApp.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>");

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.IsTrue(result.Tags.Contains("utility"));
		Assert.IsTrue(result.Tags.Contains("cli"));
		Assert.IsTrue(result.Tags.Contains("tool"));
	}

	[TestMethod]
	public void Detect_NodeProject_IdentifiesType()
	{
		// Arrange
		string packageJson = @"{
  ""name"": ""my-node-app"",
  ""version"": ""1.0.0"",
  ""description"": ""A Node.js application"",
  ""bin"": {
    ""myapp"": ""./bin/index.js""
  }
}";
		File.WriteAllText(Path.Combine(_tempDir, "package.json"), packageJson);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("node", result.Type);
		Assert.AreEqual("my-node-app", result.Name);
		Assert.IsTrue(result.Tags.Contains("nodejs"));
		Assert.IsTrue(result.Tags.Contains("javascript"));
	}

	[TestMethod]
	public void Detect_NodeLibrary_DetectedAsLibraryOnly()
	{
		// Arrange
		string packageJson = @"{
  ""name"": ""my-lib"",
  ""version"": ""1.0.0"",
  ""main"": ""index.js""
}";
		File.WriteAllText(Path.Combine(_tempDir, "package.json"), packageJson);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);
		bool isLibraryOnly = ProjectDetector.IsLibraryOnlyProject(_tempDir, result);

		// Assert
		Assert.IsTrue(isLibraryOnly, "Node library without bin should be library-only");
	}

	[TestMethod]
	public void Detect_RustProject_IdentifiesType()
	{
		// Arrange
		string cargoToml = @"[package]
name = ""my-rust-app""
version = ""0.1.0""
edition = ""2021""
";
		File.WriteAllText(Path.Combine(_tempDir, "Cargo.toml"), cargoToml);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("rust", result.Type);
		Assert.AreEqual("my-rust-app", result.Name);
		Assert.IsTrue(result.Tags.Contains("rust"));
	}

	[TestMethod]
	public void Detect_UnknownProject_FallsBackToDirectoryName()
	{
		// Arrange - empty directory

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("unknown", result.Type);
		Assert.AreEqual(Path.GetFileName(_tempDir), result.Name);
	}

	[TestMethod]
	public void Detect_CSharpWithWingetProperties_ReadsCommandAlias()
	{
		// Arrange
		string csproj = @"<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <WinGetPackageExecutable>myapp.exe</WinGetPackageExecutable>
    <WinGetCommandAlias>myapp</WinGetCommandAlias>
  </PropertyGroup>
</Project>";
		File.WriteAllText(Path.Combine(_tempDir, "MyApp.csproj"), csproj);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("myapp.exe", result.ExecutableName);
		Assert.AreEqual("myapp", result.CommandAlias);
	}

	[TestMethod]
	public void IsLibraryOnlyProject_ExecutableProject_ReturnsFalse()
	{
		// Arrange
		string projectName = Path.GetFileName(_tempDir);
		string csproj = @"<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
  </PropertyGroup>
</Project>";
		File.WriteAllText(Path.Combine(_tempDir, $"{projectName}.csproj"), csproj);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);
		bool isLibraryOnly = ProjectDetector.IsLibraryOnlyProject(_tempDir, result);

		// Assert
		Assert.IsFalse(isLibraryOnly, "Executable project should not be library-only");
	}

	[TestMethod]
	[DataRow("ktsu.Sdk.App")]
	[DataRow("ktsu.Sdk.ConsoleApp")]
	[DataRow("ktsu.Sdk.iOS")]
	[DataRow("ktsu.Sdk.Windows")]
	[DataRow("ktsu.Sdk.Linux")]
	[DataRow("ktsu.Sdk.macOS")]
	public void IsLibraryOnlyProject_ExecutableSdkAttributeForm_ReturnsFalse(string sdk)
	{
		// Arrange: these SDKs set OutputType themselves, so the project carries no literal
		// <OutputType> element and the SDK reference is the only executable signal.
		string projectName = Path.GetFileName(_tempDir);
		string csproj = $@"<Project Sdk=""{sdk}/1.0.0"">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
</Project>";
		File.WriteAllText(Path.Combine(_tempDir, $"{projectName}.csproj"), csproj);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);
		bool isLibraryOnly = ProjectDetector.IsLibraryOnlyProject(_tempDir, result);

		// Assert
		Assert.IsFalse(isLibraryOnly, $"{sdk} produces an executable, so the repository is not library-only");
	}

	[TestMethod]
	[DataRow("ktsu.Sdk.App")]
	[DataRow("ktsu.Sdk.ConsoleApp")]
	[DataRow("ktsu.Sdk.iOS")]
	[DataRow("ktsu.Sdk.Windows")]
	[DataRow("ktsu.Sdk.Linux")]
	[DataRow("ktsu.Sdk.macOS")]
	public void IsLibraryOnlyProject_ExecutableSdkElementForm_ReturnsFalse(string sdk)
	{
		// Arrange: the standard ktsu.dev shape, layering SDKs as <Sdk Name="..." /> elements.
		string projectName = Path.GetFileName(_tempDir);
		string csproj = $@"<Project>
  <Sdk Name=""Microsoft.NET.Sdk"" />
  <Sdk Name=""ktsu.Sdk"" />
  <Sdk Name=""{sdk}"" />
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
</Project>";
		File.WriteAllText(Path.Combine(_tempDir, $"{projectName}.csproj"), csproj);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);
		bool isLibraryOnly = ProjectDetector.IsLibraryOnlyProject(_tempDir, result);

		// Assert
		Assert.IsFalse(isLibraryOnly, $"{sdk} produces an executable, so the repository is not library-only");
	}

	[TestMethod]
	public void Detect_CSharpProject_ReadsPackageTags()
	{
		// Arrange
		string csproj = @"<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <PackageTags>serialization;json;xml</PackageTags>
  </PropertyGroup>
</Project>";
		File.WriteAllText(Path.Combine(_tempDir, "MyLib.csproj"), csproj);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.IsTrue(result.Tags.Contains("serialization"));
		Assert.IsTrue(result.Tags.Contains("json"));
		Assert.IsTrue(result.Tags.Contains("xml"));
	}

	[TestMethod]
	public void Detect_TestProjectEnumeratedFirst_ReadsMetadataFromMainProject()
	{
		// Arrange: Directory.GetFiles returns the root directory's own files before it descends,
		// so the test project here is always handed back first. Reading whichever project the
		// filesystem offers first would source the Winget manifest from the test assembly.
		string repoName = Path.GetFileName(_tempDir);
		WriteProject(Path.Combine(_tempDir, "MyApp.Tests.csproj"), "MyApp.Tests", "Unit tests, not a shipping product");
		WriteProject(Path.Combine(_tempDir, "src", $"{repoName}.csproj"), "MyApp", "The application people install");

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("MyApp", result.Name);
		Assert.AreEqual("MyApp.exe", result.ExecutableName);
		Assert.AreEqual("The application people install", result.Description);
	}

	[TestMethod]
	public void Detect_MainAndSatelliteProjects_ReadsMetadataFromMainProject()
	{
		// Arrange: the standard ktsu.dev layout, where the main project sits alongside its test
		// and demo projects as sibling directories and nothing pins the enumeration order.
		string repoName = Path.GetFileName(_tempDir);
		WriteProject(Path.Combine(_tempDir, $"{repoName}.Tests", $"{repoName}.Tests.csproj"), "TheTests", "Unit tests");
		WriteProject(Path.Combine(_tempDir, $"{repoName}.Demo", $"{repoName}.Demo.csproj"), "TheDemo", "A demo harness");
		WriteProject(Path.Combine(_tempDir, repoName, $"{repoName}.csproj"), "TheApp", "The application people install");

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("TheApp", result.Name);
		Assert.AreEqual("TheApp.exe", result.ExecutableName);
		Assert.AreEqual("The application people install", result.Description);
	}

	[TestMethod]
	public void Detect_NoProjectNamedForRepo_PrefersProjectPrefixedWithRepoName()
	{
		// Arrange: no project carries the repository's exact name, so the one that extends it
		// wins over an unrelated project that is both enumerated and sorted first.
		string repoName = Path.GetFileName(_tempDir);
		WriteProject(Path.Combine(_tempDir, "Aux.csproj"), "Aux", "A vendored helper");
		WriteProject(Path.Combine(_tempDir, $"{repoName}.Tool", $"{repoName}.Tool.csproj"), "TheTool", "The tool people install");

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("TheTool", result.Name);
		Assert.AreEqual("The tool people install", result.Description);
	}

	[TestMethod]
	public void Detect_OnlyTestProjects_StillIdentifiesCSharp()
	{
		// Arrange: with nothing but test projects there is no main project to prefer, and the
		// repository must still be recognised as C# so it can be classified as library-only.
		WriteProject(Path.Combine(_tempDir, "MyApp.Tests", "MyApp.Tests.csproj"), "MyApp.Tests", "Unit tests");

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);

		// Assert
		Assert.AreEqual("csharp", result.Type);
		Assert.IsTrue(ProjectDetector.IsLibraryOnlyProject(_tempDir, result), "A repository of only test projects has nothing to package");
	}

	[TestMethod]
	public void Detect_DemoProjectExcluded()
	{
		// Arrange
		string projectName = Path.GetFileName(_tempDir);
		string mainCsproj = @"<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <TargetFrameworks>net6.0;net8.0</TargetFrameworks>
    <IsPackable>true</IsPackable>
  </PropertyGroup>
</Project>";
		string demoCsproj = @"<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
  </PropertyGroup>
</Project>";
		File.WriteAllText(Path.Combine(_tempDir, $"{projectName}.csproj"), mainCsproj);
		File.WriteAllText(Path.Combine(_tempDir, $"{projectName}.Demo.csproj"), demoCsproj);

		// Act
		ProjectInfo result = ProjectDetector.Detect(_tempDir);
		bool isLibraryOnly = ProjectDetector.IsLibraryOnlyProject(_tempDir, result);

		// Assert
		Assert.IsTrue(isLibraryOnly, "Demo projects should be excluded, leaving library-only");
	}

	/// <summary>
	/// Writes a minimal executable project file, creating its directory if needed.
	/// </summary>
	private static void WriteProject(string path, string assemblyName, string description)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, $"""
			<Project Sdk="Microsoft.NET.Sdk">
			  <PropertyGroup>
			    <OutputType>Exe</OutputType>
			    <TargetFramework>net10.0</TargetFramework>
			    <AssemblyName>{assemblyName}</AssemblyName>
			    <Description>{description}</Description>
			  </PropertyGroup>
			</Project>
			""");
	}
}
