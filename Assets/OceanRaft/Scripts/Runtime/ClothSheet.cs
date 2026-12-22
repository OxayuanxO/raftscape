using UnityEngine;

namespace OceanRaft
{
    /// 輕量布料（質點彈簧），在木筏本地空間模擬：船帆、三角旗、晾曬的布。
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ClothSheet : MonoBehaviour
    {
        public enum Pin { TopEdge, LeftEdge }
        public Pin pin; public Vector3 a, b; public float drop = 2; public int nx = 16, ny = 14; public float windGain = 1, weight = 1, slack = 1.02f, taper = 1; public Vector2 uvScale = Vector2.one; public Color tint = new(.9f, .9f, .9f, 1);
        public bool tied; public Vector3 tieLeft, tieRight; public float tieLength = 1, tieLengthRight = 1; public LineRenderer ropeLeft, ropeRight; // 帆腳索
        public GameObject furledModel; public bool furled; [Range(0, 1)] public float furl;
        public float Flap { get; private set; } // 給聲音使用
        Vector3[] _p, _q, _n; Mesh _m; Vector3[] _rest; float _rx, _ry; MeshRenderer _r; float _acc; Quaternion _lastRot; Vector3 _lastPos;

        void Start()
        {
            _r = GetComponent<MeshRenderer>(); int N = nx * ny; _p = new Vector3[N]; _q = new Vector3[N]; _rest = new Vector3[N]; var uv = new Vector2[N]; var col = new Color[N]; var tri = new int[(nx - 1) * (ny - 1) * 6];
            for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
                {
                    float u = x / (nx - 1f), v = y / (ny - 1f); int i = y * nx + x; Vector3 p;
                    if (pin == Pin.TopEdge) { var top = Vector3.Lerp(a, b, u); top.y -= Mathf.Sin(u * Mathf.PI) * .012f; p = top + Vector3.down * drop * v + new Vector3(0, 0, .02f * Mathf.Sin(u * 9 + v * 4)); }
                    else { float w = Mathf.Lerp(1, taper, u); p = Vector3.Lerp(a, b, .5f + (v - .5f) * w) + Vector3.Cross((b - a).normalized, Vector3.right) * 0 + LocalWind() * drop * u; }
                    _p[i] = _q[i] = _rest[i] = p; uv[i] = new Vector2(u * uvScale.x, 1 - v * uvScale.y); col[i] = tint;
                }
            int k = 0; for (int y = 0; y < ny - 1; y++) for (int x = 0; x < nx - 1; x++) { int i = y * nx + x; tri[k++] = i; tri[k++] = i + 1; tri[k++] = i + nx; tri[k++] = i + 1; tri[k++] = i + nx + 1; tri[k++] = i + nx; }
            _m = new Mesh { name = name }; _m.MarkDynamic(); _m.vertices = _p; _m.uv = uv; _m.colors = col; _m.triangles = tri; _m.RecalculateNormals(); _m.RecalculateTangents(); GetComponent<MeshFilter>().sharedMesh = _m;
            float width = (b - a).magnitude; _rx = (pin == Pin.TopEdge ? width : drop) / (nx - 1f) * slack; _ry = (pin == Pin.TopEdge ? drop : width) / (ny - 1f) * slack; furl = furled ? 1 : 0; _n = _m.normals; _lastPos = transform.position; _lastRot = transform.rotation;
        }

        Vector3 LocalWind() => transform.InverseTransformDirection(SkyDriver.WindDir).normalized;

        void LateUpdate()
        {
            var w = WeatherSystem.I; if (w == null) return; float dt = Mathf.Min(Time.deltaTime, .05f); furl = Mathf.MoveTowards(furl, furled ? 1 : 0, dt / 4.5f); bool hide = furledModel != null && furl > .985f;
            if (furledModel != null && furledModel.activeSelf != hide) furledModel.SetActive(hide); if (_r.enabled == hide) { _r.enabled = !hide; } if (ropeLeft) ropeLeft.enabled = ropeRight.enabled = !hide; if (hide) { Flap = 0; return; }
            _acc = Mathf.Min(_acc + dt, 3 / 60f); const float h = 1 / 60f; int steps = 0; while (_acc >= h && steps < 3) { Step(h, w); _acc -= h; steps++; }
            if (steps == 0) return; _m.vertices = _p; _m.RecalculateNormals(); _n = _m.normals; _m.RecalculateBounds();
            if (tied && ropeLeft) { Rope(ropeLeft, _p[(ny - 1) * nx], tieLeft, tieLength); Rope(ropeRight, _p[ny * nx - 1], tieRight, tieLengthRight); }
        }

        static readonly Vector3[] Pts = new Vector3[16];
        void Rope(LineRenderer l, Vector3 p, Vector3 q, float len) { float sag = Mathf.Sqrt(Mathf.Max(0, len - (p - q).magnitude)) * .10f + .01f; for (int i = 0; i < 16; i++) { float t = i / 15f; Pts[i] = Vector3.Lerp(p, q, t) + Vector3.down * sag * 4 * t * (1 - t); } l.SetPositions(Pts); }

        void Step(float h, WeatherSystem w)
        {
            float t = Time.time, wind = w.WindMps * windGain; Vector3 dir = LocalWind(), side = Vector3.Cross(Vector3.up, dir), g = transform.InverseTransformDirection(Vector3.down) * 9.81f; float move = 0, damp = Mathf.Exp(-h * 1.1f);
            // 木筏加速度造成的慣性
            var vel = (transform.position - _lastPos) / h; _lastPos = transform.position; var inert = -transform.InverseTransformDirection(vel) * .25f;
            for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
                {
                    int i = y * nx + x; if (Pinned(x, y)) { _p[i] = _rest[i]; _q[i] = _rest[i]; continue; }
                    var p = _p[i]; var v = (p - _q[i]) * damp; float n1 = Smooth.Noise(t * 1.4f + p.x * .9f, p.y * .8f + 3), n2 = Smooth.Noise(t * 3.7f - p.y * 1.7f, p.x * 1.9f + 17);
                    var air = dir * (wind * (1 + n1 * .8f)) + side * (wind * .45f * n2) + Vector3.up * (wind * .22f * n1) - v / h; var nn = _n[i]; float f = Vector3.Dot(nn, air); var acc = g * weight + nn * (f * Mathf.Abs(f) * .16f + f * .5f) / Mathf.Max(.3f, weight) + inert;
                    _q[i] = p; _p[i] = p + Vector3.ClampMagnitude(v, .25f) + acc * h * h; move += v.sqrMagnitude;
                }
            float ry = _ry * Mathf.Lerp(1, .03f, furl);
            for (int it = 0; it < 7; it++)
            {
                for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
                    {
                        int i = y * nx + x; float tp = pin == Pin.LeftEdge ? Mathf.Lerp(1, taper, x / (nx - 1f)) : 1; if (x < nx - 1) Link(i, i + 1, _rx, Pinned(x, y), Pinned(x + 1, y)); if (y < ny - 1) Link(i, i + nx, ry * tp, Pinned(x, y), Pinned(x, y + 1));
                        if (x < nx - 1 && y < ny - 1 && it % 2 == 0) { float dg = Mathf.Sqrt(_rx * _rx + ry * ry * tp * tp) * 1.02f; Limit(i, i + nx + 1, dg, Pinned(x, y)); Limit(i + 1, i + nx, dg, Pinned(x + 1, y)); }
                    }
                if (tied) { Tie((ny - 1) * nx, tieLeft, tieLength + drop * furl); Tie(ny * nx - 1, tieRight, tieLengthRight + drop * furl); }
            }
            Flap = Smooth.To(Flap, Mathf.Clamp01(Mathf.Sqrt(move / (nx * ny)) / h * .35f), .4f, h);
        }

        bool Pinned(int x, int y) => pin == Pin.TopEdge ? y == 0 : x == 0;
        void Link(int i, int j, float r, bool pi, bool pj) { var d = _p[j] - _p[i]; float l = d.magnitude; if (l < 1e-6f) return; float e = (l - r) / l * (l > r ? 1f : .25f); if (pi && pj) return; if (pi) _p[j] -= d * e; else if (pj) _p[i] += d * e; else { _p[i] += d * e * .5f; _p[j] -= d * e * .5f; } }
        void Limit(int i, int j, float r, bool pi) { var d = _p[j] - _p[i]; float l = d.magnitude; if (l <= r || l < 1e-6f) return; float e = (l - r) / l; if (pi) _p[j] -= d * e; else { _p[i] += d * e * .5f; _p[j] -= d * e * .5f; } }
        void Tie(int i, Vector3 q, float L) { var d = _p[i] - q; float l = d.magnitude; if (l > L) _p[i] = q + d * (L / l); }
    }
}
