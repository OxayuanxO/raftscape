using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace OceanRaft.EditorTools
{
    /// 把木筏的實際網格投影成可行走距離圖，並檢查每個互動點都走得到。
    public static class WalkMapBuilder
    {
        static readonly HashSet<string> Skip = new() { "Water Excluder Renderer", "Sail", "Pennant", "Towel", "Shirt" };

        public static WalkMap Bake(Transform raft, string name, Rect area, System.Func<float, float> floor, float lo, float hi, float fz0, float fz1, IEnumerable<Transform> ignore)
        {
            const float C = .05f; int nx = Mathf.RoundToInt(area.width / C), nz = Mathf.RoundToInt(area.height / C); var solid = new bool[nx * nz]; var ig = new HashSet<Transform>(ignore); var inv = raft.worldToLocalMatrix;
            foreach (var mf in raft.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh || Skip.Contains(mf.name) || !mf.TryGetComponent(out MeshRenderer mr) || !mr.enabled) continue; bool bad = false; for (var t = mf.transform; t && t != raft; t = t.parent) if (ig.Contains(t) || Skip.Contains(t.name) || t.name.StartsWith("Lantern")) bad = true; if (bad) continue;
                var m = inv * mf.transform.localToWorldMatrix; var v = mf.sharedMesh.vertices; for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
                for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                {
                    var tr = mf.sharedMesh.GetTriangles(s); for (int i = 0; i < tr.Length; i += 3)
                    {
                        Vector3 a = v[tr[i]], b = v[tr[i + 1]], c = v[tr[i + 2]]; float z = (a.z + b.z + c.z) / 3, f = floor(z); float y0 = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), y1 = Mathf.Max(a.y, Mathf.Max(b.y, c.y)); if (y1 < f + lo || y0 > f + hi) continue;
                        float len = Mathf.Max((b - a).magnitude, Mathf.Max((c - a).magnitude, (c - b).magnitude)); int n = Mathf.Clamp(Mathf.CeilToInt(len / .03f), 1, 120); for (int p = 0; p <= n; p++) for (int q = 0; q <= n - p; q++) { var o = a + (b - a) * (p / (float)n) + (c - a) * (q / (float)n); if (o.y < f + lo || o.y > f + hi) continue; int x = Mathf.FloorToInt((o.x - area.xMin) / C), zz = Mathf.FloorToInt((o.z - area.yMin) / C); if (x >= 0 && zz >= 0 && x < nx && zz < nz) solid[zz * nx + x] = true; }
                    }
                }
            }
            for (int x = 0; x < nx; x++) solid[x] = solid[(nz - 1) * nx + x] = true; for (int z = 0; z < nz; z++) solid[z * nx] = solid[z * nx + nx - 1] = true;
            var d = new byte[nx * nz]; const int K = 24; for (int z = 0; z < nz; z++) for (int x = 0; x < nx; x++) { if (solid[z * nx + x]) continue; float best = K * K; for (int k = -K; k <= K; k++) for (int j = -K; j <= K; j++) { int e = j * j + k * k; if (e >= best) continue; int X = x + j, Z = z + k; if (X < 0 || Z < 0 || X >= nx || Z >= nz || solid[Z * nx + X]) best = e; } d[z * nx + x] = (byte)Mathf.Clamp((Mathf.Sqrt(best) - .5f) * C * 100, 0, 255); }
            string path = ProjectSetup.Root + "/Generated/" + name + ".asset"; AssetDatabase.DeleteAsset(path); var w = ScriptableObject.CreateInstance<WalkMap>(); w.min = new Vector2(area.xMin, area.yMin); w.cell = C; w.nx = nx; w.nz = nz; w.dist = d; w.floorZ0 = fz0; w.floorZ1 = fz1; w.floorY0 = floor(fz0); w.floorY1 = floor(fz1); AssetDatabase.CreateAsset(w, path); return w;
        }

        static HashSet<int> Reach(WalkMap w, Vector2 from, float r) { var p = w.Nearest(from, r); int x0 = Mathf.FloorToInt((p.x - w.min.x) / w.cell), z0 = Mathf.FloorToInt((p.y - w.min.y) / w.cell); var seen = new HashSet<int> { z0 * w.nx + x0 }; var q = new Queue<int>(seen); while (q.Count > 0) { int i = q.Dequeue(), x = i % w.nx, z = i / w.nx; foreach (var (a, b) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int X = x + a, Z = z + b; if (X < 0 || Z < 0 || X >= w.nx || Z >= w.nz) continue; int j = Z * w.nx + X; if (w.dist[j] < r * 100 || !seen.Add(j)) continue; q.Enqueue(j); } } return seen; }

        public static string Check(Transform raft, WalkMap deck, WalkMap roof, Vector2 spawn)
        {
            var A = Reach(deck, spawn, .21f); var B = Reach(roof, new Vector2(.8f, -.6f), .21f); string s = $"可走面積 甲板 {A.Count * .0025f:F1} m² 屋頂 {B.Count * .0025f:F1} m²";
            foreach (var it in raft.GetComponentsInChildren<Interactable>()) { if (it.fire && it.fire.kind == FireKind.Hand) continue; var c = raft.InverseTransformPoint(it.WorldCenter); float best = 99; foreach (var (w, set, z) in new[] { (deck, A, 0), (roof, B, 1) }) { if (z == 1 != (it.zone == Zone.Roof)) continue; foreach (int i in set) { float x = w.min.x + (i % w.nx + .5f) * w.cell, zz = w.min.y + (i / w.nx + .5f) * w.cell; bool cab = x > -.36f && x < 2.56f && zz > -2.56f && zz < -.14f; if (z == 0 && it.zone == Zone.Cabin && !cab || z == 0 && it.zone == Zone.Deck && cab) continue; best = Mathf.Min(best, (new Vector3(x, w.Floor(zz) + 1.64f, zz) - c).magnitude); } } s += $"\n{(best <= it.reach + .3f ? "  ok " : "  走不到 ")}{it.kind} {it.label} {best:F2}/{it.reach:F1}"; }
            return s;
        }

        public static string Ascii(WalkMap w) { var sb = new System.Text.StringBuilder(); for (int z = w.nz - 1; z >= 0; z -= 3) { for (int x = 0; x < w.nx; x += 2) { int d = w.dist[z * w.nx + x]; sb.Append(d == 0 ? '#' : d < 21 ? '.' : ' '); } sb.Append('\n'); } return sb.ToString(); }
    }
}
