using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.CodeEditor;
using UnityEngine;

namespace RSCodeEditor
{
    public interface IDiscovery
    {
        CodeEditor.Installation[] PathCallback();
    }

    public class RSCodeDiscovery : IDiscovery
    {
        private readonly List<CodeEditor.Installation> m_Installations = new List<CodeEditor.Installation>();

        public CodeEditor.Installation[] PathCallback()
        {
            m_Installations.Clear();

            var seenPaths = new HashSet<string>(
                Application.platform == RuntimePlatform.WindowsEditor
                    ? StringComparer.OrdinalIgnoreCase
                    : StringComparer.Ordinal);

            foreach (var candidate in GetCandidatePaths())
            {
                if (string.IsNullOrEmpty(candidate))
                    continue;

                string resolvedPath;
                try
                {
                    resolvedPath = Path.GetFullPath(candidate);
                }
                catch
                {
                    continue;
                }

                if (!InstallationExists(resolvedPath))
                    continue;

                if (!seenPaths.Add(resolvedPath))
                    continue;

                m_Installations.Add(new CodeEditor.Installation
                {
                    Name = GetEditorName(resolvedPath),
                    Path = resolvedPath
                });
            }

            return m_Installations.ToArray();
        }

        public static bool IsRSCodeInstallation(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var fileName = Path.GetFileName(trimmed);
            if (string.IsNullOrEmpty(fileName))
                return false;

            var lower = fileName.ToLowerInvariant();
            return lower == "rscode" ||
                   lower == "rscode.exe" ||
                   lower == "rscode.cmd" ||
                   lower == "rscode.app" ||
                   lower == "rscode-insiders" ||
                   lower == "rscode-insiders.exe" ||
                   lower == "rscode-insiders.cmd" ||
                   lower == "rscode - insiders.app" ||
                   lower.StartsWith("rscode");
        }

        public static string GetEditorName(string path)
        {
            if (string.IsNullOrEmpty(path))
                return "RSCode";

            var lower = path.ToLowerInvariant();
            if (lower.Contains("insiders") || lower.Contains("insider"))
                return "RSCode - Insiders";

            return "RSCode";
        }

        private static bool InstallationExists(string path)
        {
            if (Application.platform == RuntimePlatform.OSXEditor &&
                path.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            {
                return Directory.Exists(path);
            }

            return File.Exists(path);
        }

        private static IEnumerable<string> GetCandidatePaths()
        {
            switch (SystemInfo.operatingSystemFamily)
            {
                case OperatingSystemFamily.Windows:
                    return GetWindowsCandidates();
                case OperatingSystemFamily.MacOSX:
                    return GetMacCandidates();
                case OperatingSystemFamily.Linux:
                    return GetLinuxCandidates();
                default:
                    return Enumerable.Empty<string>();
            }
        }

        private static IEnumerable<string> GetWindowsCandidates()
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            var candidates = new List<string>();

            // User Setup (default installer location: {userpf}\RSCode\rscode.exe)
            if (!string.IsNullOrEmpty(localAppData))
            {
                candidates.Add(Path.Combine(localAppData, "Programs", "RSCode", "rscode.exe"));
                candidates.Add(Path.Combine(localAppData, "Programs", "RSCode - Insiders", "rscode-insiders.exe"));
                candidates.Add(Path.Combine(localAppData, "Programs", "RSCode - Insiders", "rscode.exe"));
            }

            // System-wide installs
            if (!string.IsNullOrEmpty(programFiles))
            {
                candidates.Add(Path.Combine(programFiles, "RSCode", "rscode.exe"));
                candidates.Add(Path.Combine(programFiles, "RSCode - Insiders", "rscode-insiders.exe"));
            }

            if (!string.IsNullOrEmpty(programFilesX86))
            {
                candidates.Add(Path.Combine(programFilesX86, "RSCode", "rscode.exe"));
            }

            // Scoop installation
            if (!string.IsNullOrEmpty(userProfile))
            {
                candidates.Add(Path.Combine(userProfile, "scoop", "apps", "rscode", "current", "rscode.exe"));
                candidates.Add(Path.Combine(userProfile, "scoop", "shims", "rscode.exe"));
            }

            // Search PATH for rscode.exe / rscode.cmd / rscode-insiders.exe
            candidates.AddRange(FindInPath(new[] { "rscode.exe", "rscode-insiders.exe", "rscode.cmd" }));

            return candidates;
        }

        private static IEnumerable<string> GetMacCandidates()
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            var candidates = new List<string>
            {
                "/Applications/RSCode.app",
                "/Applications/RSCode - Insiders.app",
            };

            if (!string.IsNullOrEmpty(home))
            {
                candidates.Add(Path.Combine(home, "Applications", "RSCode.app"));
                candidates.Add(Path.Combine(home, "Applications", "RSCode - Insiders.app"));
            }

            candidates.AddRange(FindInPath(new[] { "rscode", "rscode-insiders" }));

            return candidates;
        }

        private static IEnumerable<string> GetLinuxCandidates()
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            var candidates = new List<string>
            {
                "/usr/bin/rscode",
                "/usr/local/bin/rscode",
                "/usr/share/rscode/rscode",
                "/opt/rscode/rscode",
                "/snap/bin/rscode",
                "/usr/bin/rscode-insiders",
                "/usr/local/bin/rscode-insiders",
                "/snap/bin/rscode-insiders",
            };

            if (!string.IsNullOrEmpty(home))
            {
                candidates.Add(Path.Combine(home, ".local", "bin", "rscode"));
                candidates.Add(Path.Combine(home, ".local", "bin", "rscode-insiders"));
            }

            candidates.AddRange(FindInPath(new[] { "rscode", "rscode-insiders" }));

            return candidates;
        }

        private static IEnumerable<string> FindInPath(string[] executableNames)
        {
            var pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrEmpty(pathEnv))
                yield break;

            var dirs = pathEnv.Split(Path.PathSeparator);
            foreach (var dir in dirs)
            {
                if (string.IsNullOrWhiteSpace(dir))
                    continue;

                foreach (var exe in executableNames)
                {
                    string fullPath;
                    try
                    {
                        fullPath = Path.Combine(dir.Trim(), exe);
                    }
                    catch
                    {
                        continue;
                    }

                    if (File.Exists(fullPath))
                    {
                        yield return fullPath;
                    }
                }
            }
        }
    }
}
