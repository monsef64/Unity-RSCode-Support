using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace RSCodeEditor
{
    public class ProjectGeneration : IGenerator
    {
        private enum ScriptingLanguage
        {
            None,
            CSharp
        }

        public static readonly string MSBuildNamespaceUri = "http://schemas.microsoft.com/developer/msbuild/2003";

        private const string k_WindowsNewline = "\r\n";

        private const string k_UnityProjectTypeGuid = "{E097FAD1-6243-4DAD-9C02-E9B9EFC3FFC1}";
        private const string k_CSharpProjectTypeGuid = "{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}";

        private static readonly Dictionary<string, ScriptingLanguage> k_BuiltinSupportedExtensions =
            new Dictionary<string, ScriptingLanguage>(StringComparer.OrdinalIgnoreCase)
            {
                { "cs", ScriptingLanguage.CSharp },
                { "uxml", ScriptingLanguage.None },
                { "uss", ScriptingLanguage.None },
                { "shader", ScriptingLanguage.None },
                { "compute", ScriptingLanguage.None },
                { "cginc", ScriptingLanguage.None },
                { "hlsl", ScriptingLanguage.None },
                { "glslinc", ScriptingLanguage.None },
                { "template", ScriptingLanguage.None },
                { "raytrace", ScriptingLanguage.None },
                { "json", ScriptingLanguage.None },
                { "rsp", ScriptingLanguage.None },
                { "asmdef", ScriptingLanguage.None },
                { "asmref", ScriptingLanguage.None },
            };

        private readonly string m_ProjectName;
        private readonly string m_ProjectDirectory;
        private readonly IAssemblyNameProvider m_AssemblyNameProvider;
        private readonly IFileIO m_FileIOProvider;
        private readonly IGUIDGenerator m_GUIDGenerator;

        private string[] m_ProjectSupportedExtensions = Array.Empty<string>();
        private string[] m_BuiltinSupportedExtensionsArray = Array.Empty<string>();

        public string ProjectDirectory => m_ProjectDirectory;
        public IAssemblyNameProvider AssemblyNameProvider => m_AssemblyNameProvider;

        public ProjectGeneration()
            : this(Directory.GetParent(Application.dataPath).FullName)
        {
        }

        public ProjectGeneration(string projectDirectory)
            : this(projectDirectory, new AssemblyNameProvider(), new FileIOProvider(), new GUIDProvider())
        {
        }

        public ProjectGeneration(
            string projectDirectory,
            IAssemblyNameProvider assemblyNameProvider,
            IFileIO fileIOProvider,
            IGUIDGenerator guidGenerator)
        {
            m_ProjectDirectory = projectDirectory.NormalizePath();
            m_ProjectName = Path.GetFileName(m_ProjectDirectory);
            m_AssemblyNameProvider = assemblyNameProvider;
            m_FileIOProvider = fileIOProvider;
            m_GUIDGenerator = guidGenerator;
        }

        public bool SyncIfNeeded(
            string[] addedFiles,
            string[] deletedFiles,
            string[] movedFiles,
            string[] movedFromFiles,
            string[] importedFiles)
        {
            SetupProjectSupportedExtensions();

            var allChangedFiles = addedFiles
                .Concat(deletedFiles)
                .Concat(movedFiles)
                .Concat(movedFromFiles)
                .Concat(importedFiles);

            if (HasFilesBeenModified(allChangedFiles))
            {
                Sync();
                return true;
            }

            return false;
        }

        private bool HasFilesBeenModified(IEnumerable<string> files)
        {
            return files.Any(ShouldFileBePartOfSolution);
        }

        private static string GetExtensionWithoutDot(string path)
        {
            if (string.IsNullOrEmpty(path))
                return string.Empty;

            var ext = Path.GetExtension(path);
            return ext.Length > 0 && ext[0] == '.' ? ext.Substring(1) : ext;
        }

        private bool ShouldFileBePartOfSolution(string file)
        {
            if (string.IsNullOrEmpty(file))
                return false;

            var extension = GetExtensionWithoutDot(file);
            if (string.Equals(extension, "dll", StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(extension, "asmdef", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(extension, "asmref", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(extension, "rsp", StringComparison.OrdinalIgnoreCase))
                return true;

            return IsSupportedExtension(extension);
        }

        private bool IsSupportedExtension(string extension)
        {
            if (string.IsNullOrEmpty(extension))
                return false;

            if (k_BuiltinSupportedExtensions.ContainsKey(extension))
                return true;

            return m_ProjectSupportedExtensions.Any(ext =>
                string.Equals(ext, extension, StringComparison.OrdinalIgnoreCase));
        }

        public void Sync()
        {
            SetupProjectSupportedExtensions();
            m_AssemblyNameProvider.ResetPackageInfoCache();

            bool externalCodeAlreadyGeneratedProjects = Assets.IsEmpty();
            GenerateAndWriteSolutionAndProjects();
        }

        private static class Assets
        {
            public static bool IsEmpty() => false;
        }

        public bool SolutionExists()
        {
            return m_FileIOProvider.Exists(SolutionFile());
        }

        public string SolutionFile()
        {
            return Path.Combine(m_ProjectDirectory, $"{m_ProjectName}.sln");
        }

        public string ProjectFile(Assembly assembly)
        {
            var projectName = m_AssemblyNameProvider.GetProjectName(assembly.name, assembly.defines);
            return Path.Combine(m_ProjectDirectory, $"{projectName}.csproj");
        }

        public void GenerateAll(bool generateAll)
        {
            var allFlags =
                ProjectGenerationFlag.Embedded |
                ProjectGenerationFlag.Local |
                ProjectGenerationFlag.Registry |
                ProjectGenerationFlag.Git |
                ProjectGenerationFlag.BuiltIn |
                ProjectGenerationFlag.Unknown |
                ProjectGenerationFlag.PlayerAssemblies |
                ProjectGenerationFlag.LocalTarBall;

            var current = m_AssemblyNameProvider.ProjectGenerationFlag;
            foreach (ProjectGenerationFlag flag in Enum.GetValues(typeof(ProjectGenerationFlag)))
            {
                if (flag == ProjectGenerationFlag.None || !allFlags.HasFlag(flag))
                    continue;

                bool hasFlag = current.HasFlag(flag);
                if (generateAll && !hasFlag)
                {
                    m_AssemblyNameProvider.ToggleProjectGeneration(flag);
                }
                else if (!generateAll && hasFlag)
                {
                    m_AssemblyNameProvider.ToggleProjectGeneration(flag);
                }
            }
        }

        private void SetupProjectSupportedExtensions()
        {
            m_ProjectSupportedExtensions = m_AssemblyNameProvider.ProjectSupportedExtensions ?? Array.Empty<string>();
            m_BuiltinSupportedExtensionsArray = k_BuiltinSupportedExtensions.Keys.ToArray();
        }

        private void GenerateAndWriteSolutionAndProjects()
        {
            var assemblies = m_AssemblyNameProvider
                .GetAssemblies(ShouldFileBePartOfSolution)
                .ToList();

            var allAssetProjectParts = GenerateAllAssetProjectParts();

            var responseFilesData = assemblies.ToDictionary(
                assembly => assembly,
                ParseResponseFileData);

            var allProjectIslands = assemblies
                .Where(a => !m_AssemblyNameProvider.IsInternalizedPackagePath(a.sourceFiles.FirstOrDefault()))
                .ToList();

            SyncSolution(allProjectIslands);

            foreach (var assembly in allProjectIslands)
            {
                var projectName = m_AssemblyNameProvider.GetProjectName(assembly.name, assembly.defines);
                allAssetProjectParts.TryGetValue(assembly.name, out var additionalAssets);
                var content = ProjectText(assembly, allProjectIslands, responseFilesData[assembly], additionalAssets);
                SyncFileIfNotChanged(ProjectFile(assembly), content);
            }
        }

        private List<ResponseFileData> ParseResponseFileData(Assembly assembly)
        {
            var systemReferenceDirectories = CompilationPipeline.GetSystemAssemblyDirectories(
                assembly.compilerOptions.ApiCompatibilityLevel);

            var responseFilesData = new List<ResponseFileData>();
            if (assembly.compilerOptions.ResponseFiles != null)
            {
                foreach (var responseFile in assembly.compilerOptions.ResponseFiles)
                {
                    if (string.IsNullOrEmpty(responseFile))
                        continue;

                    var data = m_AssemblyNameProvider.ParseResponseFile(
                        responseFile,
                        m_ProjectDirectory,
                        systemReferenceDirectories);
                    responseFilesData.Add(data);
                }
            }

            return responseFilesData;
        }

        private Dictionary<string, string> GenerateAllAssetProjectParts()
        {
            var stringBuilders = new Dictionary<string, StringBuilder>();

            foreach (string asset in m_AssemblyNameProvider.GetAllAssetPaths())
            {
                if (string.IsNullOrEmpty(asset))
                    continue;

                var extension = GetExtensionWithoutDot(asset);
                if (string.Equals(extension, "cs", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!IsSupportedExtension(extension))
                    continue;

                if (m_AssemblyNameProvider.IsInternalizedPackagePath(asset))
                    continue;

                var assemblyName = m_AssemblyNameProvider.GetAssemblyNameFromScriptPath(asset);
                if (string.IsNullOrEmpty(assemblyName))
                    continue;

                assemblyName = Path.GetFileNameWithoutExtension(assemblyName);

                if (!stringBuilders.TryGetValue(assemblyName, out var sb))
                {
                    sb = new StringBuilder();
                    stringBuilders[assemblyName] = sb;
                }

                var escapedPath = SecurityElement.Escape(m_FileIOProvider.EscapedRelativePathFor(asset, m_ProjectDirectory));
                sb.Append("     <None Include=\"").Append(escapedPath).Append("\" />").Append(k_WindowsNewline);
            }

            var result = new Dictionary<string, string>(stringBuilders.Count);
            foreach (var entry in stringBuilders)
            {
                result[entry.Key] = entry.Value.ToString();
            }

            return result;
        }

        private string ProjectText(
            Assembly assembly,
            List<Assembly> allProjectIslands,
            List<ResponseFileData> responseFilesData,
            string additionalAssets)
        {
            var projectName = m_AssemblyNameProvider.GetProjectName(assembly.name, assembly.defines);
            var projectGuid = m_GUIDGenerator.ProjectGuid(m_ProjectName, projectName);

            var defines = new HashSet<string>(assembly.defines ?? Array.Empty<string>());
            var unsafeFlag = assembly.compilerOptions.AllowUnsafeCode;
            var fullPathReferences = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var otherArguments = new List<string>();

            foreach (var rfd in responseFilesData)
            {
                if (rfd.Defines != null)
                {
                    foreach (var d in rfd.Defines)
                        defines.Add(d);
                }

                if (rfd.Unsafe)
                    unsafeFlag = true;

                if (rfd.FullPathReferences != null)
                {
                    foreach (var r in rfd.FullPathReferences)
                        fullPathReferences.Add(r);
                }

                if (rfd.OtherArguments != null)
                {
                    otherArguments.AddRange(rfd.OtherArguments);
                }
            }

            var langVersion = string.IsNullOrEmpty(assembly.compilerOptions.LanguageVersion)
                ? "latest"
                : assembly.compilerOptions.LanguageVersion;

            var rootNamespace = !string.IsNullOrEmpty(assembly.rootNamespace)
                ? assembly.rootNamespace
                : m_AssemblyNameProvider.ProjectGenerationRootNamespace;

            var isEditorAssembly = (assembly.flags & AssemblyFlags.EditorAssembly) == AssemblyFlags.EditorAssembly;
            var unityProjectType = isEditorAssembly ? "Editor:5" : "Game:1";

            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>").Append(k_WindowsNewline);
            sb.Append("<Project ToolsVersion=\"4.0\" DefaultTargets=\"Build\" xmlns=\"").Append(MSBuildNamespaceUri).Append("\">").Append(k_WindowsNewline);
            sb.Append("  <PropertyGroup>").Append(k_WindowsNewline);
            sb.Append("    <LangVersion>").Append(langVersion.EscapeXml()).Append("</LangVersion>").Append(k_WindowsNewline);
            sb.Append("  </PropertyGroup>").Append(k_WindowsNewline);

            sb.Append("  <PropertyGroup>").Append(k_WindowsNewline);
            sb.Append("    <Configuration Condition=\" '$(Configuration)' == '' \">Debug</Configuration>").Append(k_WindowsNewline);
            sb.Append("    <Platform Condition=\" '$(Platform)' == '' \">AnyCPU</Platform>").Append(k_WindowsNewline);
            sb.Append("    <ProductVersion>10.0.20506</ProductVersion>").Append(k_WindowsNewline);
            sb.Append("    <SchemaVersion>2.0</SchemaVersion>").Append(k_WindowsNewline);
            sb.Append("    <RootNamespace>").Append((rootNamespace ?? string.Empty).EscapeXml()).Append("</RootNamespace>").Append(k_WindowsNewline);
            sb.Append("    <ProjectGuid>{").Append(projectGuid).Append("}</ProjectGuid>").Append(k_WindowsNewline);
            sb.Append("    <OutputType>Library</OutputType>").Append(k_WindowsNewline);
            sb.Append("    <AppDesignerFolder>Properties</AppDesignerFolder>").Append(k_WindowsNewline);
            sb.Append("    <AssemblyName>").Append(assembly.name.EscapeXml()).Append("</AssemblyName>").Append(k_WindowsNewline);
            sb.Append("    <TargetFrameworkVersion>v4.7.1</TargetFrameworkVersion>").Append(k_WindowsNewline);
            sb.Append("    <FileAlignment>512</FileAlignment>").Append(k_WindowsNewline);
            sb.Append("    <BaseDirectory>.</BaseDirectory>").Append(k_WindowsNewline);
            sb.Append("  </PropertyGroup>").Append(k_WindowsNewline);

            sb.Append("  <PropertyGroup Condition=\" '$(Configuration)|$(Platform)' == 'Debug|AnyCPU' \">").Append(k_WindowsNewline);
            sb.Append("    <DebugSymbols>true</DebugSymbols>").Append(k_WindowsNewline);
            sb.Append("    <DebugType>full</DebugType>").Append(k_WindowsNewline);
            sb.Append("    <Optimize>false</Optimize>").Append(k_WindowsNewline);
            sb.Append("    <OutputPath>Temp\\bin\\Debug\\</OutputPath>").Append(k_WindowsNewline);
            sb.Append("    <DefineConstants>").Append(string.Join(";", defines).EscapeXml()).Append("</DefineConstants>").Append(k_WindowsNewline);
            sb.Append("    <ErrorReport>prompt</ErrorReport>").Append(k_WindowsNewline);
            sb.Append("    <WarningLevel>4</WarningLevel>").Append(k_WindowsNewline);
            sb.Append("    <NoWarn>0169</NoWarn>").Append(k_WindowsNewline);
            sb.Append("    <AllowUnsafeBlocks>").Append(unsafeFlag ? "True" : "False").Append("</AllowUnsafeBlocks>").Append(k_WindowsNewline);
            sb.Append("  </PropertyGroup>").Append(k_WindowsNewline);

            sb.Append("  <PropertyGroup>").Append(k_WindowsNewline);
            sb.Append("    <NoConfig>true</NoConfig>").Append(k_WindowsNewline);
            sb.Append("    <NoStdLib>true</NoStdLib>").Append(k_WindowsNewline);
            sb.Append("    <AddAdditionalExplicitAssemblyReferences>false</AddAdditionalExplicitAssemblyReferences>").Append(k_WindowsNewline);
            sb.Append("    <ImplicitlyExpandNETStandardFacades>false</ImplicitlyExpandNETStandardFacades>").Append(k_WindowsNewline);
            sb.Append("    <ImplicitlyExpandDesignTimeFacades>false</ImplicitlyExpandDesignTimeFacades>").Append(k_WindowsNewline);
            sb.Append("  </PropertyGroup>").Append(k_WindowsNewline);

            sb.Append("  <PropertyGroup>").Append(k_WindowsNewline);
            sb.Append("    <ProjectTypeGuids>").Append(k_UnityProjectTypeGuid).Append(";").Append(k_CSharpProjectTypeGuid).Append("</ProjectTypeGuids>").Append(k_WindowsNewline);
            sb.Append("    <UnityProjectGenerator>Package</UnityProjectGenerator>").Append(k_WindowsNewline);
            sb.Append("    <UnityProjectGeneratorVersion>2.0.22</UnityProjectGeneratorVersion>").Append(k_WindowsNewline);
            sb.Append("    <UnityProjectType>").Append(unityProjectType).Append("</UnityProjectType>").Append(k_WindowsNewline);
            sb.Append("    <UnityBuildTarget>").Append(EditorUserBuildSettings.activeBuildTarget).Append(":").Append((int)EditorUserBuildSettings.activeBuildTarget).Append("</UnityBuildTarget>").Append(k_WindowsNewline);
            sb.Append("    <UnityVersion>").Append(Application.unityVersion.EscapeXml()).Append("</UnityVersion>").Append(k_WindowsNewline);
            sb.Append("  </PropertyGroup>").Append(k_WindowsNewline);

            sb.Append("  <ItemGroup>").Append(k_WindowsNewline);
            sb.Append("    <ProjectCapability Include=\"Unity\" />").Append(k_WindowsNewline);
            sb.Append("  </ItemGroup>").Append(k_WindowsNewline);

            // Compile & Non-compile files
            sb.Append("  <ItemGroup>").Append(k_WindowsNewline);
            foreach (var sourceFile in assembly.sourceFiles)
            {
                var relativePath = m_FileIOProvider.EscapedRelativePathFor(sourceFile, m_ProjectDirectory);
                sb.Append("    <Compile Include=\"").Append(relativePath.EscapeXml()).Append("\" />").Append(k_WindowsNewline);
            }

            if (!string.IsNullOrEmpty(additionalAssets))
            {
                sb.Append(additionalAssets);
            }
            sb.Append("  </ItemGroup>").Append(k_WindowsNewline);

            // Compiled assembly references
            sb.Append("  <ItemGroup>").Append(k_WindowsNewline);
            var referencedAssemblies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var reference in assembly.compiledAssemblyReferences ?? Array.Empty<string>())
            {
                if (referencedAssemblies.Add(reference))
                {
                    AppendReference(sb, reference);
                }
            }

            foreach (var reference in fullPathReferences)
            {
                if (referencedAssemblies.Add(reference))
                {
                    AppendReference(sb, reference);
                }
            }

            // Internalized project references fall back to their compiled DLLs
            var islandSet = new HashSet<string>(
                allProjectIslands.Select(a => m_AssemblyNameProvider.GetProjectName(a.name, a.defines)),
                StringComparer.OrdinalIgnoreCase);

            var projectReferences = new List<Assembly>();
            foreach (var assemblyRef in assembly.assemblyReferences ?? Array.Empty<Assembly>())
            {
                var refProjectName = m_AssemblyNameProvider.GetProjectName(assemblyRef.name, assemblyRef.defines);
                if (islandSet.Contains(refProjectName))
                {
                    projectReferences.Add(assemblyRef);
                }
                else if (!string.IsNullOrEmpty(assemblyRef.outputPath) && referencedAssemblies.Add(assemblyRef.outputPath))
                {
                    AppendReference(sb, assemblyRef.outputPath);
                }
            }

            sb.Append("  </ItemGroup>").Append(k_WindowsNewline);

            // Project references
            if (projectReferences.Count > 0)
            {
                sb.Append("  <ItemGroup>").Append(k_WindowsNewline);
                foreach (var assemblyRef in projectReferences)
                {
                    var refProjectName = m_AssemblyNameProvider.GetProjectName(assemblyRef.name, assemblyRef.defines);
                    var refGuid = m_GUIDGenerator.ProjectGuid(m_ProjectName, refProjectName);
                    sb.Append("    <ProjectReference Include=\"").Append(refProjectName.EscapeXml()).Append(".csproj\">").Append(k_WindowsNewline);
                    sb.Append("      <Project>{").Append(refGuid).Append("}</Project>").Append(k_WindowsNewline);
                    sb.Append("      <Name>").Append(refProjectName.EscapeXml()).Append("</Name>").Append(k_WindowsNewline);
                    sb.Append("    </ProjectReference>").Append(k_WindowsNewline);
                }
                sb.Append("  </ItemGroup>").Append(k_WindowsNewline);
            }

            // Roslyn analyzers
            var analyzers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (assembly.compilerOptions.RoslynAnalyzerDllPaths != null)
            {
                foreach (var analyzer in assembly.compilerOptions.RoslynAnalyzerDllPaths)
                {
                    if (!string.IsNullOrEmpty(analyzer))
                        analyzers.Add(analyzer);
                }
            }

            foreach (var analyzer in m_AssemblyNameProvider.GetRoslynAnalyzerPaths())
            {
                if (!string.IsNullOrEmpty(analyzer))
                    analyzers.Add(analyzer);
            }

            if (analyzers.Count > 0)
            {
                sb.Append("  <ItemGroup>").Append(k_WindowsNewline);
                foreach (var analyzer in analyzers)
                {
                    var fullPath = Path.GetFullPath(analyzer);
                    sb.Append("    <Analyzer Include=\"").Append(fullPath.EscapeXml()).Append("\" />").Append(k_WindowsNewline);
                }
                sb.Append("  </ItemGroup>").Append(k_WindowsNewline);
            }

            sb.Append("  <Import Project=\"$(MSBuildToolsPath)\\Microsoft.CSharp.targets\" />").Append(k_WindowsNewline);
            sb.Append("  <!-- To modify your build process, add your task inside one of the targets below and uncomment it. -->").Append(k_WindowsNewline);
            sb.Append("  <Target Name=\"BeforeBuild\">").Append(k_WindowsNewline);
            sb.Append("  </Target>").Append(k_WindowsNewline);
            sb.Append("  <Target Name=\"AfterBuild\">").Append(k_WindowsNewline);
            sb.Append("  </Target>").Append(k_WindowsNewline);
            sb.Append("</Project>").Append(k_WindowsNewline);

            return sb.ToString();
        }

        private static void AppendReference(StringBuilder sb, string referencePath)
        {
            var fullPath = Path.GetFullPath(referencePath);
            var refName = Path.GetFileNameWithoutExtension(fullPath);
            sb.Append("    <Reference Include=\"").Append(refName.EscapeXml()).Append("\">").Append(k_WindowsNewline);
            sb.Append("      <HintPath>").Append(fullPath.EscapeXml()).Append("</HintPath>").Append(k_WindowsNewline);
            sb.Append("    </Reference>").Append(k_WindowsNewline);
        }

        private void SyncSolution(List<Assembly> islands)
        {
            var solutionText = SolutionText(islands);
            SyncFileIfNotChanged(SolutionFile(), solutionText);
        }

        private string SolutionText(List<Assembly> islands)
        {
            var sb = new StringBuilder();
            sb.Append(k_WindowsNewline);
            sb.Append("Microsoft Visual Studio Solution File, Format Version 12.00").Append(k_WindowsNewline);
            sb.Append("# Visual Studio 15").Append(k_WindowsNewline);

            var projectEntries = new List<(string Name, string Guid)>();

            foreach (var island in islands)
            {
                var projectName = m_AssemblyNameProvider.GetProjectName(island.name, island.defines);
                var projectGuid = m_GUIDGenerator.ProjectGuid(m_ProjectName, projectName);

                projectEntries.Add((projectName, projectGuid));

                sb.Append("Project(\"").Append(k_CSharpProjectTypeGuid).Append("\") = \"")
                    .Append(projectName).Append("\", \"")
                    .Append(projectName).Append(".csproj\", \"{")
                    .Append(projectGuid).Append("}\"")
                    .Append(k_WindowsNewline);
                sb.Append("EndProject").Append(k_WindowsNewline);
            }

            sb.Append("Global").Append(k_WindowsNewline);
            sb.Append("\tGlobalSection(SolutionConfigurationPlatforms) = preSolution").Append(k_WindowsNewline);
            sb.Append("\t\tDebug|Any CPU = Debug|Any CPU").Append(k_WindowsNewline);
            sb.Append("\tEndGlobalSection").Append(k_WindowsNewline);
            sb.Append("\tGlobalSection(ProjectConfigurationPlatforms) = postSolution").Append(k_WindowsNewline);

            foreach (var entry in projectEntries)
            {
                sb.Append("\t\t{").Append(entry.Guid).Append("}.Debug|Any CPU.ActiveCfg = Debug|Any CPU").Append(k_WindowsNewline);
                sb.Append("\t\t{").Append(entry.Guid).Append("}.Debug|Any CPU.Build.0 = Debug|Any CPU").Append(k_WindowsNewline);
            }

            sb.Append("\tEndGlobalSection").Append(k_WindowsNewline);
            sb.Append("\tGlobalSection(SolutionProperties) = preSolution").Append(k_WindowsNewline);
            sb.Append("\t\tHideSolutionNode = FALSE").Append(k_WindowsNewline);
            sb.Append("\tEndGlobalSection").Append(k_WindowsNewline);
            sb.Append("EndGlobal").Append(k_WindowsNewline);

            return sb.ToString();
        }

        private void SyncFileIfNotChanged(string filename, string newContents)
        {
            if (m_FileIOProvider.Exists(filename))
            {
                var existing = m_FileIOProvider.ReadAllText(filename);
                if (existing == newContents)
                {
                    return;
                }
            }

            m_FileIOProvider.WriteAllText(filename, newContents);
        }
    }
}
