using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Put this file in any folder named "Editor", e.g. Assets/Editor/ItchDeployer.cs
// Configure it in: Edit > Preferences > Itch Deploy  (or Tools > Itch Deploy > Settings...)
public class ItchDeployer : IPostprocessBuildWithReport
{
    private const string prefEnabled = "ItchDeployer.Enabled";
    private const string prefSkipDev = "ItchDeployer.SkipDevelopmentBuilds";
    private const string prefButlerPath = "ItchDeployer.ButlerPath";
    private const string prefTarget = "ItchDeployer.Target";
    private const string toggleMenu = "Tools/Itch Deploy/Auto-push after build";

    public int callbackOrder => 1000; // run after any other post-build steps

    public void OnPostprocessBuild(BuildReport report)
    {
        if (!EditorPrefs.GetBool(prefEnabled, false))
        {
            return;
        }

        bool isDevBuild = (report.summary.options & BuildOptions.Development) != 0;
        if (isDevBuild && EditorPrefs.GetBool(prefSkipDev, true))
        {
            Debug.Log("[ItchDeployer] Development build, not pushing to itch.io.");
            return;
        }

        // Note: report.summary.result is usually still "Unknown" at this point,
        // so we check that the output exists instead of checking the result.
        Push(report.summary.platform, report.summary.outputPath);
    }

    public static void Push(BuildTarget platform, string outputPath)
    {
        string target = EditorPrefs.GetString(prefTarget, "").Trim();
        if (string.IsNullOrEmpty(target))
        {
            Debug.LogWarning("[ItchDeployer] No itch target set. Open Edit > Preferences > Itch Deploy.");
            return;
        }

        string channel;
        string pushPath;

        switch (platform)
        {
            case BuildTarget.StandaloneWindows:
            case BuildTarget.StandaloneWindows64:
                channel = "windows";
                pushPath = GetBuildFolder(outputPath); // folder with the .exe and _Data
                break;

            case BuildTarget.StandaloneLinux64:
                channel = "linux";
                pushPath = GetBuildFolder(outputPath);
                break;

            case BuildTarget.StandaloneOSX:
                channel = "mac";
                pushPath = outputPath; // the .app bundle
                break;

            case BuildTarget.Android:
                if (!outputPath.EndsWith(".apk"))
                {
                    Debug.LogWarning("[ItchDeployer] itch.io needs an .apk, not an .aab. Untick 'Build App Bundle' in Build Settings.");
                    return;
                }
                channel = "android";
                pushPath = outputPath; // a single file is fine for butler
                break;

            case BuildTarget.WebGL:
                channel = "html5";
                pushPath = outputPath; // WebGL output path is already the folder
                break;

            default:
                Debug.Log($"[ItchDeployer] No itch channel mapped for {platform}, skipping.");
                return;
        }

        if (!File.Exists(pushPath) && !Directory.Exists(pushPath))
        {
            Debug.LogError($"[ItchDeployer] Build output not found: {pushPath}");
            return;
        }

        string version = PlayerSettings.bundleVersion;
        string args = $"push \"{pushPath}\" {target}:{channel}" +
                      $" --userversion \"{version}\"" +
                      " --if-changed" +
                      " --ignore \"*DoNotShip*\"" +               // Burst debug info folder
                      " --ignore \"*DontShipItWithYourGame*\"";   // IL2CPP backup folder

        RunButler(args);
    }

    // Unity may report either the .exe path or the build folder itself,
    // depending on version and how the location was picked. Handle both.
    private static string GetBuildFolder(string outputPath)
    {
        string trimmed = outputPath.TrimEnd('/', '\\');
        return Directory.Exists(trimmed) ? trimmed : Path.GetDirectoryName(trimmed);
    }

    private static void RunButler(string args)
    {
        string butler = EditorPrefs.GetString(prefButlerPath, "butler");

        var startInfo = new ProcessStartInfo(butler, args)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };

        process.OutputDataReceived += (sender, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data)) Debug.Log("[butler] " + e.Data);
        };
        process.ErrorDataReceived += (sender, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data)) Debug.Log("[butler] " + e.Data);
        };
        process.Exited += (sender, e) =>
        {
            if (process.ExitCode == 0)
            {
                Debug.Log("[ItchDeployer] Push finished. itch.io will process the build in a minute or two.");
            }
            else
            {
                Debug.LogError($"[ItchDeployer] butler failed with exit code {process.ExitCode}. See the [butler] lines above.");
            }
        };

        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Debug.LogError($"[ItchDeployer] Could not start '{butler}'. Set the full path to butler in Edit > Preferences > Itch Deploy.");
            return;
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        Debug.Log($"[ItchDeployer] Running: butler {args}");
    }

    // ---------- Menu items ----------

    [MenuItem(toggleMenu)]
    private static void ToggleAutoPush()
    {
        EditorPrefs.SetBool(prefEnabled, !EditorPrefs.GetBool(prefEnabled, false));
    }

    [MenuItem(toggleMenu, true)]
    private static bool ToggleAutoPushValidate()
    {
        Menu.SetChecked(toggleMenu, EditorPrefs.GetBool(prefEnabled, false));
        return true;
    }

    [MenuItem("Tools/Itch Deploy/Push last build now")]
    private static void PushLastBuild()
    {
        BuildTarget platform = EditorUserBuildSettings.activeBuildTarget;
        string lastPath = EditorUserBuildSettings.GetBuildLocation(platform);
        if (string.IsNullOrEmpty(lastPath))
        {
            Debug.LogWarning($"[ItchDeployer] No previous build location found for {platform}.");
            return;
        }
        Push(platform, lastPath);
    }

    [MenuItem("Tools/Itch Deploy/Settings...")]
    private static void OpenSettings()
    {
        SettingsService.OpenUserPreferences("Preferences/Itch Deploy");
    }

    // ---------- Preferences page ----------

    [SettingsProvider]
    public static SettingsProvider CreateSettingsProvider()
    {
        return new SettingsProvider("Preferences/Itch Deploy", SettingsScope.User)
        {
            guiHandler = searchContext =>
            {
                EditorGUILayout.LabelField(
                    "Pushes each build to itch.io with butler. Channel is picked from the build platform " +
                    "(windows, linux, mac, android, html5).",
                    EditorStyles.wordWrappedLabel);
                EditorGUILayout.Space();

                EditorPrefs.SetBool(prefEnabled,
                    EditorGUILayout.Toggle("Auto-push after build", EditorPrefs.GetBool(prefEnabled, false)));
                EditorPrefs.SetBool(prefSkipDev,
                    EditorGUILayout.Toggle("Skip development builds", EditorPrefs.GetBool(prefSkipDev, true)));
                EditorPrefs.SetString(prefTarget,
                    EditorGUILayout.TextField("Target (user/game)", EditorPrefs.GetString(prefTarget, "")));
                EditorPrefs.SetString(prefButlerPath,
                    EditorGUILayout.TextField("butler path", EditorPrefs.GetString(prefButlerPath, "butler")));
            }
        };
    }
}