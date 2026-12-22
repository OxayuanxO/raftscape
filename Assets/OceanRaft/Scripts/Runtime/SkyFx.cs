using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanRaft
{
    /// 閃電（雲光、主幹、環境補光、延遲雷聲事件）與雨後彩虹。
    [DefaultExecutionOrder(-55)]
    public class SkyFx : MonoBehaviour
    {
        public static SkyFx I { get; private set; }
        public Light boltLight; public Camera cam; public Shader shader;
        /// 雷聲抵達：參數為距離（公尺）與水平方向
        public static event Action<float, Vector3> Thunder;
        Transform _glow, _bolt, _bow; MeshRenderer _gr, _br, _wr; Material _gm, _bm, _wm; Mesh _boltMesh; float _next = 4, _t = 99, _dist, _seed; Vector3 _dir; bool _showBolt; readonly List<(float at, float dist, Vector3 dir)> _pending = new();
        static readonly int Fx = Shader.PropertyToID("_Fx"), Col = Shader.PropertyToID("_FxCol"), Dir = Shader.PropertyToID("_FxDir");
        System.Random _r = new(9); float R(float a, float b) => a + (b - a) * (float)_r.NextDouble();

        void Awake() => I = this;
        void Start()
        {
            _gm = Mat(0, BlendMode.One, BlendMode.One, 2990); _bm = Mat(1, BlendMode.One, BlendMode.One, 2991); _wm = Mat(2, BlendMode.One, BlendMode.One, 2992);
            var q = new Mesh { vertices = new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(-1, 1), new Vector3(1, 1) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, triangles = new[] { 0, 2, 1, 1, 2, 3 }, hideFlags = HideFlags.DontSave }; _gr = Obj("Lightning Glow", q, _gm, out _glow);
            _boltMesh = new Mesh { hideFlags = HideFlags.DontSave }; _boltMesh.MarkDynamic(); _br = Obj("Lightning Bolt", _boltMesh, _bm, out _bolt); _wr = Obj("Rainbow", Dome(), _wm, out _bow); boltLight.enabled = false;
        }
        Material Mat(int mode, BlendMode s, BlendMode d, int queue) { var m = new Material(shader) { hideFlags = HideFlags.DontSave, renderQueue = queue }; m.SetVector(Fx, new Vector4(mode, 0)); m.SetFloat("_Src", (float)s); m.SetFloat("_Dst", (float)d); return m; }
        MeshRenderer Obj(string n, Mesh m, Material mat, out Transform t) { var go = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)); t = go.transform; t.SetParent(transform, false); go.GetComponent<MeshFilter>().sharedMesh = m; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.enabled = false; return r; }
        /// 以 +Z 為軸、半張角 56 度的球冠
        static Mesh Dome() { const int a = 64, b = 24; var v = new List<Vector3>(); var t = new List<int>(); for (int j = 0; j <= b; j++) for (int i = 0; i <= a; i++) { float th = Mathf.Lerp(18, 56, j / (float)b) * Mathf.Deg2Rad, p = i / (float)a * Mathf.PI * 2; v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(p), Mathf.Sin(th) * Mathf.Sin(p), Mathf.Cos(th))); } for (int j = 0; j < b; j++) for (int i = 0; i < a; i++) { int k = j * (a + 1) + i, l = k + a + 1; t.AddRange(new[] { k, l, k + 1, k + 1, l, l + 1 }); } var m = new Mesh { hideFlags = HideFlags.DontSave }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateBounds(); return m; }

        /// 立即產生一次閃電（截圖與測試用）
        public void Strike(float dist = -1, float azimuth = float.NaN)
        {
            _dist = dist > 0 ? dist : R(900, 5200); float az = float.IsNaN(azimuth) ? R(0, 360) : azimuth; _dir = Quaternion.Euler(0, az, 0) * Vector3.forward; _t = 0; _seed = R(0, 50); _showBolt = _r.NextDouble() < .62; BuildBolt(); _pending.Add((Time.time + _dist / 343f, _dist, _dir));
        }

        void BuildBolt()
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>(); float top = Mathf.Min(900, WeatherSystem.I.state.cloudBottom + 80); var side = Vector3.Cross(Vector3.up, _dir).normalized; float width = _dist * .0011f + .5f;
            void Path(Vector3 a, Vector3 b, int n, float jag, float w, float al, int depth)
            {
                var pts = new Vector3[n + 1]; Vector3 off = Vector3.zero; for (int i = 0; i <= n; i++) { float k = i / (float)n; off += (side * R(-1, 1) + _dir * R(-1, 1) * .5f + Vector3.up * R(-.3f, .3f)) * jag; pts[i] = Vector3.Lerp(a, b, k) + off * Mathf.Sin(k * Mathf.PI * .85f + .2f); }
                for (int i = 0; i < n; i++) { var s = Vector3.Cross(pts[i + 1] - pts[i], _dir).normalized * w * Mathf.Lerp(1, .55f, i / (float)n); int o = v.Count; float al2 = al * (depth > 0 ? 1 - i / (float)n * .8f : 1); v.Add(pts[i] - s); v.Add(pts[i] + s); v.Add(pts[i + 1] - s); v.Add(pts[i + 1] + s); uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up); uv.Add(Vector2.one); for (int j = 0; j < 4; j++) c.Add(new Color(1, 1, 1, al2)); t.AddRange(new[] { o, o + 2, o + 1, o + 1, o + 2, o + 3 }); if (depth < 2 && i > 1 && _r.NextDouble() < (depth == 0 ? .30 : .18)) Path(pts[i], pts[i] + side * R(-1, 1) * top * .38f + Vector3.down * R(.10f, .34f) * top, 7, jag * .7f, w * .5f, al * .45f, depth + 1); }
            }
            var basePt = _dir * _dist; Path(basePt + Vector3.up * top + side * R(-160, 160), basePt + side * R(-200, 200) + Vector3.down * 4, 30, top * .020f, width, 1, 0);
            _boltMesh.Clear(); _boltMesh.SetVertices(v); _boltMesh.SetUVs(0, uv); _boltMesh.SetColors(c); _boltMesh.SetTriangles(t, 0); _boltMesh.RecalculateBounds();
        }

        void LateUpdate()
        {
            var w = WeatherSystem.I; var sky = SkyDriver.I; if (w == null || sky == null || _gr == null) return; float dt = Time.deltaTime;
            if (w.current == WeatherKind.Storm && w.localRain > .5f && !CaptureDirector.Active) { _next -= dt; if (_next <= 0) { Strike(); _next = R(4, 19) * (_r.NextDouble() < .2 ? .25f : 1); } }
            for (int i = _pending.Count - 1; i >= 0; i--) if (Time.time >= _pending[i].at) { var p = _pending[i]; _pending.RemoveAt(i); Thunder?.Invoke(p.dist, p.dir); }
            _t += dt; float f = 0; if (_t < 1.1f) { f = Pulse(_t, 0, .10f) + .55f * Pulse(_t, .13f, .07f) + .85f * Pulse(_t, .26f, .16f) + .25f * Pulse(_t, .55f, .25f); f = Mathf.Clamp01(f); }
            if (!GameSettings.Flash) f = 0; float near = Mathf.Lerp(1, .30f, Mathf.InverseLerp(900, 5200, _dist)); sky.lightning = f * near * .18f; bool on = f > .004f; var cp = cam.transform.position; float ev = Mathf.Pow(2, sky.EV);
            _gr.enabled = on; _br.enabled = on && _showBolt; boltLight.enabled = on;
            if (on)
            {
                float g = Mathf.Max(1400, _dist * .75f); _glow.position = new Vector3(cp.x, 0, cp.z) + _dir * _dist + Vector3.up * (420 + _dist * .10f); _glow.rotation = Quaternion.LookRotation(_dir); _glow.localScale = new Vector3(g, g * .62f, 1); _gm.SetVector(Fx, new Vector4(0, f * Mathf.Lerp(.38f, .62f, sky.NightAmount) * Mathf.Lerp(1f, .6f, Mathf.InverseLerp(900, 5200, _dist)), _seed)); _gm.SetVector(Col, new Vector4(.78f, .86f, 1.05f));
                _bolt.position = new Vector3(cp.x, 0, cp.z); _bm.SetVector(Fx, new Vector4(1, f * 9f)); _bm.SetVector(Col, new Vector4(.80f, .86f, 1.1f)); boltLight.transform.rotation = Quaternion.LookRotation(-(_dir + Vector3.up * .55f)); boltLight.intensity = f * near * ev * Mathf.Lerp(1.2f, 5f, sky.NightAmount);
            }
            float el = sky.SunElevation, bow = w.rainbow * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.5f, 7f, el)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(34f, 41f, el))) * (1 - w.state.gloom); _wr.enabled = bow > .01f;
            if (_wr.enabled) { _bow.position = cp; _bow.rotation = Quaternion.LookRotation(-sky.SunDir); _bow.localScale = Vector3.one * 700; _wm.SetVector(Fx, new Vector4(2, bow * .16f)); _wm.SetVector(Dir, -sky.SunDir); _wm.SetVector(Col, Color.Lerp(new Color(1, .82f, .62f), Color.white, Mathf.InverseLerp(3, 22, el))); }
        }
        static float Pulse(float t, float at, float len) { t -= at; return t < 0 ? 0 : Mathf.Min(1, t / .012f) * Mathf.Exp(-t / len * 2.2f); }
    }
}
