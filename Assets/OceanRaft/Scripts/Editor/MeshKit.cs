using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanRaft.EditorTools
{
    /// 程式化網格。所有零件都有倒角、厚度與沿長度方向的木紋 UV。
    /// 頂點色 rgb = 逐件色差，a = 會不會被雨淋到。
    public class MeshBuilder
    {
        public readonly List<Vector3> v = new(); public readonly List<Vector3> n = new();
        public readonly List<Vector2> uv = new(); public readonly List<Color> c = new(); public readonly List<int> t = new();
        public Color color = Color.white;

        public int Vert(Vector3 p, Vector3 nn, Vector2 u) { v.Add(p); n.Add(nn); uv.Add(u); c.Add(color); return v.Count - 1; }
        public void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }
        public void Quad(int a, int b, int d, int e) { Tri(a, b, d); Tri(a, d, e); }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        public void Append(Mesh m, int sub, Matrix4x4 x, Color col)
        {
            int b = v.Count; var mv = m.vertices; var mn = m.normals; var mu = m.uv; var it = x.inverse.transpose;
            bool flip = x.determinant < 0;
            for (int i = 0; i < mv.Length; i++)
            {
                v.Add(x.MultiplyPoint3x4(mv[i])); n.Add(it.MultiplyVector(mn[i]).normalized);
                uv.Add(mu.Length > i ? mu[i] : Vector2.zero); c.Add(col);
            }
            var tr = m.GetTriangles(sub);
            for (int i = 0; i < tr.Length; i += 3)
            {
                t.Add(b + tr[i]); t.Add(b + tr[i + (flip ? 2 : 1)]); t.Add(b + tr[i + (flip ? 1 : 2)]);
            }
        }
    }

    /// 依材質分組累積零件，最後合併成少量網格以減少 Draw Call。
    public class Assembly
    {
        public readonly Dictionary<Material, MeshBuilder> parts = new();
        public Matrix4x4 x = Matrix4x4.identity;
        public System.Random rng;
        public float exposed = 1; // 寫入頂點 alpha
        readonly Stack<Matrix4x4> _stack = new();

        public Assembly(int seed) => rng = new System.Random(seed);
        public float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        public void Push(Vector3 p, Quaternion r, float s = 1) { _stack.Push(x); x = x * Matrix4x4.TRS(p, r, Vector3.one * s); }
        public void Push(Vector3 p, float ex = 0, float ey = 0, float ez = 0, float s = 1) => Push(p, Quaternion.Euler(ex, ey, ez), s);
        public void Pop() => x = _stack.Pop();

        public MeshBuilder B(Material m)
        {
            if (!parts.TryGetValue(m, out var b)) parts[m] = b = new MeshBuilder();
            return b;
        }

        MeshBuilder Begin(Material m, float tintVar, out Matrix4x4 nm)
        {
            var b = B(m); float g = 1 + R(-tintVar, tintVar), w = R(-tintVar, tintVar) * .35f;
            b.color = new Color(Mathf.Clamp01(.86f * g * (1 + w)), Mathf.Clamp01(.86f * g), Mathf.Clamp01(.86f * g * (1 - w)), exposed);
            nm = x; return b;
        }

        /// 倒角木板 / 木條。長軸為 size.z，木紋沿長軸。
        public void Plank(Material m, Vector3 center, Quaternion rot, Vector3 size, float bevel = .006f, float warp = .004f, float tint = .16f, float uvScale = .9f)
        {
            var b = Begin(m, tint, out _); var loc = x * Matrix4x4.TRS(center, rot, Vector3.one);
            float hx = size.x / 2, hy = size.y / 2, hz = size.z / 2; bevel = Mathf.Min(bevel, Mathf.Min(hx, hy) * .45f);
            // 八角截面
            var prof = new[] {
                new Vector2(-hx + bevel, hy), new Vector2(hx - bevel, hy), new Vector2(hx, hy - bevel), new Vector2(hx, -hy + bevel),
                new Vector2(hx - bevel, -hy), new Vector2(-hx + bevel, -hy), new Vector2(-hx, -hy + bevel), new Vector2(-hx, hy - bevel) };
            int seg = Mathf.Clamp(Mathf.CeilToInt(size.z / .35f), 1, 14);
            float u0 = R(0, 1), v0 = R(0, 1), bx = R(-warp, warp), by = R(-warp, warp), tw = R(-warp, warp) * 6f, ph = R(0, 6.28f);
            float[] zs = new float[seg + 3]; zs[0] = -hz; zs[1] = -hz + bevel; for (int i = 1; i < seg; i++) zs[i + 1] = Mathf.Lerp(-hz + bevel, hz - bevel, i / (float)seg);
            zs[seg + 1] = hz - bevel; zs[seg + 2] = hz;
            Vector2 Sect(int k, int i)
            {
                float s = (i == 0 || i == zs.Length - 1) ? 1 - bevel / Mathf.Max(hx, hy) : 1, sh = (i == 0 || i == zs.Length - 1) ? bevel : 0;
                var p = prof[k]; p.x = Mathf.Sign(p.x) * Mathf.Max(0, Mathf.Abs(p.x) - sh); p.y = Mathf.Sign(p.y) * Mathf.Max(0, Mathf.Abs(p.y) - sh);
                float a = tw * zs[i] / hz; return new Vector2(p.x - p.y * a, p.y + p.x * a);
            }
            Vector3 P(int k, int i)
            {
                var p = Sect(k, i); float q = zs[i] / hz;
                return new Vector3(p.x + bx * Mathf.Sin(q * 2.2f + ph), p.y + by * Mathf.Cos(q * 1.9f + ph), zs[i]);
            }
            for (int k = 0; k < 8; k++)
            {
                int k2 = (k + 1) % 8; var e = prof[k2] - prof[k]; var nn = new Vector3(-e.y, e.x, 0); nn = new Vector3(e.y, -e.x, 0).normalized; nn = -nn;
                nn = new Vector3(-(prof[k2].y - prof[k].y), prof[k2].x - prof[k].x, 0).normalized;
                float wa = 0; for (int q = 0; q < k; q++) wa += (prof[(q + 1) % 8] - prof[q]).magnitude; float wb = wa + e.magnitude;
                int start = b.v.Count;
                for (int i = 0; i < zs.Length; i++)
                {
                    b.Vert(loc.MultiplyPoint3x4(P(k, i)), loc.MultiplyVector(nn).normalized, new Vector2(u0 + wa * uvScale, v0 + zs[i] * uvScale));
                    b.Vert(loc.MultiplyPoint3x4(P(k2, i)), loc.MultiplyVector(nn).normalized, new Vector2(u0 + wb * uvScale, v0 + zs[i] * uvScale));
                }
                for (int i = 0; i < zs.Length - 1; i++) b.Quad(start + 2 * i, start + 2 * i + 2, start + 2 * i + 3, start + 2 * i + 1);
            }
            for (int side = 0; side < 2; side++)
            {
                int i = side == 0 ? 0 : zs.Length - 1; var nn = loc.MultiplyVector(side == 0 ? Vector3.back : Vector3.forward).normalized; int st = b.v.Count;
                for (int k = 0; k < 8; k++) { var p = P(k, i); b.Vert(loc.MultiplyPoint3x4(p), nn, new Vector2(u0 + p.x * uvScale * .5f, v0 + p.y * uvScale * .5f)); }
                for (int k = 1; k < 7; k++) if (side == 0) b.Tri(st, st + k, st + k + 1); else b.Tri(st, st + k + 1, st + k);
            }
        }

        /// 兩點之間的木條
        public void Beam(Material m, Vector3 a, Vector3 bb, float w, float h, float roll = 0, float bevel = .008f, float tint = .14f)
        {
            var d = bb - a; var q = Quaternion.LookRotation(d.normalized, Mathf.Abs(d.normalized.y) > .95f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0, 0, roll);
            Plank(m, (a + bb) / 2, q, new Vector3(w, h, d.magnitude), bevel, .004f, tint);
        }

        /// 原木：不規則半徑、微彎、兩端倒角並露出斷面。
        public void Log(Material bark, Material cut, Vector3 a, Vector3 bb, float r0, float r1, int sides = 18, float rough = .06f, float tint = .14f, float uvLen = .55f)
        {
            var d = bb - a; float len = d.magnitude; var q = Quaternion.LookRotation(d / len, Mathf.Abs(d.normalized.y) > .95f ? Vector3.forward : Vector3.up);
            var loc = x * Matrix4x4.TRS(a, q, Vector3.one); var b = Begin(bark, tint, out _);
            int seg = Mathf.Clamp(Mathf.CeilToInt(len / .28f), 2, 30); float s1 = R(0, 50), s2 = R(0, 50), bend = R(-.012f, .012f) * len, ph = R(0, 6.28f), u0 = R(0, 1), v0 = R(0, 1);
            float Rad(float ang, float z) { float f = Mathf.Lerp(r0, r1, z / len); float k = Mathf.PerlinNoise(Mathf.Cos(ang) * .9f + s1, Mathf.Sin(ang) * .9f + z * .55f + s2) - .5f; float k2 = Mathf.PerlinNoise(Mathf.Cos(ang) * 3f + s2, Mathf.Sin(ang) * 3f + z * 1.7f + s1) - .5f; return f * (1 + k * rough * 3f + k2 * rough); }
            Vector3 Pt(float ang, float z, float sc) { float rr = Rad(ang, z) * sc; float bz = Mathf.Sin(z / len * Mathf.PI) * bend; return new Vector3(Mathf.Cos(ang) * rr + bz * Mathf.Cos(ph), Mathf.Sin(ang) * rr + bz * Mathf.Sin(ph), z); }
            int rows = seg + 3; int st = b.v.Count; float bev = r0 * .14f;
            for (int i = 0; i < rows; i++)
            {
                float z, sc = 1; if (i == 0) { z = 0; sc = .87f; } else if (i == rows - 1) { z = len; sc = .87f; } else z = Mathf.Lerp(bev, len - bev, (i - 1) / (float)seg);
                for (int k = 0; k <= sides; k++)
                {
                    float an = k / (float)sides * Mathf.PI * 2; var p = Pt(an, z, sc);
                    var tA = Pt(an + .05f, z, sc) - Pt(an - .05f, z, sc); var tB = Pt(an, Mathf.Min(len, z + .02f), sc) - Pt(an, Mathf.Max(0, z - .02f), sc);
                    var nn = Vector3.Cross(tA, tB).normalized; if (i == 0) nn = (nn + Vector3.back * .8f).normalized; if (i == rows - 1) nn = (nn + Vector3.forward * .8f).normalized;
                    b.Vert(loc.MultiplyPoint3x4(p), loc.MultiplyVector(nn).normalized, new Vector2(u0 + k / (float)sides * Mathf.Max(1, Mathf.Round(r0 * 6.28f * uvLen * 1.6f)), v0 + z * uvLen));
                }
            }
            for (int i = 0; i < rows - 1; i++) for (int k = 0; k < sides; k++) { int o = st + i * (sides + 1) + k; b.Quad(o, o + 1, o + sides + 2, o + sides + 1); }
            var cb = Begin(cut, tint * .6f, out _);
            for (int e = 0; e < 2; e++)
            {
                float z = e == 0 ? 0 : len; var nn = loc.MultiplyVector(e == 0 ? Vector3.back : Vector3.forward).normalized; int c0 = cb.v.Count; float bz = 0;
                cb.Vert(loc.MultiplyPoint3x4(new Vector3(bz, 0, z + (e == 0 ? .004f : -.004f))), nn, new Vector2(.5f, .5f));
                for (int k = 0; k <= sides; k++) { float an = k / (float)sides * Mathf.PI * 2; var p = Pt(an, z, .87f); cb.Vert(loc.MultiplyPoint3x4(p), nn, new Vector2(.5f + Mathf.Cos(an) * .42f, .5f + Mathf.Sin(an) * .42f)); }
                for (int k = 1; k <= sides; k++) if (e == 0) cb.Tri(c0, c0 + k + 1, c0 + k); else cb.Tri(c0, c0 + k, c0 + k + 1);
            }
        }

        /// 沿路徑的管狀物（繩索、鐵絲、管線）。繩索 UV 會螺旋纏繞。
        public void Tube(Material m, IList<Vector3> path, float r, int sides = 8, float uvPerM = 6f, float tint = .1f, bool caps = true, Func<float, float> radius = null)
        {
            var b = Begin(m, tint, out _); int n = path.Count; int st = b.v.Count; float dist = 0; Vector3 up = Vector3.up; float u0 = R(0, 1);
            var fwd0 = (path[1] - path[0]).normalized; if (Mathf.Abs(Vector3.Dot(fwd0, up)) > .9f) up = Vector3.right;
            for (int i = 0; i < n; i++)
            {
                var f = (path[Mathf.Min(n - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized; var rt = Vector3.Cross(up, f).normalized; up = Vector3.Cross(f, rt).normalized;
                if (i > 0) dist += (path[i] - path[i - 1]).magnitude; float rr = r * (radius?.Invoke(i / (n - 1f)) ?? 1f);
                for (int k = 0; k <= sides; k++)
                {
                    float an = k / (float)sides * Mathf.PI * 2; var nn = rt * Mathf.Cos(an) + up * Mathf.Sin(an);
                    b.Vert(x.MultiplyPoint3x4(path[i] + nn * rr), x.MultiplyVector(nn).normalized, new Vector2(u0 + dist * uvPerM, k / (float)sides));
                }
            }
            for (int i = 0; i < n - 1; i++) for (int k = 0; k < sides; k++) { int o = st + i * (sides + 1) + k; b.Quad(o, o + 1, o + sides + 2, o + sides + 1); }
            if (!caps) return;
            for (int e = 0; e < 2; e++)
            {
                int i = e == 0 ? 0 : n - 1; var f = e == 0 ? (path[0] - path[1]).normalized : (path[n - 1] - path[n - 2]).normalized; int c0 = b.Vert(x.MultiplyPoint3x4(path[i] + f * r * .35f), x.MultiplyVector(f).normalized, new Vector2(.5f, .5f));
                int ro = st + i * (sides + 1); for (int k = 0; k < sides; k++) if (e == 0) b.Tri(c0, ro + k + 1, ro + k); else b.Tri(c0, ro + k, ro + k + 1);
            }
        }

        /// 下垂的繩索（懸鏈線近似）
        public void Rope(Material m, Vector3 a, Vector3 bb, float sag, float r = .011f, int seg = 14, int sides = 7)
        {
            var p = new List<Vector3>(); for (int i = 0; i <= seg; i++) { float q = i / (float)seg; p.Add(Vector3.Lerp(a, bb, q) + Vector3.down * (sag * 4 * q * (1 - q))); }
            Tube(m, p, r, sides);
        }

        /// 纏繞在圓柱或方木上的綁繩
        public void Lashing(Material m, Vector3 c, Vector3 axis, float rad, int turns = 5, float r = .010f, float squash = 1f, float pitch = 1.9f)
        {
            axis.Normalize(); var u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized; var w = Vector3.Cross(axis, u);
            var p = new List<Vector3>(); int seg = turns * 14; float ph = R(0, 6.28f);
            for (int i = 0; i <= seg; i++) { float an = i / 14f * Mathf.PI * 2 + ph; float o = (i / (float)seg - .5f) * turns * r * pitch; p.Add(c + (u * Mathf.Cos(an) + w * (Mathf.Sin(an) * squash)) * (rad + r * .6f + R(-.001f, .0015f)) + axis * o); }
            Tube(m, p, r, 6);
        }

        /// 繩捲
        public void Coil(Material m, Vector3 c, float rad, int turns, float r = .012f, int layers = 2)
        {
            var p = new List<Vector3>(); int per = 26; for (int l = 0; l < layers; l++) for (int i = 0; i <= turns * per; i++)
                { float q = i / (float)per, an = q * Mathf.PI * 2; float rr = rad - (l % 2 == 0 ? q : turns - q) * r * 1.75f + R(-.002f, .002f); p.Add(c + new Vector3(Mathf.Cos(an) * rr, r + l * r * 1.7f + R(-.0015f, .0015f), Mathf.Sin(an) * rr)); }
            Tube(m, p, r, 7);
        }

        /// 車削件：profile 為 (半徑, 高度) 由下而上
        public void Lathe(Material m, Vector3 c, Quaternion q, Vector2[] prof, int sides = 24, float uvU = 1f, float uvV = 1f, float tint = .08f)
        {
            var b = Begin(m, tint, out _); var loc = x * Matrix4x4.TRS(c, q, Vector3.one); float acc = 0;
            for (int i = 0; i < prof.Length - 1; i++)
            {
                var e = prof[i + 1] - prof[i]; float l = e.magnitude; if (l < 1e-5f) continue; var nn2 = new Vector2(e.y, -e.x) / l; int st = b.v.Count;
                for (int j = 0; j < 2; j++) for (int k = 0; k <= sides; k++)
                    {
                        float an = k / (float)sides * Mathf.PI * 2; var p = prof[i + j]; var nn = new Vector3(Mathf.Cos(an) * nn2.x, nn2.y, Mathf.Sin(an) * nn2.x);
                        // 相鄰線段夾角小時平滑法線
                        int o2 = j == 0 ? i - 1 : i + 1; if (o2 >= 0 && o2 < prof.Length - 1) { var e2 = (prof[o2 + 1] - prof[o2]).normalized; var n3 = new Vector2(e2.y, -e2.x); if (Vector2.Dot(n3, nn2) > .62f) { var s = (n3 + nn2).normalized; nn = new Vector3(Mathf.Cos(an) * s.x, s.y, Mathf.Sin(an) * s.x); } }
                        b.Vert(loc.MultiplyPoint3x4(new Vector3(Mathf.Cos(an) * p.x, p.y, Mathf.Sin(an) * p.x)), loc.MultiplyVector(nn).normalized, new Vector2(k / (float)sides * uvU, (acc + j * l) * uvV));
                    }
                for (int k = 0; k < sides; k++) { int o = st + k; b.Quad(o, o + sides + 1, o + sides + 2, o + 1); }
                acc += l;
            }
        }

        /// 有厚度的曲面布料 / 板材：f(u,v) 回傳位置
        public void Sheet(Material m, Func<float, float, Vector3> f, int nu, int nv, float uvU, float uvV, float thick = .004f, float tint = .08f)
        {
            var b = Begin(m, tint, out _); float du = .5f / nu, dv = .5f / nv; float o1 = R(0, 1), o2 = R(0, 1);
            for (int side = 0; side < 2; side++)
            {
                int st = b.v.Count;
                for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++)
                    {
                        float u = i / (float)nu, w = j / (float)nv; var p = f(u, w);
                        var nn = Vector3.Cross(f(u, Mathf.Min(1, w + dv)) - f(u, Mathf.Max(0, w - dv)), f(Mathf.Min(1, u + du), w) - f(Mathf.Max(0, u - du), w)).normalized; if (side == 1) nn = -nn;
                        b.Vert(x.MultiplyPoint3x4(p + nn * thick * .5f), x.MultiplyVector(nn).normalized, new Vector2(o1 + u * uvU, o2 + w * uvV));
                    }
                for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int o = st + j * (nu + 1) + i; if (side == 0) b.Quad(o, o + nu + 1, o + nu + 2, o + 1); else b.Quad(o, o + 1, o + nu + 2, o + nu + 1); }
            }
        }

        /// 併入匯入的模型（多材質）。預設以底部中心為原點，方便擺放。
        public void Model(GameObject prefab, Func<Material, Material> map, Vector3 p, Quaternion r, float s = 1, float tint = .05f, Func<string, bool> filter = null, bool center = true)
        {
            var use = new List<MeshFilter>(); bool lod = false; foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true)) if (mf.name.Contains("_LOD0")) lod = true;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true)) { if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null || (lod && !mf.name.Contains("_LOD0")) || (filter != null && !filter(mf.name))) continue; use.Add(mf); }
            Vector3 mn = Vector3.one * 1e9f, mx = -mn; foreach (var mf in use) { var l = mf.transform.localToWorldMatrix; foreach (var q in mf.sharedMesh.vertices) { var w = l.MultiplyPoint3x4(q); mn = Vector3.Min(mn, w); mx = Vector3.Max(mx, w); } }
            var off = center ? new Vector3((mn.x + mx.x) / 2, mn.y, (mn.z + mx.z) / 2) : Vector3.zero; if (use.Count == 0) { Debug.LogWarning("[OceanRaft] 模型沒有可用網格 " + prefab.name); return; }
            var root = x * Matrix4x4.TRS(p, r, Vector3.one * s) * Matrix4x4.Translate(-off); float g = .9f * (1 + R(-tint, tint)); var col = new Color(g, g, g, exposed);
            foreach (var mf in use) { var mr = mf.GetComponent<MeshRenderer>(); var lx = root * mf.transform.localToWorldMatrix; for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) { var mat = map(mr.sharedMaterials[Mathf.Min(i, mr.sharedMaterials.Length - 1)]); if (mat != null) B(mat).Append(mf.sharedMesh, i, lx, col); } }
        }
    }
}
