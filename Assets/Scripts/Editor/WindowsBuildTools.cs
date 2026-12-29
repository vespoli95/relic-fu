#if UNITY_EDITOR
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.EngineDiagnostics;
using UnityEngine;

namespace RelicRumble.EditorTools
{
    /// <summary>
    /// Editor menu items and CLI entry points to configure and build Relic Rumble for Windows x64.
    /// </summary>
    public static class WindowsBuildTools
    {
        private const string ArenaScenePath = "Assets/Scenes/Arena.unity";
        private const string DefaultExeRelativePath = "Builds/Windows/RelicRumble.exe";
        private const string DefaultExeName = "RelicRumble";

        private static readonly string[] RequiredRuntimeShaders =
        {
            "Standard",
            "Sprites/Default",
            "Unlit/Color",
            "Legacy Shaders/Diffuse"
        };

        [MenuItem("Tools/RelicRumble/Configure Windows Settings")]
        public static void ConfigureWindowsSettingsMenu()
        {
            ConfigureWindowsPlayerSettings();
            UnityEngine.Debug.Log("[RelicRumble] Windows PlayerSettings, build scenes, and runtime shaders configured.");
        }

        [MenuItem("Tools/RelicRumble/Build Windows x64 (.exe)")]
        public static void BuildWindowsMenu()
        {
            if (BuildWindowsInternal(GetDefaultOutputPath(), out string exePath))
            {
                EditorUtility.RevealInFinder(exePath);
            }
        }

        [MenuItem("Tools/RelicRumble/Build and Run Windows x64")]
        public static void BuildAndRunWindowsMenu()
        {
            if (BuildWindowsInternal(GetDefaultOutputPath(), out string exePath) && File.Exists(exePath))
            {
                var startInfo = new ProcessStartInfo(exePath)
                {
                    WorkingDirectory = Path.GetDirectoryName(exePath),
                    UseShellExecute = true
                };
                Process.Start(startInfo);
            }
        }

        /// <summary>
        /// Batchmode CLI entry point invoked by setup-windows.ps1 and GameCI (unity-builder).
        /// Supports optional -outputPath, -customBuildPath, -customBuildName/-buildName, and -buildVersion.
        /// </summary>
        public static void BuildWindowsFromCli()
        {
            try
            {
                string buildVersion = GetCliArgValue("-buildVersion", "--buildVersion");
                if (!string.IsNullOrWhiteSpace(buildVersion))
                {
                    PlayerSettings.bundleVersion = buildVersion.Trim().Trim('"');
                }

                string outputPath = ResolveCliOutputPath();
                UnityEngine.Debug.Log($"[RelicRumble] CLI target output path: {outputPath}");

                bool ok = BuildWindowsInternal(outputPath, out _);
                if (!ok)
                {
                    EditorApplication.Exit(1);
                }
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        public static void ConfigureWindowsPlayerSettings()
        {
            PlayerSettings.companyName = "RelicRumble";
            PlayerSettings.productName = "Relic Rumble";
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.allowFullscreenSwitch = true;
            AppIcon.Apply();

            // Unity collects crash and error reports from players. The choice is kept in Library/, which GitHub doesn't
            // have, so every build sets it here. The privacy page has to say the same.
            EngineDiagnosticsSettings.enabled = true;
            UnityEngine.Debug.Log($"[RelicRumble] Unity diagnostics: {(EngineDiagnosticsSettings.enabled ? "on" : "off")}");

            EnsureArenaSceneInBuildSettings();
            EnsureRuntimeShadersIncluded();
            AssetDatabase.SaveAssets();
        }

        private static bool BuildWindowsInternal(string outputPath, out string resolvedExePath)
        {
            ConfigureWindowsPlayerSettings();

            resolvedExePath = Path.GetFullPath(outputPath);
            string outputDir = Path.GetDirectoryName(resolvedExePath);
            if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            string[] scenes = GetEnabledScenePaths();
            if (scenes.Length == 0)
            {
                UnityEngine.Debug.LogError("[RelicRumble] No enabled scenes found in EditorBuildSettings.");
                return false;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = resolvedExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                UnityEngine.Debug.LogError($"[RelicRumble] Windows x64 build failed: {report.summary.result} ({report.summary.totalErrors} error(s)).");
                return false;
            }

            UnityEngine.Debug.Log($"[RelicRumble] Windows x64 build succeeded: {resolvedExePath} ({report.summary.totalSize / (1024f * 1024f):0.0} MB)");
            return true;
        }

        private static void EnsureArenaSceneInBuildSettings()
        {
            if (!File.Exists(ArenaScenePath)) return;

            var existing = EditorBuildSettings.scenes;
            var updated = new List<EditorBuildSettingsScene>(existing != null ? existing.Length + 1 : 1);
            bool found = false;

            if (existing != null)
            {
                for (int i = 0; i < existing.Length; i++)
                {
                    var scene = existing[i];
                    if (scene == null) continue;
                    if (string.Equals(scene.path, ArenaScenePath, System.StringComparison.OrdinalIgnoreCase))
                    {
                        scene.enabled = true;
                        found = true;
                    }
                    updated.Add(scene);
                }
            }

            if (!found)
            {
                updated.Insert(0, new EditorBuildSettingsScene(ArenaScenePath, true));
            }

            EditorBuildSettings.scenes = updated.ToArray();
        }

        private static void EnsureRuntimeShadersIncluded()
        {
            Object[] graphicsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphicsAssets == null || graphicsAssets.Length == 0 || graphicsAssets[0] == null)
            {
                UnityEngine.Debug.LogWarning("[RelicRumble] Could not load ProjectSettings/GraphicsSettings.asset to register AlwaysIncludedShaders.");
                return;
            }

            var serialized = new SerializedObject(graphicsAssets[0]);
            SerializedProperty alwaysIncluded = serialized.FindProperty("m_AlwaysIncludedShaders");
            if (alwaysIncluded == null || !alwaysIncluded.isArray)
            {
                UnityEngine.Debug.LogWarning("[RelicRumble] m_AlwaysIncludedShaders property not found in GraphicsSettings.asset.");
                return;
            }

            bool modified = false;
            for (int i = 0; i < RequiredRuntimeShaders.Length; i++)
            {
                Shader shader = Shader.Find(RequiredRuntimeShaders[i]);
                if (shader == null) continue;

                bool alreadyPresent = false;
                for (int j = 0; j < alwaysIncluded.arraySize; j++)
                {
                    if (alwaysIncluded.GetArrayElementAtIndex(j).objectReferenceValue == shader)
                    {
                        alreadyPresent = true;
                        break;
                    }
                }

                if (!alreadyPresent)
                {
                    int insertIndex = alwaysIncluded.arraySize;
                    alwaysIncluded.InsertArrayElementAtIndex(insertIndex);
                    alwaysIncluded.GetArrayElementAtIndex(insertIndex).objectReferenceValue = shader;
                    modified = true;
                }
            }

            if (modified)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static string[] GetEnabledScenePaths()
        {
            var list = new List<string>();
            var scenes = EditorBuildSettings.scenes;
            if (scenes != null)
            {
                for (int i = 0; i < scenes.Length; i++)
                {
                    if (scenes[i] != null && scenes[i].enabled && !string.IsNullOrEmpty(scenes[i].path))
                    {
                        list.Add(scenes[i].path);
                    }
                }
            }
            return list.ToArray();
        }

        private static string GetDefaultOutputPath()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.Combine(projectRoot, DefaultExeRelativePath);
        }

        private static string ResolveCliOutputPath()
        {
            string candidate = GetCliArgValue("-outputPath", "--outputPath");
            if (string.IsNullOrWhiteSpace(candidate))
            {
                candidate = GetCliArgValue("-customBuildPath", "--customBuildPath");
            }

            if (string.IsNullOrWhiteSpace(candidate))
            {
                return GetDefaultOutputPath();
            }

            candidate = candidate.Trim().Trim('"');
            if (string.IsNullOrEmpty(candidate))
            {
                return GetDefaultOutputPath();
            }

            if (candidate.EndsWith(".exe", System.StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }

            string buildName = GetCliArgValue("-customBuildName", "--customBuildName", "-buildName", "--buildName");
            string sanitizedBuildName = string.IsNullOrWhiteSpace(buildName)
                ? DefaultExeName
                : buildName.Trim().Trim('"');
            if (sanitizedBuildName.EndsWith(".exe", System.StringComparison.OrdinalIgnoreCase))
            {
                sanitizedBuildName = sanitizedBuildName.Substring(0, sanitizedBuildName.Length - 4);
            }
            if (string.IsNullOrEmpty(sanitizedBuildName))
            {
                sanitizedBuildName = DefaultExeName;
            }

            bool endsWithSeparator = candidate.EndsWith("/") || candidate.EndsWith("\\");
            string trimmedEnd = candidate.TrimEnd('/', '\\');
            string trailingSegment = Path.GetFileName(trimmedEnd);
            bool isDirectory = endsWithSeparator
                || Directory.Exists(candidate)
                || string.Equals(trailingSegment, "StandaloneWindows64", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(trailingSegment, "Windows", System.StringComparison.OrdinalIgnoreCase);

            if (isDirectory)
            {
                return Path.Combine(trimmedEnd, sanitizedBuildName + ".exe");
            }

            return candidate + ".exe";
        }

        private static string GetCliArgValue(params string[] argNames)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                for (int j = 0; j < argNames.Length; j++)
                {
                    if (string.Equals(args[i], argNames[j], System.StringComparison.OrdinalIgnoreCase))
                    {
                        return args[i + 1];
                    }
                }
            }
            return null;
        }
    }
}
#endif
