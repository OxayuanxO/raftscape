using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanRaft
{
    /// 雨絲、雨幕、甲板水花與屋簷滴水。全部由 WeatherSystem 的 curtain / localRain / wetness 驅動。
    [DefaultExecutionOrder(-50)]
    public class RainFx : MonoBehaviour
    {
        public Transform raft; public Camera cam; public Shader rainShader, veilShader;
        public Vector4[] roofRect = new Vector4[2], roofH = new Vector4[2]; // xMin,zMin,xMax,zMax / 平均高, 後緣高, 前緣高
        public Vector3[] eaves;  // 兩點一段，木筏本地座標
        Vector3 _offset; float _drip;
        class Layer { public MeshRenderer r; public Material m; public MaterialPropertyBlock b = new(); }
        Layer _near, _mid, _splash, _drips; Layer[] _rings, _wall; readonly Vector4[] _fires = new Vector4[8];
        static readonly int Off = Shader.PropertyToID("_RainOffset"), Vel = Shader.PropertyToID("_RainVel"), Amb = Shader.PropertyToID("_RainAmb"), P = Shader.PropertyToID("_RainP"), Fire = Shader.PropertyToID("_FirePos"), L2W = Shader.PropertyToID("_RaftLocalToWorld"),
            Veil = Shader.PropertyToID("_Veil"), Arc = Shader.PropertyToID("_Arc"), Flow = Shader.PropertyToID("_Flow"), VCol = Shader.PropertyToID("_VeilCol");

        void Start()
        {
            var rnd = new System.Random(77); float R() => (float)rnd.NextDouble();
            _near = Make("Rain Near", Quads(7000, i => new Vector3(R(), R(), R()), R), rainShader, 0); _near.m.SetVector("_Box", new Vector4(8, 6.5f, 8)); _near.m.SetFloat("_Width", .00125f); _near.m.SetFloat("_Gain", .60f);
            _mid = Make("Rain Mid", Quads(12000, i => new Vector3(R(), R(), R()), R), rainShader, 0); _mid.m.SetVector("_Box", new Vector4(26, 15, 26)); _mid.m.SetFloat("_Width", .0024f); _mid.m.SetFloat("_Gain", .55f);
            _splash = Make("Rain Splash", Quads(900, i => new Vector3(R(), R(), R()), R), rainShader, 1); _splash.m.SetFloat("_Gain", .9f);
            var pts = new List<Vector3>(); for (int e = 0; e + 1 < eaves.Length; e += 2) { int n = Mathf.CeilToInt(Vector3.Distance(eaves[e], eaves[e + 1]) / .055f); for (int i = 0; i < n; i++) pts.Add(Vector3.Lerp(eaves[e], eaves[e + 1], (i + R() * .8f) / n)); }
            _drips = Make("Eave Drips", Quads(pts.Count, i => pts[i], R), rainShader, 2);
            var cyl = Cylinder(96); _rings = new Layer[3]; for (int i = 0; i < 3; i++) _rings[i] = Make("Rain Ring " + i, cyl, veilShader, -1); _wall = new Layer[3]; for (int i = 0; i < 3; i++) { _wall[i] = Make("Rain Curtain " + i, cyl, veilShader, -1); _wall[i].m.renderQueue = 2995 - i; }
            Shader.SetGlobalVectorArray("_RoofRect", roofRect); Shader.SetGlobalVectorArray("_RoofH", roofH);
        }

        Layer Make(string name, Mesh mesh, Shader s, int mode)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(transform, false); go.GetComponent<MeshFilter>().sharedMesh = mesh; var l = new Layer { r = go.GetComponent<MeshRenderer>(), m = new Material(s) { hideFlags = HideFlags.DontSave } };
            l.m.renderQueue = mode < 0 ? 3020 : 3040; if (mode >= 0) l.m.SetFloat("_Mode", mode); l.r.sharedMaterial = l.m; l.r.shadowCastingMode = ShadowCastingMode.Off; l.r.receiveShadows = false; l.r.lightProbeUsage = LightProbeUsage.Off; l.r.reflectionProbeUsage = ReflectionProbeUsage.Off; l.r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera; l.r.enabled = false; return l;
        }

        static readonly Bounds Huge = new(Vector3.zero, Vector3.one * 40000);
        static Mesh Quads(int n, System.Func<int, Vector3> pos, System.Func<float> r)
        {
            var v = new Vector3[n * 4]; var uv = new Vector2[n * 4]; var c = new Color[n * 4]; var t = new int[n * 6];
            for (int i = 0; i < n; i++) { var p = pos(i); var k = new Color(r(), r(), r(), r()); for (int j = 0; j < 4; j++) { v[i * 4 + j] = p; uv[i * 4 + j] = new Vector2(j & 1, j >> 1); c[i * 4 + j] = k; } int a = i * 4, q = i * 6; t[q] = a; t[q + 1] = a + 2; t[q + 2] = a + 1; t[q + 3] = a + 1; t[q + 4] = a + 2; t[q + 5] = a + 3; }
            return new Mesh { indexFormat = IndexFormat.UInt32, vertices = v, uv = uv, colors = c, triangles = t, bounds = Huge, hideFlags = HideFlags.DontSave };
        }
        static Mesh Cylinder(int n)
        {
            const int m = 6; var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); for (int y = 0; y <= m; y++) for (int i = 0; i <= n; i++) { float a = i / (float)n * Mathf.PI * 2; v.Add(new Vector3(Mathf.Cos(a), y / (float)m, Mathf.Sin(a))); uv.Add(new Vector2(i / (float)n, y / (float)m)); }
            for (int y = 0; y < m; y++) for (int i = 0; i < n; i++) { int a = y * (n + 1) + i, b = a + n + 1; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); } var ms = new Mesh { hideFlags = HideFlags.DontSave }; ms.SetVertices(v); ms.SetUVs(0, uv); ms.SetTriangles(t, 0); ms.bounds = Huge; return ms;
        }

        void LateUpdate()
        {
            var w = WeatherSystem.I; var sky = SkyDriver.I; if (w == null || sky == null || _near == null) return; float dt = Time.deltaTime, rain = w.localRain;
            var vel = SkyDriver.WindDir * (w.WindMps * Mathf.Lerp(.38f, .62f, w.gust)) + Vector3.down * Mathf.Lerp(6.5f, 9f, rain); _offset += vel * dt;
            for (int k = 0; k < 3; k++) if (Mathf.Abs(_offset[k]) > 9360) _offset[k] %= 9360; // 9360 為兩個雨盒尺寸的公倍數，換算時不會跳動
            _drip = rain > .1f ? Smooth.To(_drip, 1, 4, dt) : Mathf.MoveTowards(_drip, 0, dt / 90f); if (w.wetness < .02f) _drip = Mathf.Min(_drip, .05f * w.wetness);
            float night = sky.NightAmount, lum = Mathf.Max(.012f, .50f * sky.RainLight) * Mathf.Lerp(1.15f, .9f, w.state.gloom); var tint = Color.Lerp(new Color(.90f, .96f, 1f), new Color(.75f, .85f, 1f), night);
            Shader.SetGlobalVector(Off, _offset); Shader.SetGlobalVector(Vel, new Vector4(vel.x, vel.y, vel.z, Mathf.Lerp(.13f, .26f, rain))); Shader.SetGlobalVector(Amb, tint * lum); Shader.SetGlobalVector(P, new Vector4(Mathf.Pow(rain, .8f), _drip, Mathf.Repeat(Time.time, 3600), sky.lightning * .8f)); Shader.SetGlobalMatrix(L2W, raft.localToWorldMatrix);
            int n = 0; foreach (var f in FireSource.All) if (n < 8 && f.Amount > .01f) { var p = f.lamp.transform.position; _fires[n++] = new Vector4(p.x, p.y, p.z, f.lamp.intensity); } while (n < 8) _fires[n++] = Vector4.zero; Shader.SetGlobalVectorArray(Fire, _fires);
            bool on = rain > .012f; _near.r.enabled = _mid.r.enabled = _splash.r.enabled = on; _drips.r.enabled = _drip > .02f;
            float slant = -Vector3.Dot(vel, cam.transform.right) / Mathf.Max(1, -vel.y); // 視線方向的傾斜
            for (int i = 0; i < 3; i++) { var l = _rings[i]; l.r.enabled = on; if (!on) continue; float R = i == 0 ? 15 : i == 1 ? 30 : 62; l.b.SetVector(Veil, new Vector4(R, R * 1.7f, rain * (i == 0 ? .10f : i == 1 ? .15f : .24f), i == 0 ? 1500 : i == 1 ? 1700 : 1900)); l.b.SetVector(Arc, Vector4.zero); l.b.SetVector(Flow, new Vector4(-vel.y, slant, i == 0 ? .8f : i == 1 ? 1.5f : 3f, 0)); l.b.SetVector(VCol, (Vector4)(tint * lum) + new Vector4(1, 1, 1, 0) * sky.lightning * .3f + new Vector4(0, 0, 0, .55f - (tint * lum).a)); l.r.SetPropertyBlock(l.b); }
            // 遠方雨幕：從上風處推近
            float ap = w.curtain, show = Mathf.Clamp01(ap * 8) * Mathf.Clamp01((w.state.rain - .05f) * 6) * (1 - .55f * rain); float up = Mathf.Atan2(-SkyDriver.WindDir.z, -SkyDriver.WindDir.x); var vc = Color.Lerp(new Color(.006f, .008f, .011f), new Color(.30f, .34f, .37f), sky.RainLight) * Mathf.Lerp(1.1f, .8f, w.state.gloom);
            for (int i = 0; i < 3; i++) { var l = _wall[i]; l.r.enabled = show > .01f; if (!l.r.enabled) continue; float R = Mathf.Lerp(4200, 160, Mathf.Sqrt(ap)) * (1 + i * .38f); l.b.SetVector(Veil, new Vector4(R, Mathf.Lerp(900, 420, ap), show * .52f, 700)); l.b.SetVector(Arc, new Vector4(up, Mathf.Lerp(.55f, 3.6f, ap * ap) + i * .12f, -6, 0)); l.b.SetVector(Flow, new Vector4(1, .10f, 1, 1)); l.b.SetVector(VCol, new Vector4(vc.r, vc.g, vc.b, 1)); l.r.SetPropertyBlock(l.b); }
        }
    }
}
