using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Jaket.Tests
{
    /// <summary>
    /// Tests for validating successful compilation of the Jaket mod.
    /// Feature: ultrakill-version-update, Property 6: Successful compilation produces output
    /// Validates: Requirements 4.1
    /// </summary>
    public class CompilationTests
    {
        private readonly string _projectRoot;
        private readonly string _outputPath;
        private readonly string _expectedDllPath;

        public CompilationTests()
        {
            // Get the project root directory (go up from test project to solution root)
            _projectRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            _outputPath = Path.Combine(_projectRoot, "bin", "Debug", "netstandard2.1");
            _expectedDllPath = Path.Combine(_outputPath, "Jaket.dll");
        }

        /// <summary>
        /// Property 6: Successful compilation produces output
        /// For any valid source code state, successful compilation should produce a Jaket.dll file in the output directory
        /// Validates: Requirements 4.1
        /// </summary>
        [Fact]
        public void Compilation_ShouldProduceJaketDll()
        {
            // Arrange
            var projectPath = Path.Combine(_projectRoot, "Jaket.csproj");
            
            // Verify project file exists
            Assert.True(File.Exists(projectPath), 
                $"Project file not found at: {projectPath}");

            // Act - Run dotnet build
            var buildResult = RunDotnetBuild(projectPath);

            // Assert - Check exit code is 0 (success)
            Assert.True(buildResult.ExitCode == 0, 
                $"Build failed with exit code {buildResult.ExitCode}. Output:\n{buildResult.Output}\n{buildResult.Error}");

            // Assert - Check that Jaket.dll was created
            Assert.True(File.Exists(_expectedDllPath), 
                $"Jaket.dll was not created at expected path: {_expectedDllPath}");

            // Assert - Check that the DLL has a reasonable size (> 0 bytes)
            var fileInfo = new FileInfo(_expectedDllPath);
            Assert.True(fileInfo.Length > 0, 
                $"Jaket.dll exists but has zero size");

            // Additional validation - DLL should be reasonably sized (at least 10KB for a real assembly)
            Assert.True(fileInfo.Length > 10240, 
                $"Jaket.dll is suspiciously small ({fileInfo.Length} bytes), may be corrupted");
        }

        /// <summary>
        /// Validates that the build output contains no errors
        /// </summary>
        [Fact]
        public void Compilation_ShouldHaveNoErrors()
        {
            // Arrange
            var projectPath = Path.Combine(_projectRoot, "Jaket.csproj");

            // Act
            var buildResult = RunDotnetBuild(projectPath);

            // Assert - Exit code should be 0 (success)
            Assert.True(buildResult.ExitCode == 0, 
                $"Build failed with exit code {buildResult.ExitCode}");
            
            // Assert - No errors in output
            Assert.DoesNotContain("error CS", buildResult.Output, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("error CS", buildResult.Error, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Validates that the compiled DLL has correct metadata
        /// </summary>
        [Fact]
        public void CompiledDll_ShouldHaveCorrectMetadata()
        {
            // Arrange - Ensure DLL exists
            if (!File.Exists(_expectedDllPath))
            {
                // Build first if DLL doesn't exist
                var projectPath = Path.Combine(_projectRoot, "Jaket.csproj");
                var buildResult = RunDotnetBuild(projectPath);
                Assert.True(buildResult.ExitCode == 0);
            }

            // Act - Get file info
            var fileInfo = new FileInfo(_expectedDllPath);

            // Assert - File should be a recent build (modified within last hour)
            var timeSinceModified = DateTime.Now - fileInfo.LastWriteTime;
            Assert.True(timeSinceModified.TotalHours < 1, 
                $"DLL was last modified {timeSinceModified.TotalHours:F2} hours ago, may be stale");

            // Assert - File extension should be .dll
            Assert.Equal(".dll", fileInfo.Extension.ToLowerInvariant());

            // Assert - File name should be exactly "Jaket.dll"
            Assert.Equal("Jaket.dll", fileInfo.Name);
        }

        private BuildResult RunDotnetBuild(string projectPath)
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = $"build \"{projectPath}\" --configuration Debug",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = _projectRoot
                }
            };

            process.Start();
            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();

            return new BuildResult
            {
                ExitCode = process.ExitCode,
                Output = output,
                Error = error
            };
        }

        private class BuildResult
        {
            public int ExitCode { get; set; }
            public string Output { get; set; }
            public string Error { get; set; }
        }
    }

    /// <summary>
    /// Tests for validating version consistency across project files.
    /// Feature: ultrakill-version-update, Property 7: Version consistency across files
    /// Validates: Requirements 5.4
    /// </summary>
    public class VersionConsistencyTests
    {
        private readonly string _projectRoot;
        private readonly string _manifestPath;
        private readonly string _csprojPath;
        private readonly string _versionCsPath;

        public VersionConsistencyTests()
        {
            // Get the project root directory
            _projectRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            _manifestPath = Path.Combine(_projectRoot, "manifest.json");
            _csprojPath = Path.Combine(_projectRoot, "Jaket.csproj");
            _versionCsPath = Path.Combine(_projectRoot, "src", "Jaket", "Version.cs");
        }

        /// <summary>
        /// Property 7: Version consistency across files
        /// For any version number, it should be identical in manifest.json, Jaket.csproj, and Version.cs
        /// Validates: Requirements 5.4
        /// </summary>
        [Fact]
        public void VersionNumbers_ShouldBeConsistentAcrossAllFiles()
        {
            // Arrange - Verify all files exist
            Assert.True(File.Exists(_manifestPath), 
                $"manifest.json not found at: {_manifestPath}");
            Assert.True(File.Exists(_csprojPath), 
                $"Jaket.csproj not found at: {_csprojPath}");
            Assert.True(File.Exists(_versionCsPath), 
                $"Version.cs not found at: {_versionCsPath}");

            // Act - Extract version from each file
            var manifestVersion = ExtractVersionFromManifest(_manifestPath);
            var csprojVersion = ExtractVersionFromCsproj(_csprojPath);
            var versionCsVersion = ExtractVersionFromVersionCs(_versionCsPath);

            // Assert - All versions should be non-null
            Assert.NotNull(manifestVersion);
            Assert.NotNull(csprojVersion);
            Assert.NotNull(versionCsVersion);

            // Assert - All versions should match
            Assert.Equal(manifestVersion, csprojVersion);
            Assert.Equal(manifestVersion, versionCsVersion);
            Assert.Equal(csprojVersion, versionCsVersion);

            // Assert - Version should follow semantic versioning pattern (X.Y.Z)
            var semverPattern = @"^\d+\.\d+\.\d+$";
            Assert.Matches(semverPattern, manifestVersion);
        }

        /// <summary>
        /// Validates that manifest.json contains a valid version_number field
        /// </summary>
        [Fact]
        public void ManifestJson_ShouldContainValidVersionNumber()
        {
            // Arrange
            Assert.True(File.Exists(_manifestPath));

            // Act
            var version = ExtractVersionFromManifest(_manifestPath);

            // Assert
            Assert.NotNull(version);
            Assert.NotEmpty(version);
            Assert.Matches(@"^\d+\.\d+\.\d+$", version);
        }

        /// <summary>
        /// Validates that Jaket.csproj contains a valid Version element
        /// </summary>
        [Fact]
        public void JaketCsproj_ShouldContainValidVersion()
        {
            // Arrange
            Assert.True(File.Exists(_csprojPath));

            // Act
            var version = ExtractVersionFromCsproj(_csprojPath);

            // Assert
            Assert.NotNull(version);
            Assert.NotEmpty(version);
            Assert.Matches(@"^\d+\.\d+\.\d+$", version);
        }

        /// <summary>
        /// Validates that Version.cs contains a valid CURRENT constant
        /// </summary>
        [Fact]
        public void VersionCs_ShouldContainValidCurrentConstant()
        {
            // Arrange
            Assert.True(File.Exists(_versionCsPath));

            // Act
            var version = ExtractVersionFromVersionCs(_versionCsPath);

            // Assert
            Assert.NotNull(version);
            Assert.NotEmpty(version);
            Assert.Matches(@"^\d+\.\d+\.\d+$", version);
        }

        private string ExtractVersionFromManifest(string path)
        {
            var content = File.ReadAllText(path);
            var match = Regex.Match(content, @"""version_number""\s*:\s*""([^""]+)""");
            return match.Success ? match.Groups[1].Value : null;
        }

        private string ExtractVersionFromCsproj(string path)
        {
            var doc = XDocument.Load(path);
            var versionElement = doc.Descendants("Version").FirstOrDefault();
            return versionElement?.Value;
        }

        private string ExtractVersionFromVersionCs(string path)
        {
            var content = File.ReadAllText(path);
            var match = Regex.Match(content, @"public\s+const\s+string\s+CURRENT\s*=\s*""([^""]+)""");
            return match.Success ? match.Groups[1].Value : null;
        }
    }
}
