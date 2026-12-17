using System.IO;
using System.Text;

namespace RSCodeEditor
{
    public static class WorkspaceConfigurator
    {
        public static void ConfigureWorkspace(string projectDirectory, string solutionFileName)
        {
            if (string.IsNullOrEmpty(projectDirectory))
                return;

            var vscodeDir = Path.Combine(projectDirectory, ".vscode");
            if (!Directory.Exists(vscodeDir))
            {
                Directory.CreateDirectory(vscodeDir);
            }

            EnsureSettingsFile(vscodeDir, solutionFileName);
            EnsureExtensionsFile(vscodeDir);
            EnsureLaunchFile(vscodeDir);
        }

        private static void EnsureSettingsFile(string vscodeDir, string solutionFileName)
        {
            var settingsPath = Path.Combine(vscodeDir, "settings.json");
            if (File.Exists(settingsPath))
                return;

            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("    \"files.exclude\": {");
            sb.AppendLine("        \"**/.DS_Store\": true,");
            sb.AppendLine("        \"**/.git\": true,");
            sb.AppendLine("        \"**/*.booproj\": true,");
            sb.AppendLine("        \"**/*.pidb\": true,");
            sb.AppendLine("        \"**/*.suo\": true,");
            sb.AppendLine("        \"**/*.user\": true,");
            sb.AppendLine("        \"**/*.userprefs\": true,");
            sb.AppendLine("        \"**/*.unityproj\": true,");
            sb.AppendLine("        \"**/*.dll\": true,");
            sb.AppendLine("        \"**/*.exe\": true,");
            sb.AppendLine("        \"**/*.pdf\": true,");
            sb.AppendLine("        \"**/*.mid\": true,");
            sb.AppendLine("        \"**/*.midi\": true,");
            sb.AppendLine("        \"**/*.wav\": true,");
            sb.AppendLine("        \"**/*.gif\": true,");
            sb.AppendLine("        \"**/*.ico\": true,");
            sb.AppendLine("        \"**/*.jpg\": true,");
            sb.AppendLine("        \"**/*.jpeg\": true,");
            sb.AppendLine("        \"**/*.png\": true,");
            sb.AppendLine("        \"**/*.psd\": true,");
            sb.AppendLine("        \"**/*.tga\": true,");
            sb.AppendLine("        \"**/*.tif\": true,");
            sb.AppendLine("        \"**/*.tiff\": true,");
            sb.AppendLine("        \"**/*.3ds\": true,");
            sb.AppendLine("        \"**/*.3DS\": true,");
            sb.AppendLine("        \"**/*.fbx\": true,");
            sb.AppendLine("        \"**/*.FBX\": true,");
            sb.AppendLine("        \"**/*.lxo\": true,");
            sb.AppendLine("        \"**/*.LXO\": true,");
            sb.AppendLine("        \"**/*.ma\": true,");
            sb.AppendLine("        \"**/*.MA\": true,");
            sb.AppendLine("        \"**/*.obj\": true,");
            sb.AppendLine("        \"**/*.OBJ\": true,");
            sb.AppendLine("        \"**/*.asset\": true,");
            sb.AppendLine("        \"**/*.cubemap\": true,");
            sb.AppendLine("        \"**/*.flare\": true,");
            sb.AppendLine("        \"**/*.mat\": true,");
            sb.AppendLine("        \"**/*.meta\": true,");
            sb.AppendLine("        \"**/*.prefab\": true,");
            sb.AppendLine("        \"**/*.unity\": true,");
            sb.AppendLine("        \"build/\": true,");
            sb.AppendLine("        \"Build/\": true,");
            sb.AppendLine("        \"Library/\": true,");
            sb.AppendLine("        \"library/\": true,");
            sb.AppendLine("        \"obj/\": true,");
            sb.AppendLine("        \"Obj/\": true,");
            sb.AppendLine("        \"ProjectSettings/\": true,");
            sb.AppendLine("        \"UserSettings/\": true,");
            sb.AppendLine("        \"temp/\": true,");
            sb.AppendLine("        \"Temp/\": true,");
            sb.AppendLine("        \"Logs/\": true");
            sb.AppendLine("    },");
            if (!string.IsNullOrEmpty(solutionFileName))
            {
                sb.AppendLine($"    \"dotnet.defaultSolution\": \"{EscapeJsonString(solutionFileName)}\"");
            }
            sb.AppendLine("}");

            File.WriteAllText(settingsPath, sb.ToString(), Encoding.UTF8);
        }

        private static void EnsureExtensionsFile(string vscodeDir)
        {
            var extensionsPath = Path.Combine(vscodeDir, "extensions.json");
            if (File.Exists(extensionsPath))
                return;

            const string content = @"{
    ""recommendations"": [
        ""visualstudiotoolsforunity.vstuc"",
        ""ms-dotnettools.csdevkit"",
        ""ms-dotnettools.csharp"",
        ""ms-dotnettools.vscode-dotnet-runtime""
    ]
}
";
            File.WriteAllText(extensionsPath, content, Encoding.UTF8);
        }

        private static void EnsureLaunchFile(string vscodeDir)
        {
            var launchPath = Path.Combine(vscodeDir, "launch.json");
            if (File.Exists(launchPath))
                return;

            const string content = @"{
    ""version"": ""0.2.0"",
    ""configurations"": [
        {
            ""name"": ""Attach to Unity"",
            ""type"": ""vstuc"",
            ""request"": ""attach""
        }
    ]
}
";
            File.WriteAllText(launchPath, content, Encoding.UTF8);
        }

        private static string EscapeJsonString(string value)
        {
            return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
