// Builds the Windows player that Squench runs (into SquenchBuild/, which is not in version control).
// Called by squench-build.ps1:  Unity -batchmode -quit -executeMethod SquenchBuild.Build
// The player settings it needs (windowed, resizable) are set only for this build and put back afterwards,
// so the project's own settings and its own builds stay as they were.
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class SquenchBuild
{
    const string Output = "SquenchBuild/Fordyland.exe";

    public static void Build()
    {
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/SampleScene.unity" };

        var fullScreenMode = PlayerSettings.fullScreenMode;
        var resizable = PlayerSettings.resizableWindow;
        var runInBackground = PlayerSettings.runInBackground;
        var visibleInBackground = PlayerSettings.visibleInBackground;
        var nativeRes = PlayerSettings.defaultIsNativeResolution;
        var width = PlayerSettings.defaultScreenWidth;
        var height = PlayerSettings.defaultScreenHeight;
#pragma warning disable 618
        var dialog = PlayerSettings.displayResolutionDialog;
#pragma warning restore 618

        bool ok = false;
        try
        {
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
#pragma warning disable 618
            PlayerSettings.displayResolutionDialog = ResolutionDialogSetting.Disabled;
#pragma warning restore 618

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            ok = report.summary.result == BuildResult.Succeeded;
            if (ok)
            {
                // The game writes debug pictures to Application.dataPath + "/Debug/Errors" while it builds its shapes
                // (DebugImage.saveTexture). In the editor that is Assets/Debug/Errors; in a player the folder is
                // missing, the write throws, and the path's set-up stops half way (the player then falls through it).
                // Give the player that folder, as the editor has it.
                string errors = "SquenchBuild/Fordyland_Data/Debug/Errors";
                System.IO.Directory.CreateDirectory(errors);
                foreach (var f in System.IO.Directory.GetFiles("Assets/Debug/Errors", "*.jpg"))
                    System.IO.File.Copy(f, System.IO.Path.Combine(errors, System.IO.Path.GetFileName(f)), true);
            }
            Debug.Log("Squench build: " + report.summary.result + ", " + report.summary.totalErrors + " errors");
        }
        catch (Exception e)
        {
            Debug.LogError("Squench build failed: " + e);
        }
        finally
        {
            PlayerSettings.fullScreenMode = fullScreenMode;
            PlayerSettings.resizableWindow = resizable;
            PlayerSettings.runInBackground = runInBackground;
            PlayerSettings.visibleInBackground = visibleInBackground;
            PlayerSettings.defaultIsNativeResolution = nativeRes;
            PlayerSettings.defaultScreenWidth = width;
            PlayerSettings.defaultScreenHeight = height;
#pragma warning disable 618
            PlayerSettings.displayResolutionDialog = dialog;
#pragma warning restore 618
            AssetDatabase.SaveAssets();
        }
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
