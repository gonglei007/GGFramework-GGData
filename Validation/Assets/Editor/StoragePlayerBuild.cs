using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

public static class StoragePlayerBuild
{
    public static void Run()
    {
        const string scenePath = "Assets/Smoke.unity";
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (!EditorSceneManager.SaveScene(scene, scenePath)) throw new IOException("Scene save failed");
        var exe = Path.GetFullPath("Build/Storage.exe");
        var report = BuildPipeline.BuildPlayer(new[] { scenePath }, exe, BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Storage build failed");

        Directory.CreateDirectory("Logs");
        var result = Path.GetFullPath("Logs/storage.txt");
        var log = Path.GetFullPath("Logs/storage-player.log");
        var args = $"-batchmode -nographics -logFile \"{log}\" --storage-result \"{result}\"";
        using var child = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true });
        if (!child.WaitForExit(120000))
        {
            child.Kill();
            throw new TimeoutException("Storage player timed out");
        }
        if (child.ExitCode != 0 || !File.Exists(result)) throw new Exception("Storage player failed. See Logs/storage-player.log");
    }
}
