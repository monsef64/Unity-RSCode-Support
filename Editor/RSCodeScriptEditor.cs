using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Unity.CodeEditor;
using UnityEditor;
using UnityEngine;

namespace RSCodeEditor
{
    [InitializeOnLoad]
    public class RSCodeScriptEditor : IExternalCodeEditor
    {
        private const string DefaultArgument = "\"$(ProjectPath)\" -g \"$(File)\":$(Line):$(Column)";
        private const string ArgumentsPrefKey = "rscode_arguments";
        private const string AutoConfigureWorkspacePrefKey = "rscode_auto_configure_workspace";

        private readonly IDiscovery m_Discoverability;
        private readonly IGenerator m_ProjectGeneration;

        private static readonly GUIContent k_ResetArgumentsContent = new GUIContent(
            "Reset argument",
            "Reset RSCode launch arguments to the default value.");

        private string Arguments
        {
            get => EditorPrefs.GetString(ArgumentsPrefKey, DefaultArgument);
            set => EditorPrefs.SetString(ArgumentsPrefKey, value);
        }

        private bool AutoConfigureWorkspace
        {
            get => EditorPrefs.GetBool(AutoConfigureWorkspacePrefKey, true);
            set => EditorPrefs.SetBool(AutoConfigureWorkspacePrefKey, value);
        }

        public CodeEditor.Installation[] Installations => m_Discoverability.PathCallback();

        static RSCodeScriptEditor()
        {
            var editor = new RSCodeScriptEditor(new RSCodeDiscovery(), new ProjectGeneration());
            CodeEditor.Register(editor);

            if (IsRSCodeSelected())
            {
                editor.CreateIfDoesntExist();
            }
        }

        public RSCodeScriptEditor(IDiscovery discovery, IGenerator projectGeneration)
        {
            m_Discoverability = discovery;
            m_ProjectGeneration = projectGeneration;
        }

        private static bool IsRSCodeSelected()
        {
            var currentPath = CodeEditor.CurrentEditorInstallation;
            return RSCodeDiscovery.IsRSCodeInstallation(currentPath);
        }

        public void CreateIfDoesntExist()
        {
            if (!m_ProjectGeneration.SolutionExists())
            {
                m_ProjectGeneration.Sync();
            }

            if (AutoConfigureWorkspace)
            {
                WorkspaceConfigurator.ConfigureWorkspace(
                    m_ProjectGeneration.ProjectDirectory,
                    Path.GetFileName(m_ProjectGeneration.SolutionFile()));
            }
        }

        public bool TryGetInstallationForPath(string editorPath, out CodeEditor.Installation installation)
        {
            if (RSCodeDiscovery.IsRSCodeInstallation(editorPath))
            {
                installation = new CodeEditor.Installation
                {
                    Name = RSCodeDiscovery.GetEditorName(editorPath),
                    Path = editorPath
                };
                return true;
            }

            installation = default;
            return false;
        }

        public void Initialize(string editorInstallationPath)
        {
        }

        public void OnGUI()
        {
            Arguments = EditorGUILayout.TextField("External Script Editor Args", Arguments);
            if (GUILayout.Button(k_ResetArgumentsContent, GUILayout.Width(120)))
            {
                Arguments = DefaultArgument;
            }

            EditorGUILayout.Space();

            EditorGUILayout.LabelField("Generate .csproj files for:");
            EditorGUI.indentLevel++;
            SettingsButton(ProjectGenerationFlag.Embedded, "Embedded packages", "");
            SettingsButton(ProjectGenerationFlag.Local, "Local packages", "");
            SettingsButton(ProjectGenerationFlag.Registry, "Registry packages", "");
            SettingsButton(ProjectGenerationFlag.Git, "Git packages", "");
            SettingsButton(ProjectGenerationFlag.BuiltIn, "Built-in packages", "");
            SettingsButton(ProjectGenerationFlag.LocalTarBall, "Local tarball", "");
            SettingsButton(ProjectGenerationFlag.Unknown, "Packages from unknown sources", "");
            SettingsButton(ProjectGenerationFlag.PlayerAssemblies, "Player projects", "For each player project generate an additional csproj with the name 'project-player.csproj'");
            EditorGUI.indentLevel--;

            EditorGUILayout.Space();

            AutoConfigureWorkspace = EditorGUILayout.Toggle(
                new GUIContent(
                    "Auto-configure .vscode workspace",
                    "Automatically create .vscode/settings.json, extensions.json, and launch.json if they do not exist."),
                AutoConfigureWorkspace);

            EditorGUILayout.Space();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Regenerate project files"))
                {
                    m_ProjectGeneration.Sync();
                }

                if (GUILayout.Button("Configure .vscode workspace"))
                {
                    WorkspaceConfigurator.ConfigureWorkspace(
                        m_ProjectGeneration.ProjectDirectory,
                        Path.GetFileName(m_ProjectGeneration.SolutionFile()));
                }
            }
        }

        private void SettingsButton(ProjectGenerationFlag preference, string guiMessage, string toolTip)
        {
            var prevValue = m_ProjectGeneration.AssemblyNameProvider.ProjectGenerationFlag.HasFlag(preference);
            var newValue = EditorGUILayout.Toggle(new GUIContent(guiMessage, toolTip), prevValue);
            if (newValue != prevValue)
            {
                m_ProjectGeneration.AssemblyNameProvider.ToggleProjectGeneration(preference);
            }
        }

        public void SyncIfNeeded(
            string[] addedFiles,
            string[] deletedFiles,
            string[] movedFiles,
            string[] movedFromFiles,
            string[] importedFiles)
        {
            m_ProjectGeneration.SyncIfNeeded(addedFiles, deletedFiles, movedFiles, movedFromFiles, importedFiles);
        }

        public void SyncAll()
        {
            AssetDatabase.Refresh();
            m_ProjectGeneration.Sync();
        }

        public bool OpenProject(string filePath = "", int line = -1, int column = -1)
        {
            CreateIfDoesntExist();

            var application = CodeEditor.CurrentEditorInstallation;
            if (string.IsNullOrEmpty(application))
                return false;

            var arguments = BuildArguments(filePath, line, column);

            var process = new Process();
            if (Application.platform == RuntimePlatform.OSXEditor &&
                application.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            {
                var bundledBinary = Path.Combine(application, "Contents", "MacOS", "rscode");
                if (File.Exists(bundledBinary))
                {
                    process.StartInfo.FileName = bundledBinary;
                    process.StartInfo.Arguments = arguments;
                }
                else
                {
                    process.StartInfo.FileName = "open";
                    process.StartInfo.Arguments = $"-n \"{application}\" --args {arguments}";
                }
            }
            else
            {
                process.StartInfo.FileName = application;
                process.StartInfo.Arguments = arguments;
            }

            process.StartInfo.UseShellExecute = false;
            process.StartInfo.CreateNoWindow = true;
            process.Start();
            return true;
        }

        private string BuildArguments(string filePath, int line, int column)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return $"\"{m_ProjectGeneration.ProjectDirectory}\"";
            }

            if (line < 0)
            {
                line = 1;
            }

            if (column < 0)
            {
                column = 1;
            }

            var resolvedFile = Path.GetFullPath(filePath);
            var args = Arguments;

            if (string.IsNullOrWhiteSpace(args))
            {
                args = DefaultArgument;
            }

            return args
                .Replace("$(ProjectPath)", m_ProjectGeneration.ProjectDirectory)
                .Replace("$(File)", resolvedFile)
                .Replace("$(Line)", line.ToString())
                .Replace("$(Column)", column.ToString());
        }
    }
}
