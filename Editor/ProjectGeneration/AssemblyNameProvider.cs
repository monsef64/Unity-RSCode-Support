using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.PackageManager;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RSCodeEditor
{
    public interface IAssemblyNameProvider
    {
        string[] ProjectSupportedExtensions { get; }
        string ProjectGenerationRootNamespace { get; }
        ProjectGenerationFlag ProjectGenerationFlag { get; }

        string GetAssemblyNameFromScriptPath(string path);
        string GetProjectName(string name, string[] defines);
        bool IsInternalizedPackagePath(string path);
        IEnumerable<Assembly> GetAssemblies(Func<string, bool> shouldFileBePartOfSolution);
        IEnumerable<string> GetAllAssetPaths();
        PackageInfo FindForAssetPath(string assetPath);
        ResponseFileData ParseResponseFile(string responseFilePath, string projectDirectory, string[] systemReferenceDirectories);
        IEnumerable<string> GetRoslynAnalyzerPaths();
        void ToggleProjectGeneration(ProjectGenerationFlag preference);
        void ResetPackageInfoCache();
    }

    public class AssemblyNameProvider : IAssemblyNameProvider
    {
        private const string ProjectGenerationFlagPrefKey = "unity_rscode_project_generation_flag";

        private readonly Dictionary<string, PackageInfo> m_PackageInfoCache = new Dictionary<string, PackageInfo>();

        private ProjectGenerationFlag m_ProjectGenerationFlag = (ProjectGenerationFlag)EditorPrefs.GetInt(
            ProjectGenerationFlagPrefKey,
            (int)(ProjectGenerationFlag.Embedded | ProjectGenerationFlag.Local));

        public string[] ProjectSupportedExtensions => EditorSettings.projectGenerationUserExtensions;

        public string ProjectGenerationRootNamespace => EditorSettings.projectGenerationRootNamespace;

        public ProjectGenerationFlag ProjectGenerationFlag
        {
            get => m_ProjectGenerationFlag;
            private set
            {
                EditorPrefs.SetInt(ProjectGenerationFlagPrefKey, (int)value);
                m_ProjectGenerationFlag = value;
            }
        }

        public string GetAssemblyNameFromScriptPath(string path)
        {
            return CompilationPipeline.GetAssemblyNameFromScriptPath(path);
        }

        public string GetProjectName(string name, string[] defines)
        {
            if (m_ProjectGenerationFlag.HasFlag(ProjectGenerationFlag.PlayerAssemblies) &&
                !defines.Contains("UNITY_EDITOR"))
            {
                return name + ".Player";
            }

            return name;
        }

        public IEnumerable<Assembly> GetAssemblies(Func<string, bool> shouldFileBePartOfSolution)
        {
            IEnumerable<Assembly> assemblies = GetAssembliesByType(AssembliesType.Editor, shouldFileBePartOfSolution);

            if (!m_ProjectGenerationFlag.HasFlag(ProjectGenerationFlag.PlayerAssemblies))
            {
                return assemblies;
            }

            var playerAssemblies = GetAssembliesByType(AssembliesType.Player, shouldFileBePartOfSolution);
            return assemblies.Concat(playerAssemblies);
        }

        private static IEnumerable<Assembly> GetAssembliesByType(
            AssembliesType type,
            Func<string, bool> shouldFileBePartOfSolution)
        {
            foreach (var assembly in CompilationPipeline.GetAssemblies(type))
            {
                if (assembly.sourceFiles.Any(shouldFileBePartOfSolution))
                {
                    yield return new Assembly(
                        assembly.name,
                        assembly.outputPath,
                        assembly.sourceFiles,
                        assembly.defines,
                        assembly.assemblyReferences,
                        assembly.compiledAssemblyReferences,
                        assembly.flags,
                        assembly.compilerOptions,
                        assembly.rootNamespace);
                }
            }
        }

        public IEnumerable<string> GetAllAssetPaths()
        {
            return AssetDatabase.GetAllAssetPaths();
        }

        private static string ResolvePotentialParentPackageAssetPath(string assetPath)
        {
            const string packagesPrefix = "packages/";
            if (!assetPath.StartsWith(packagesPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var followupSeparator = assetPath.IndexOf('/', packagesPrefix.Length);
            if (followupSeparator == -1)
            {
                return assetPath.ToLowerInvariant();
            }

            return assetPath.Substring(0, followupSeparator).ToLowerInvariant();
        }

        public PackageInfo FindForAssetPath(string assetPath)
        {
            var parentPackageAssetPath = ResolvePotentialParentPackageAssetPath(assetPath);
            if (parentPackageAssetPath == null)
            {
                return null;
            }

            if (m_PackageInfoCache.TryGetValue(parentPackageAssetPath, out var cachedPackageInfo))
            {
                return cachedPackageInfo;
            }

            var result = PackageInfo.FindForAssetPath(parentPackageAssetPath);
            m_PackageInfoCache[parentPackageAssetPath] = result;
            return result;
        }

        public bool IsInternalizedPackagePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var packageInfo = FindForAssetPath(path);
            if (packageInfo == null)
            {
                return false;
            }

            var packageSource = packageInfo.source;
            switch (packageSource)
            {
                case PackageSource.Embedded:
                    return !m_ProjectGenerationFlag.HasFlag(ProjectGenerationFlag.Embedded);
                case PackageSource.Registry:
                    return !m_ProjectGenerationFlag.HasFlag(ProjectGenerationFlag.Registry);
                case PackageSource.BuiltIn:
                    return !m_ProjectGenerationFlag.HasFlag(ProjectGenerationFlag.BuiltIn);
                case PackageSource.Unknown:
                    return !m_ProjectGenerationFlag.HasFlag(ProjectGenerationFlag.Unknown);
                case PackageSource.Local:
                    return !m_ProjectGenerationFlag.HasFlag(ProjectGenerationFlag.Local);
                case PackageSource.Git:
                    return !m_ProjectGenerationFlag.HasFlag(ProjectGenerationFlag.Git);
                case PackageSource.LocalTarball:
                    return !m_ProjectGenerationFlag.HasFlag(ProjectGenerationFlag.LocalTarBall);
                default:
                    return false;
            }
        }

        public ResponseFileData ParseResponseFile(
            string responseFilePath,
            string projectDirectory,
            string[] systemReferenceDirectories)
        {
            return CompilationPipeline.ParseResponseFile(
                responseFilePath,
                projectDirectory,
                systemReferenceDirectories);
        }

        public IEnumerable<string> GetRoslynAnalyzerPaths()
        {
            return PluginImporter.GetAllImporters()
                .Where(i => !i.isNativePlugin && AssetDatabase.GetLabels(i).Contains("RoslynAnalyzer"))
                .Select(i => i.assetPath);
        }

        public void ToggleProjectGeneration(ProjectGenerationFlag preference)
        {
            if (m_ProjectGenerationFlag.HasFlag(preference))
            {
                ProjectGenerationFlag ^= preference;
            }
            else
            {
                ProjectGenerationFlag |= preference;
            }
        }

        public void ResetPackageInfoCache()
        {
            m_PackageInfoCache.Clear();
        }
    }
}
