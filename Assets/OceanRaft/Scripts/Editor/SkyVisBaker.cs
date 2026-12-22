using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace OceanRaft.EditorTools
{
    /// 把木筏每個位置「看得到多少天空」烘成體積貼圖（一階球諧），讓室內、桌下、屋簷下的環境光自然衰減。
    public static class SkyVisBaker
    {
        const float C = .075f; static readonly Vector3 Min = new(-3.3f, -.75f, -4.35f); static readonly Vector3Int N = new(88, 52, 116);
        static readonly HashSet<string> Skip = new() { "Water Excluder Renderer", "Sail", "Pennant", "Towel", "Shirt", "BarrelWater" };

        public static void Apply(Transform raft, RaftWaterFx fx, IEnumerable<Transform> ignore)
        {
            string path = ProjectSetup.Root + "/Generated/SkyVis.asset"; var ig = new HashSet<Transform>(ignore); var use = new List<MeshFilter>(); double hash = 0;
            foreach (var mf in raft.GetComponentsInChildren<MeshFilter>()) { if (!mf.sharedMesh || !mf.TryGetComponent(out MeshRenderer mr) || !mr.enabled || mr.sharedMaterial && mr.sharedMaterial.renderQueue >= 3000) continue; bool bad = false; for (var t = mf.transform; t && t != raft; t = t.parent) if (ig.Contains(t) || Skip.Contains(t.name) || t.name.StartsWith("Lantern") || t.name.StartsWith("Grill F")) bad = true; if (bad) continue; use.Add(mf); var b = mf.sharedMesh.bounds; hash = hash * .73 + mf.sharedMesh.vertexCount * 1.37 + b.center.x * 91 + b.center.y * 57 + b.center.z * 33 + b.size.x * 11 + b.size.z * 7; }
            string key = "v3 " + hash.ToString("F3"); var tex = AssetDatabase.LoadAssetAtPath<Texture3D>(path); if (!tex || AssetImporter.GetAtPath(path)?.userData != key && EditorPrefs.GetString("OceanRaftSkyVis") != key) { tex = Bake(raft, use, path); EditorPrefs.SetString("OceanRaftSkyVis", key); }
            fx.skyVis = tex; fx.skyMin = Min; fx.skySize = new Vector3(N.x, N.y, N.z) * C;
        }

        static Texture3D Bake(Transform raft, List<MeshFilter> use, string path)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); const int L = 31, R = 64; var root = new GameObject("SkyVis Temp") { hideFlags = HideFlags.HideAndDontSave };
            foreach (var mf in use) { var g = new GameObject("c") { layer = L, hideFlags = HideFlags.HideAndDontSave }; g.transform.SetParent(root.transform, false); g.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); g.transform.localScale = mf.transform.lossyScale; g.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; }
            Physics.SyncTransforms(); var dirs = new Vector3[R]; for (int i = 0; i < R; i++) { float y = 1 - (i + .5f) / R * 2, r = Mathf.Sqrt(1 - y * y), a = i * 2.39996f; dirs[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            int n = N.x * N.y * N.z; var sh = new Vector4[n]; var ok = new bool[n]; const int B = 16384; var qp = new QueryParameters(1 << L, false, QueryTriggerInteraction.Ignore, true); var cmd = new NativeArray<RaycastCommand>(B * R, Allocator.TempJob); var hit = new NativeArray<RaycastHit>(B * R, Allocator.TempJob); var wd = dirs.Select(d => raft.TransformDirection(d)).ToArray();
            for (int s = 0; s < n; s += B)
            {
                int m = Mathf.Min(B, n - s); for (int i = 0; i < m; i++) { int q = s + i, x = q % N.x, y = q / N.x % N.y, z = q / (N.x * N.y); var o = raft.TransformPoint(Min + new Vector3(x + .5f, y + .5f, z + .5f) * C); for (int k = 0; k < R; k++) cmd[i * R + k] = new RaycastCommand(o, wd[k], qp, 14); }
                for (int i = m * R; i < B * R; i++) cmd[i] = new RaycastCommand(Vector3.up * 900, Vector3.up, qp, .01f);
                RaycastCommand.ScheduleBatch(cmd, hit, 512).Complete();
                for (int i = 0; i < m; i++) { float a0 = 0; Vector3 a1 = Vector3.zero; int near = 0; float mn = 9; for (int k = 0; k < R; k++) { var h = hit[i * R + k]; float d = h.distance; if (d <= 0 && h.normal == Vector3.zero) { a0++; a1 += dirs[k]; } else { if (d < .13f) near++; if (d < mn) mn = d; } } sh[s + i] = new Vector4(a1.x * 2 / R, a1.y * 2 / R, a1.z * 2 / R, a0 / R); ok[s + i] = near < R * .8f && mn > .012f; }
            }
            cmd.Dispose(); hit.Dispose(); Object.DestroyImmediate(root);
            for (int pass = 0; pass < 4; pass++) { var ns = (Vector4[])sh.Clone(); var no = (bool[])ok.Clone(); for (int z = 0; z < N.z; z++) for (int y = 0; y < N.y; y++) for (int x = 0; x < N.x; x++) { int q = x + N.x * (y + N.y * z); if (ok[q]) continue; Vector4 a = Vector4.zero; int c = 0; for (int k = -1; k <= 1; k++) for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { int X = x + i, Y = y + j, Z = z + k; if (X < 0 || Y < 0 || Z < 0 || X >= N.x || Y >= N.y || Z >= N.z) continue; int p = X + N.x * (Y + N.y * Z); if (!ok[p]) continue; a += sh[p]; c++; } if (c > 0) { ns[q] = a / c; no[q] = true; } } sh = ns; ok = no; }
            var col = new Color32[n]; byte E(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255), 0, 255); for (int i = 0; i < n; i++) col[i] = new Color32(E(sh[i].x * .5f + .5f), E(sh[i].y * .5f + .5f), E(sh[i].z * .5f + .5f), E(sh[i].w));
            var t = AssetDatabase.LoadAssetAtPath<Texture3D>(path); bool fresh = !t; if (fresh) t = new Texture3D(N.x, N.y, N.z, TextureFormat.RGBA32, false, true); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear; t.SetPixels32(col); t.Apply(false, false); if (fresh) AssetDatabase.CreateAsset(t, path); else EditorUtility.SetDirty(t); Debug.Log($"[OceanRaft] 天空可見度烘焙 {use.Count} 個網格，{sw.Elapsed.TotalSeconds:F1} 秒"); return t;
        }
    }
}
