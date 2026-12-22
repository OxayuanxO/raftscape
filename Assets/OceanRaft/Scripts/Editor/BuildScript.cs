using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OceanRaft.EditorTools
{
    /// 打包 Windows 版。命令列：
    /// Unity.exe -batchmode -quit -projectPath <專案> -executeMethod OceanRaft.EditorTools.BuildScript.BuildWindows -logFile build.log
    /// 可加 -orRebuildScene 先重建場景；-orOut <資料夾> 指定輸出位置（預設 Build/OceanRaft）。
    public static class BuildScript
    {
        const string Scene = ProjectSetup.Root + "/Scenes/OceanRaft.unity";
        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        public static bool HasIl2cpp => Directory.Exists(EditorApplication.applicationContentsPath + "/PlaybackEngines/windowsstandalonesupport/Variations") && Directory.GetDirectories(EditorApplication.applicationContentsPath + "/PlaybackEngines/windowsstandalonesupport/Variations", "win64*nondevelopment_il2cpp").Length > 0;

        [MenuItem("OceanRaft/9 打包 Windows 版")]
        public static void BuildWindows()
        {
            int code = 1;
            try
            {
                if (Environment.GetCommandLineArgs().Contains("-orRebuildScene")) SceneBuilder.Build();
                bool il = HasIl2cpp; PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, il ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x); Debug.Log("[OceanRaft] 腳本後端：" + (il ? "IL2CPP" : "Mono（這份 Unity 沒有安裝 Windows IL2CPP 模組）"));
                string dir = Path.GetFullPath(Arg("-orOut") ?? "Build/OceanRaft"), exe = dir + "/OceanRaft.exe"; Directory.CreateDirectory(dir);
                var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = exe, target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.CompressWithLz4HC });
                var s = rep.summary; Debug.Log($"[OceanRaft] 打包結果 {s.result} 錯誤 {s.totalErrors} 大小 {s.totalSize / 1048576} MB 時間 {s.totalTime.TotalMinutes:F1} 分鐘");
                if (s.result == BuildResult.Succeeded)
                {
                    foreach (var d in Directory.GetDirectories(dir)) if (d.EndsWith("DoNotShip") || d.EndsWith("ButDontShipItWithYourGame")) Directory.Delete(d, true); // 只給除錯用，不隨遊戲發布
                    foreach (var f in new[] { "README.md", "ASSETS_LICENSE.md" }) if (File.Exists(f)) File.Copy(f, dir + "/" + f, true);
                    Zip(dir); code = 0;
                }
            }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        static void Zip(string dir) { string z = Path.Combine(Path.GetDirectoryName(dir), "OceanRaft.zip"); if (File.Exists(z)) File.Delete(z); ZipFile.CreateFromDirectory(dir, z, System.IO.Compression.CompressionLevel.Optimal, true); Debug.Log($"[OceanRaft] 已壓縮 {z} {new FileInfo(z).Length / 1048576} MB"); }
    }
}
