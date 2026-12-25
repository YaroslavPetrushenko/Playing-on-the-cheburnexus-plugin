using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Сборка Windows-билда: меню Nox -> Собрать Windows-билд
public static class BuildTools
{
    [MenuItem("Nox/Собрать Windows-билд")]
    public static void BuildWindows()
    {
        string dir = "Build/Windows";
        Directory.CreateDirectory(dir);

        var scenes = new System.Collections.Generic.List<string>();
        foreach (var s in EditorBuildSettings.scenes)
            if (s.enabled) scenes.Add(s.path);

        var options = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = dir + "/NoxLastDelivery.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;
        string result = "result=" + summary.result + " errors=" + summary.totalErrors + " warnings=" + summary.totalWarnings +
                        " size=" + summary.totalSize + " time=" + summary.totalTime;
        File.WriteAllText("Build/build_result.txt", result + "\nscenes=" + string.Join(",", scenes));
        Debug.Log("[BuildTools] " + result);
    }
}
