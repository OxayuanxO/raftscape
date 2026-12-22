using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft.EditorTools
{
    /// 海鷗、信天翁、軍艦鳥：依真實翼展建模（公尺），每種有近、遠兩級 LOD，另有收翅停棲的模型。
    public static class BirdBuilder
    {
        class Spec
        {
            public string name; public float span, len, shoulder, inner; public Vector4[] body; // z, 半寬, 半高, 中心高（以體長為單位）
            public Func<float, float> lead, chord; public Color beak, leg; public float beakLen, beakR, hook, tailLen, tailW, fork; public bool perch;
        }
        static float SS(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        static readonly Spec[] Specs =
        {
            new() { name = "Gull", span = 1.38f, len = .60f, shoulder = .055f, inner = .27f, perch = true, beak = new(.95f, .66f, .12f), leg = new(.86f, .52f, .44f), beakLen = .055f, beakR = .0105f, hook = .35f, tailLen = .15f, tailW = .085f, fork = -.10f,
                body = new Vector4[] { new(-.36f, .030f, .022f, .005f), new(-.27f, .070f, .052f, .000f), new(-.14f, .112f, .096f, -.012f), new(.02f, .138f, .128f, -.020f), new(.15f, .132f, .126f, -.012f), new(.25f, .098f, .098f, .008f), new(.32f, .080f, .084f, .024f), new(.385f, .080f, .086f, .030f), new(.44f, .062f, .066f, .024f), new(.475f, .030f, .034f, .016f) },
                lead = s => .075f + .075f * SS(0, .40f, s) - .30f * Mathf.Pow(Mathf.Max(0, s - .40f) / .60f, 1.55f), chord = s => .155f * (1 - .18f * SS(.05f, .45f, s)) * Mathf.Pow(Mathf.Clamp01(1.02f - Mathf.Pow(s, 3.2f)), .62f) + .012f },
            new() { name = "Albatross", span = 3.05f, len = 1.10f, shoulder = .10f, inner = .62f, perch = false, beak = new(.93f, .70f, .56f), leg = new(.6f, .58f, .6f), beakLen = .135f, beakR = .020f, hook = .75f, tailLen = .17f, tailW = .115f, fork = -.18f,
                body = new Vector4[] { new(-.36f, .030f, .025f, .005f), new(-.26f, .068f, .055f, .000f), new(-.12f, .100f, .092f, -.012f), new(.03f, .116f, .112f, -.018f), new(.16f, .104f, .104f, -.010f), new(.26f, .070f, .072f, .006f), new(.34f, .056f, .060f, .018f), new(.40f, .060f, .064f, .022f), new(.45f, .050f, .053f, .016f), new(.48f, .026f, .030f, .008f) },
                lead = s => .11f + .13f * SS(0, .36f, s) - .36f * Mathf.Pow(Mathf.Max(0, s - .36f) / .64f, 1.5f), chord = s => .225f * (1 - .22f * SS(.05f, .5f, s)) * Mathf.Pow(Mathf.Clamp01(1.02f - Mathf.Pow(s, 4f)), .6f) + .014f },
            new() { name = "Frigate", span = 2.25f, len = .98f, shoulder = .062f, inner = .42f, perch = true, beak = new(.42f, .42f, .46f), leg = new(.20f, .14f, .14f), beakLen = .125f, beakR = .0125f, hook = 1.2f, tailLen = .37f, tailW = .060f, fork = .78f,
                body = new Vector4[] { new(-.26f, .022f, .018f, .004f), new(-.18f, .046f, .040f, .000f), new(-.06f, .072f, .068f, -.008f), new(.07f, .080f, .078f, -.012f), new(.18f, .066f, .070f, -.008f), new(.26f, .048f, .056f, .000f), new(.32f, .044f, .048f, .010f), new(.37f, .045f, .048f, .014f), new(.41f, .036f, .038f, .010f), new(.435f, .018f, .020f, .006f) },
                lead = s => .06f + .20f * SS(0, .38f, s) - .46f * Mathf.Pow(Mathf.Max(0, s - .38f) / .62f, 1.25f), chord = s => .235f * (1 - .42f * SS(.02f, .42f, s)) * Mathf.Pow(Mathf.Clamp01(1.01f - Mathf.Pow(s, 2.1f)), .72f) + .010f },
        };

        /// 讓每個三角形的正面朝向頂點法線（雙面材質靠正反面決定法線方向）
        static Mesh Done(MeshBuilder b, string name)
        {
            for (int i = 0; i < b.t.Count; i += 3) { int x = b.t[i], y = b.t[i + 1], z = b.t[i + 2]; if (Vector3.Dot(Vector3.Cross(b.v[y] - b.v[x], b.v[z] - b.v[x]), b.n[x] + b.n[y] + b.n[z]) < 0) { b.t[i + 1] = z; b.t[i + 2] = y; } }
            return b.ToMesh(name);
        }

        static Vector2 WhiteUv => new(.985f, .259f);

        static void Body(MeshBuilder b, Spec s, int nu, int nv)
        {
            var p = s.body; float z0 = p[0].x, z1 = p[^1].x; int st = b.v.Count; Vector4 At(float z) { int i = 0; while (i < p.Length - 2 && z > p[i + 1].x) i++; float t = Mathf.InverseLerp(p[i].x, p[i + 1].x, z); Vector4 a = p[Mathf.Max(0, i - 1)], c = p[i], d = p[i + 1], e = p[Mathf.Min(p.Length - 1, i + 2)]; return .5f * (2 * c + (d - a) * t + (2 * a - 5 * c + 4 * d - e) * t * t + (3 * c - a - 3 * d + e) * t * t * t); }
            for (int i = 0; i <= nu; i++) { float u = i / (float)nu, z = Mathf.Lerp(z0, z1, u); var q = At(z); if (i == 0 || i == nu) { q.y *= .3f; q.z *= .3f; } for (int k = 0; k <= nv; k++) { float an = k / (float)nv * Mathf.PI * 2, sx = Mathf.Sin(an), cy = Mathf.Cos(an); b.Vert(new Vector3(sx * q.y, q.w + cy * q.z, z) * s.len, new Vector3(sx, cy, 0), new Vector2(u, (.004f + .242f * Mathf.Abs(k / (float)nv * 2 - 1 > 0 ? 2 - 2f * k / nv : 2f * k / nv)))); } }
            Grid(b, st, nu, nv, true); for (int i = 0; i <= nu; i++) for (int k = 0; k <= nv; k++) { int o = st + i * (nv + 1) + k; Vector3 a = b.v[st + Mathf.Min(nu, i + 1) * (nv + 1) + k] - b.v[st + Mathf.Max(0, i - 1) * (nv + 1) + k], c = b.v[st + i * (nv + 1) + (k == nv ? 1 : k + 1)] - b.v[st + i * (nv + 1) + (k == 0 ? nv - 1 : k - 1)]; var n = Vector3.Cross(a, c); if (n.sqrMagnitude > 1e-14f) { n.Normalize(); b.n[o] = Vector3.Dot(n, b.n[o]) < 0 ? -n : n; } }
        }

        static void Grid(MeshBuilder b, int st, int nu, int nv, bool flip) { for (int i = 0; i < nu; i++) for (int k = 0; k < nv; k++) { int o = st + i * (nv + 1) + k; if (flip) b.Quad(o, o + 1, o + nv + 2, o + nv + 1); else b.Quad(o, o + nv + 1, o + nv + 2, o + 1); } }

        static void Wing(MeshBuilder b, Spec s, float side, int ns, int nc)
        {
            float half = s.span / 2, x0 = s.shoulder * .35f; Vector3 P(float u, float c, bool top) { float ch = s.chord(u), x = Mathf.Lerp(x0, half, u), th = ch * Mathf.Lerp(.13f, .015f, Mathf.Pow(u, .7f)) * 1.48f * (1.4845f * Mathf.Sqrt(c) - .63f * c - 1.758f * c * c + 1.4215f * c * c * c - .518f * c * c * c * c) , cam = ch * .075f * 4 * c * (1 - c) * (1 - .5f * u); float y = s.len * .045f * (1 - SS(0, .2f, u)) + cam + (top ? th : -th * .45f); return new Vector3(side * x, y, s.lead(u) * Mathf.Max(s.span / 1.38f, 1) * (s.name == "Gull" ? 1 : .62f) - c * ch); }
            foreach (bool top in new[] { true, false })
            {
                int st = b.v.Count; for (int i = 0; i <= ns; i++) for (int k = 0; k <= nc; k++) { float u = i / (float)ns, c = Mathf.Pow(k / (float)nc, 1.35f); const float e = .004f; var p = P(u, c, top); var du = P(Mathf.Min(1, u + e), c, top) - P(Mathf.Max(0, u - e), c, top); var dc = P(u, Mathf.Min(1, c + e), top) - P(u, Mathf.Max(.0005f, c - e), top); var n = Vector3.Cross(du, dc).normalized; if (n.y < 0 == top) n = -n; if (k == 0) n = (n + Vector3.forward * .8f).normalized; b.Vert(p, n, new Vector2(Mathf.Lerp(.004f, .996f, u), (top ? .75f : .5f) + .002f + .246f * c)); }
                Grid(b, st, ns, nc, side > 0 == top ? false : true);
            }
        }

        static void Tail(MeshBuilder b, Spec s, int nu, int nv, float spread = 1)
        {
            float z0 = s.body[1].x * s.len; foreach (bool top in new[] { true, false }) { int st = b.v.Count; for (int i = 0; i <= nu; i++) for (int k = 0; k <= nv; k++) { float u = i / (float)nu * 2 - 1, v = k / (float)nv, L = s.tailLen * s.len / .6f * (s.name == "Gull" ? 1 : .62f) * (1 + s.fork * (Mathf.Abs(u) - .5f)), w = s.tailW * Mathf.Lerp(.55f, 1.35f * spread, v) * Mathf.Lerp(1, spread, .5f); b.Vert(new Vector3(u * w, .008f * s.len - .012f * u * u * v + (top ? .0025f : -.0025f), z0 - v * L), top ? Vector3.up : Vector3.down, new Vector2(Mathf.Lerp(.02f, .94f, i / (float)nu), .252f + .244f * v)); } Grid(b, st, nu, nv, top); }
        }

        /// 喙（上下嘴與鉤）、眼睛
        static void Head(MeshBuilder b, Spec s, bool detail)
        {
            var q = s.body[^1]; var o = new Vector3(0, q.w * s.len, q.x * s.len - .004f); int n = detail ? 8 : 5, seg = detail ? 7 : 3; b.color = s.beak; int st = b.v.Count; for (int i = 0; i <= seg; i++) { float t = i / (float)seg, r = s.beakR * Mathf.Pow(1 - t, .55f) + .0006f; var c = o + new Vector3(0, -s.hook * s.beakR * 1.6f * t * t * t, s.beakLen * t); for (int k = 0; k <= n; k++) { float an = k / (float)n * Mathf.PI * 2; b.Vert(c + new Vector3(Mathf.Sin(an) * r * .72f, Mathf.Cos(an) * r, 0), new Vector3(Mathf.Sin(an), Mathf.Cos(an), .2f).normalized, WhiteUv); } } Grid(b, st, seg, n, true);
            b.color = Color.white; if (!detail) return; var h = s.body[^3]; foreach (float sd in new[] { -1f, 1f }) { b.color = new Color(.02f, .018f, .015f); var ec = new Vector3(sd * h.y * s.len * .86f, (h.w + h.z * .38f) * s.len, (h.x + .012f) * s.len); float er = .0095f * s.len / .6f * .8f; int e0 = b.v.Count; for (int i = 0; i <= 5; i++) for (int k = 0; k <= 8; k++) { float a = i / 5f * Mathf.PI, c2 = k / 8f * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * Mathf.Cos(c2), Mathf.Sin(a) * Mathf.Sin(c2)); b.Vert(ec + d * er, d, WhiteUv); } for (int i = 0; i < 5; i++) for (int k = 0; k < 8; k++) { int a = e0 + i * 9 + k; b.Quad(a, a + 9, a + 10, a + 1); } } b.color = Color.white;
        }

        static void Leg(MeshBuilder b, Vector3 a, Vector3 c, float r) { int st = b.v.Count; var d = (c - a).normalized; var r1 = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized; var u1 = Vector3.Cross(r1, d); for (int i = 0; i <= 1; i++) for (int k = 0; k <= 6; k++) { float an = k / 6f * Mathf.PI * 2; var n = r1 * Mathf.Cos(an) + u1 * Mathf.Sin(an); b.Vert((i == 0 ? a : c) + n * r, n, WhiteUv); } for (int k = 0; k < 6; k++) { int o = st + k; b.Quad(o, o + 7, o + 8, o + 1); b.Quad(o, o + 1, o + 8, o + 7); } }

        /// 停棲：身體微抬，雙翼收攏貼身，翼尖交叉在尾上，腳蹼站立（原點在腳底）
        static Mesh Perched(Spec s)
        {
            var b = new MeshBuilder(); Body(b, s, 26, 16); Tail(b, s, 6, 3, .34f); Head(b, s, true); float L = s.len;
            foreach (float sd in new[] { -1f, 1f }) foreach (bool top in new[] { true, false })
            {
                int st = b.v.Count; const int nu = 22, nv = 8; Vector3 P(float u, float v) { float z = Mathf.Lerp(.19f, -.62f, u) * L, a = Mathf.Lerp(-.05f, 1.12f, v), taper = Mathf.Pow(Mathf.Clamp01(1 - Mathf.Pow(u, 2.6f)), .7f) * SS(-.04f, .16f, u), bx = Mathf.Lerp(.142f, .030f, SS(.18f, .95f, u)) * L, by = Mathf.Lerp(.118f, .050f, SS(.2f, 1f, u)) * L; float ang = Mathf.Lerp(.35f, 1.75f, v) * (.35f + .65f * taper) + .25f * (1 - taper); return new Vector3(sd * (Mathf.Sin(ang) * bx + (top ? .006f : .001f) * L), Mathf.Cos(ang) * by + .012f * L + .03f * L * u, z); }
                for (int i = 0; i <= nu; i++) for (int k = 0; k <= nv; k++) { float u = i / (float)nu, v = k / (float)nv; const float e = .01f; var n = Vector3.Cross(P(u + e, v) - P(u - e, v), P(u, v + e) - P(u, v - e)).normalized; if (n.x * sd < 0 == top) n = -n; b.Vert(P(u, v), n, new Vector2(Mathf.Lerp(.02f, .985f, u), .752f + .23f * (1 - v))); } Grid(b, st, nu, nv, sd > 0 == top);
            }
            var m = Quaternion.Euler(-14, 0, 0); float hgt = .245f * L; for (int i = 0; i < b.v.Count; i++) { b.v[i] = m * b.v[i] + Vector3.up * hgt; b.n[i] = m * b.n[i]; }
            b.color = s.leg; foreach (float sd in new[] { -1f, 1f }) { var foot = new Vector3(sd * .055f * L, .006f, -.02f * L); Leg(b, new Vector3(sd * .045f * L, hgt - .07f * L, -.03f * L), foot, .0045f * L / .6f); foreach (float a in new[] { -26f, 0, 26f }) Leg(b, foot, foot + Quaternion.Euler(0, a, 0) * Vector3.forward * .058f * L + Vector3.down * .003f, .0028f * L / .6f); int f0 = b.v.Count; b.Vert(foot, Vector3.up, WhiteUv); foreach (float a in new[] { -26f, 0, 26f }) b.Vert(foot + Quaternion.Euler(0, a, 0) * Vector3.forward * .054f * L, Vector3.up, WhiteUv); b.Tri(f0, f0 + 1, f0 + 2); b.Tri(f0, f0 + 2, f0 + 3); }
            b.color = Color.white; return Done(b, s.name + " Perched");
        }

        static Mesh Flying(Spec s, int lod)
        {
            var b = new MeshBuilder(); if (lod == 0) { Body(b, s, 26, 16); Wing(b, s, 1, 30, 9); Wing(b, s, -1, 30, 9); Tail(b, s, 8, 4); Head(b, s, true); } else { Body(b, s, 8, 6); Wing(b, s, 1, 9, 3); Wing(b, s, -1, 9, 3); Tail(b, s, 2, 1); Head(b, s, false); }
            var m = Done(b, s.name + " LOD" + lod); m.bounds = new Bounds(Vector3.zero, new Vector3(s.span * 1.1f, s.span * 1.1f, s.len * 1.6f)); return m;
        }

        static Material Mat(string n)
        {
            string path = ProjectSetup.Root + "/Generated/Materials/Bird" + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(m, path); } string t = ProjectSetup.Root + "/Generated/Birds/" + n; m.shader = Shader.Find("HDRP/Lit"); m.enableInstancing = true;
            m.SetTexture("_BaseColorMap", Mats.T(t + "_BC")); m.SetTexture("_NormalMap", Mats.T(t + "_N")); m.SetTexture("_MaskMap", Mats.T(t + "_M")); m.SetColor("_BaseColor", Color.white); m.SetFloat("_NormalScale", .8f); m.SetFloat("_SmoothnessRemapMax", 1); m.SetFloat("_MetallicRemapMax", 0); m.SetFloat("_AlphaCutoffEnable", 1); m.SetFloat("_AlphaCutoff", .4f); m.SetFloat("_DoubleSidedEnable", 1); m.SetFloat("_DoubleSidedNormalMode", 1); m.SetFloat("_SupportDecals", 0); m.SetFloat("_ReceivesSSR", 0);
            HDMaterial.ValidateMaterial(m); int rq = m.renderQueue; m.shader = Shader.Find("OceanRaft/BirdLit"); m.renderQueue = rq; EditorUtility.SetDirty(m); return m;
        }

        public static BirdSystem Build(Transform raft, Camera cam)
        {
            var root = new GameObject("Birds"); var sys = root.AddComponent<BirdSystem>(); sys.raft = raft; sys.cam = cam; var list = new List<BirdSystem.Bird>(); int[] count = { 9, 4, 6 };
            for (int k = 0; k < 3; k++)
            {
                var s = Specs[k]; var m = Mat(s.name); var l0 = MeshStore.Save(Flying(s, 0)); var l1 = MeshStore.Save(Flying(s, 1)); var pm = s.perch ? MeshStore.Save(Perched(s)) : null;
                for (int i = 0; i < count[k]; i++)
                {
                    var go = new GameObject(s.name + " " + i); go.transform.SetParent(root.transform, false); MeshRenderer R(string n, Mesh me, bool sh) { var g = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(go.transform, false); g.GetComponent<MeshFilter>().sharedMesh = me; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = sh ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; return r; }
                    var a = R("LOD0", l0, true); var c = R("LOD1", l1, false); var p = pm ? R("Perched", pm, true) : null; var lg = go.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(.035f, new Renderer[] { a }), new LOD(.0006f, new Renderer[] { c }) }); lg.fadeMode = LODFadeMode.None; lg.localReferencePoint = Vector3.zero; lg.size = s.span;
                    if (p) p.enabled = false; go.SetActive(false); list.Add(new BirdSystem.Bird { species = k, tr = go.transform, near = a, far = c, perched = p, lods = lg });
                }
            }
            sys.birds = list.ToArray(); sys.shape = Array.ConvertAll(Specs, s => new Vector4(s.shoulder, s.inner, s.inner * .10f, 0)); return sys;
        }
    }
}
