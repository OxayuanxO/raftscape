using System.IO;
using UnityEditor;
using UnityEngine;

namespace OceanRaft.EditorTools
{
    /// 開發用：重建場景並執行一份截圖計畫（Tools/plans/*.json）。
    public static class DevRun
    {
        public static string WaterDebug()
        {
            for (int i = 0; i < 150; i++) EditorApplication.Step(); EditorApplication.isPaused = false; var w = Object.FindFirstObjectByType<UnityEngine.Rendering.HighDefinition.WaterSurface>(); var foam = w.GetFoamBuffer(out var area); var hd = UnityEngine.Rendering.RenderPipelineManager.currentPipeline; const System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public; object ws = null; foreach (var f in hd.GetType().GetFields(bf)) if (f.FieldType.Name.Contains("WaterSystem")) ws = f.GetValue(hd); string s = $"t={Time.time} foam={(foam ? foam.name : "null")}";
            foreach (var n in new[] { "m_NumActiveWaterDecals", "m_ActiveFoam", "m_ActiveMask", "m_EnableDecalWorkflow", "m_MaxInjectedFoamIntensity" }) s += $" {n}={ws.GetType().GetField(n, bf)?.GetValue(ws)}"; var at = ws.GetType().GetField("m_DecalAtlas", bf).GetValue(ws); var tex = (RenderTexture)(UnityEngine.Rendering.RTHandle)at.GetType().GetProperty("AtlasTexture", bf).GetValue(at, null); int k = 0;
            foreach (var src in new Texture[] { foam, tex }) { k++; if (!src) continue; var rt = RenderTexture.GetTemporary(512, 512, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); Graphics.Blit(src, rt); var o = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(512, 512, TextureFormat.RGBAFloat, false, true); t.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); t.Apply(); RenderTexture.active = o; Color mx = Color.black; foreach (var c in t.GetPixels()) { mx.r = Mathf.Max(mx.r, c.r); mx.g = Mathf.Max(mx.g, c.g); mx.b = Mathf.Max(mx.b, c.b); } s += $"\n{src.name} max={mx}"; File.WriteAllBytes($"Temp/dbg_{k}.png", t.EncodeToPNG()); }
            EditorApplication.isPlaying = false; return s;
        }

        public static string Go(string plan, bool rebuild)
        {
            if (EditorUtility.scriptCompilationFailed) return "compile failed"; if (EditorApplication.isPlaying) return "already playing";
            var sw = System.Diagnostics.Stopwatch.StartNew(); if (rebuild) try { SceneBuilder.Build(); } catch (System.Exception e) { return "FAIL " + e; }
            long tris = 0; int rs = 0; foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)) if (mf.sharedMesh) { for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) tris += mf.sharedMesh.GetIndexCount(i) / 3; rs++; }
            if (!string.IsNullOrEmpty(plan)) { string o = "Temp/or_shots"; if (Directory.Exists(o)) Directory.Delete(o, true); File.Copy("Tools/plans/" + plan + ".json", "Temp/or_plan.json", true); EditorApplication.EnterPlaymode(); }
            return $"ok {sw.Elapsed.TotalSeconds:F1}s tris={tris} renderers={rs}";
        }
    }
}
