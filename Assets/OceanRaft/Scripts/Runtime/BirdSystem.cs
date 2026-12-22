using System;
using UnityEngine;

namespace OceanRaft
{
    /// 海鷗、信天翁、軍艦鳥。以滑翔為主、拍翅為輔；依時間與天氣決定數量，也會有天空完全空曠的時候。
    [DefaultExecutionOrder(50)]
    public class BirdSystem : MonoBehaviour
    {
        public static BirdSystem I { get; private set; }
        public enum State { Off, Flyby, Skim, Circle, Dive, Under, Approach, Perch, Leave }
        [Serializable] public class Bird
        {
            public int species; public Transform tr; public MeshRenderer near, far, perched; public LODGroup lods;
            [NonSerialized] public State st; [NonSerialized] public Vector3 pos, vel, a, b; [NonSerialized] public float t, life, seed, bank, phase, flap, tuck, r, h, dir, burst, call, yaw; [NonSerialized] public int perch = -1; [NonSerialized] public bool sitting;
        }

        public Bird[] birds; public Vector4[] shape; public Transform raft; public Camera cam; public Vector3[] perches; public float[] perchYaw;
        static readonly float[] Speed = { 8.5f, 13f, 9.5f }, Turn = { 62f, 34f, 48f }, Freq = { 2.9f, 1.55f, 2.0f }, GlideA = { .11f, .05f, .24f }, GlideB = { -.20f, -.09f, -.38f };
        static readonly int Pose = Shader.PropertyToID("_BirdPose"), Shape = Shader.PropertyToID("_BirdShape");
        MaterialPropertyBlock _mpb; float _next = 6, _clock; bool[] _used; bool _preview, _manual; System.Random _rng;

        void Awake() { I = this; _mpb = new MaterialPropertyBlock(); _rng = new System.Random(); _clock = (float)_rng.NextDouble() * 900; _used = new bool[perches.Length]; foreach (var b in birds) { b.st = State.Off; b.tr.gameObject.SetActive(false); b.perch = -1; } CaptureDirector.Command += Cmd; _manual = CaptureDirector.Active; }
        void OnDestroy() => CaptureDirector.Command -= Cmd;
        float R(float a, float b) => a + (b - a) * (float)_rng.NextDouble();
        public int Count { get { int n = 0; foreach (var b in birds) if (b.st != State.Off) n++; return n; } }

        void Cmd(string c)
        {
            if (!c.StartsWith("birds ")) return; var p = c.Split(' '); int n = p.Length > 2 ? int.Parse(p[2]) : 6; _manual = p[1] != "auto";
            switch (p[1])
            {
                case "cam": { int sp = int.Parse(p[2]); _follow = null; foreach (var b in birds) if (b.species == sp && b.st != State.Off && !b.sitting) { _follow = b; break; } _off = new Vector3(float.Parse(p[3]), float.Parse(p[4]), float.Parse(p[5])); break; }
                case "nocam": _follow = null; break;
                case "none": foreach (var b in birds) Off(b); break;
                case "circle": Circle(0, n / 2 + n % 2); Circle(2, n / 2); break;
                case "flyby": Flyby(0, n, 80); break;
                case "flybyfar": Flyby(2, n, 150); break;
                case "skim": for (int i = 0; i < n; i++) Skim(); break;
                case "perch": for (int i = 0; i < n; i++) { var b = Free(0); if (b == null) break; Circling(b, 16, 9); ToPerch(b); if (b.perch < 0) { Off(b); break; } b.pos = PerchPos(b); Land(b); } break;
                case "dive": { var b = Free(0); if (b != null) { Circling(b, 16, 14); b.pos = cam.transform.position + cam.transform.forward * 17 + Vector3.up * 11; Dive(b, cam.transform.position + cam.transform.forward * 21); } break; }
            }
        }

        public void Preview(bool on)
        {
            _preview = on; if (!on) { foreach (var b in birds) Off(b); return; } int k = 0;
            foreach (var b in birds) { b.tr.gameObject.SetActive(true); b.st = State.Circle; b.pos = cam.transform.position + cam.transform.forward * (5 + k * 6) + cam.transform.right * (k % 5 - 2) * 2; b.tr.position = b.pos; if (b.perched) b.perched.enabled = k % 3 == 0; Push(b, 0, 0, 0, 0); k++; }
        }

        /// 依時間與天氣想要的數量；慢速雜訊讓天空有時完全空曠
        int Want()
        {
            var sky = SkyDriver.I; var w = WeatherSystem.I; float h = GameClock.I.hour, e = sky.SunElevation; float day = Mathf.InverseLerp(-7, 0, e); if (day <= 0) return 0;
            float edge = Mathf.Max(1 - Mathf.Abs(h - 6.3f) / 1.5f, 1 - Mathf.Abs(h - 17.6f) / 1.6f), k = Mathf.PerlinNoise(_clock * .0062f, 3.3f); float n = Mathf.Lerp(6.5f, 12f, Mathf.Clamp01(edge * 1.4f)) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.27f, .52f, k + Mathf.Max(0, edge) * .16f));
            n *= day * (1 - Mathf.Clamp01(w.state.gloom * 1.15f)) * (1 - .5f * Mathf.InverseLerp(9, 18, w.WindMps)); return Mathf.RoundToInt(Mathf.Min(12, n));
        }

        Bird Free(int sp) { foreach (var b in birds) if (b.species == sp && b.st == State.Off) return b; return null; }
        void On(Bird b, State s) { b.st = s; b.t = 0; b.seed = R(0, 100); b.phase = R(0, 6); b.flap = 0; b.tuck = 0; b.bank = 0; b.burst = R(1, 7); b.call = R(4, 26); b.sitting = false; if (b.perched) b.perched.enabled = false; b.near.enabled = b.far.enabled = true; b.lods.enabled = true; b.tr.gameObject.SetActive(true); }
        void Off(Bird b) { b.st = State.Off; b.tr.gameObject.SetActive(false); FreePerch(b); }
        void FreePerch(Bird b) { if (b.perch >= 0) _used[b.perch] = false; b.perch = -1; }

        void Flyby(int sp, int n, float close = -1)
        {
            float az = R(0, 360), dist = R(230, 380), pass = close > 0 ? close : R(45, 190), h = R(9, 46); if (close > 0) az = cam.transform.eulerAngles.y + 180 + 90; var right = Quaternion.Euler(0, az, 0) * Vector3.forward; var side = Quaternion.Euler(0, az + (R(0, 1) < .5f && close < 0 ? 90 : -90), 0) * Vector3.forward; if (close > 0) { dist = 40; side = cam.transform.forward; side.y = 0; side.Normalize(); }
            for (int i = 0; i < n; i++) { var b = Free(sp); if (b == null) break; On(b, State.Flyby); int row = (i + 1) / 2; float s = i % 2 == 0 ? 1 : -1; b.pos = right * (dist + row * R(3.2f, 5.5f)) + side * (pass + s * row * R(2.6f, 4.4f)) + Vector3.up * (h + R(-2.5f, 2.5f)); b.a = -right; b.h = h + R(-2, 2); b.vel = b.a * Speed[sp]; b.life = 160; }
        }

        void Skim() { var b = Free(1) ?? Free(0); if (b == null) return; On(b, State.Skim); float az = _manual ? cam.transform.eulerAngles.y + R(-28, 28) : R(0, 360); var d = Quaternion.Euler(0, az, 0) * Vector3.forward; b.pos = d * (_manual ? R(22, 48) : R(170, 260)) + Vector3.up * 4; b.r = R(38, 110); b.dir = R(0, 1) < .5f ? 1 : -1; b.vel = Vector3.Cross(Vector3.up, d) * Speed[1] * b.dir; b.life = R(90, 210); }

        void Circling(Bird b, float r, float h) { On(b, State.Circle); float a = R(0, 6.28f); b.r = r; b.h = h; b.dir = R(0, 1) < .5f ? 1 : -1; b.a = new Vector3(R(-10, 10), 0, R(-10, 10)); b.pos = b.a + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r + Vector3.up * h; b.vel = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * Speed[b.species] * b.dir; b.life = R(70, 190); }
        void Circle(int sp, int n) { float r = R(14, 30), h = sp == 2 ? R(22, 42) : R(9, 22); for (int i = 0; i < n; i++) { var b = Free(sp); if (b == null) return; Circling(b, r * R(.8f, 1.25f), h + R(-3, 5)); if (!_manual) { var o = b.pos.normalized; o.y = 0; b.pos += o * R(150, 210) + Vector3.up * 12; b.vel = -o * Speed[sp]; } } }

        void Dive(Bird b, Vector3 at) { b.st = State.Dive; b.t = 0; b.b = at; }
        void ToPerch(Bird b)
        {
            int n = perches.Length, s = _rng.Next(n); for (int k = 0; k < n; k++) { int i = (s + k) % n; if (_used[i]) continue; if (!_manual && PlayerNear(raft.TransformPoint(perches[i]), 6)) continue; _used[i] = true; b.perch = i; b.st = State.Approach; b.t = 0; return; }
        }
        Vector3 PerchPos(Bird b) => raft.TransformPoint(perches[b.perch]);
        void Land(Bird b) { b.st = State.Perch; b.t = 0; b.life = R(25, 130); b.sitting = true; b.yaw = perchYaw[b.perch] + R(-40, 40); b.near.enabled = b.far.enabled = false; b.lods.enabled = false; b.perched.enabled = true; }
        bool PlayerNear(Vector3 p, float d) => (cam.transform.position - p).sqrMagnitude < d * d;
        void TakeOff(Bird b, bool scared)
        {
            var p = b.pos; FreePerch(b); On(b, State.Leave); b.pos = p + Vector3.up * .15f; var o = p - cam.transform.position; o.y = 0; if (!scared || o.sqrMagnitude < .01f) o = SkyDriver.WindDir * -1; o = Quaternion.Euler(0, R(-35, 35), 0) * o.normalized; b.a = o; b.vel = o * 3 + Vector3.up * 2.2f; b.flap = 1; b.h = R(14, 30); b.life = 60; GameAudio.I?.Play("wings", p, .9f); if (R(0, 1) < .6f) GameAudio.I?.Play("gull", p, .7f);
        }

        void Update()
        {
            if (_preview || !Boot.Done && !CaptureDirector.Active) return; float dt = Mathf.Min(Time.deltaTime, .06f); if (dt <= 0) return; _clock += Time.deltaTime;
            if (!_manual && (_next -= dt) <= 0)
            {
                _next = R(5, 16); int want = Want(), have = Count; if (have < want)
                {
                    int room = want - have; float r = R(0, 1); float windy = Mathf.InverseLerp(6, 14, WeatherSystem.I.WindMps); if (r < .34f && room >= 3) Flyby(R(0, 1) < .7f ? 0 : 2, Mathf.Min(room, _rng.Next(3, 9))); else if (r < .34f + .22f + .2f * windy) Skim(); else Circle(R(0, 1) < .66f ? 0 : 2, Mathf.Min(room, _rng.Next(1, 4)));
                }
                else if (have > want + 1) foreach (var b in birds) if (b.st == State.Circle || b.st == State.Skim || b.st == State.Perch) { b.life = Mathf.Min(b.life, b.t + R(2, 14)); break; }
            }
            foreach (var b in birds) if (b.st != State.Off) Step(b, dt);
        }

        Bird _follow; Vector3 _off; // 測試用跟拍鏡頭
        void LateUpdate() { if (_follow == null || _follow.st == State.Off) return; var f = new Vector3(_follow.vel.x, 0, _follow.vel.z).normalized; var o = Quaternion.LookRotation(f) * _off; cam.transform.position = _follow.tr.position + o; cam.transform.LookAt(_follow.tr.position); }

        void Step(Bird b, float dt)
        {
            b.t += dt; int s = b.species; float sp = Speed[s], tuck = 0, effort = 0; Vector3 want = b.vel; var P = b.pos; float n1 = Smooth.Noise(b.t * .11f, b.seed), n2 = Smooth.Noise(b.t * .23f, b.seed + 31); float turn = Turn[s];
            switch (b.st)
            {
                case State.Flyby: want = Quaternion.Euler(0, n1 * 13, 0) * b.a * sp * 1.08f; want.y = (b.h + n2 * 3 - P.y) * .35f; if (b.t > 12 && Vector3.Dot(P, b.a) > 260) { Off(b); return; } break;
                case State.Skim:
                {
                    // 動態滑翔：貼著浪面加速，迎風爬升、傾斜轉彎，再滑回浪谷
                    float q = b.t * .42f + b.seed, up = Mathf.Pow(.5f + .5f * Mathf.Sin(q), 2.2f), sea = RaftBuoyancy.WaterHeight(P + b.vel * .35f), hh = sea + (s == 1 ? .75f : .45f) + up * (s == 1 ? 8.5f : 4f); var flat = new Vector3(P.x, 0, P.z); float d = flat.magnitude; var tan = Vector3.Cross(Vector3.up, flat / Mathf.Max(d, 1)) * b.dir; want = (tan + flat / Mathf.Max(d, 1) * Mathf.Clamp((b.r + n1 * 40 - d) / 34, -1.1f, 1.1f)).normalized; want = Quaternion.Euler(0, Mathf.Sin(q + .9f) * 48, 0) * want * sp * Mathf.Lerp(1.18f, .82f, up); want.y = Mathf.Clamp((hh - P.y) * 1.1f, -5f, 4.2f); turn *= 1.35f;
                    if (b.t > b.life) { b.st = State.Leave; b.t = 0; b.a = flat.normalized; b.h = 10; b.life = 80; } break;
                }
                case State.Circle:
                {
                    var c = b.a + new Vector3(n1 * 9, 0, n2 * 9); var f = P - c; f.y = 0; float d = Mathf.Max(f.magnitude, .5f); var tan = Vector3.Cross(Vector3.up, f / d) * b.dir; want = (tan - f / d * Mathf.Clamp((d - b.r) / (b.r * .7f), -1, 1.3f)).normalized * sp * (.92f + .1f * n2); want.y = Mathf.Clamp((b.h + n2 * 4 - P.y) * .4f, -2.4f, 1.5f);
                    if (b.t > b.life) { b.st = State.Leave; b.t = 0; b.a = Quaternion.Euler(0, R(-60, 60), 0) * new Vector3(b.vel.x, 0, b.vel.z).normalized; b.h += 8; b.life = 80; }
                    else if (!_manual && s != 1 && d < b.r * 1.6f && P.sqrMagnitude < 3600) { float roll = R(0, 1); if (s == 0 && roll < dt * .022f) Dive(b, new Vector3(P.x, 0, P.z) + new Vector3(b.vel.x, 0, b.vel.z).normalized * R(7, 13)); else if (s == 0 && roll < dt * .034f && WeatherSystem.I.WindMps < 13 && WeatherSystem.I.localRain < .1f) ToPerch(b); }
                    break;
                }
                case State.Dive:
                {
                    var raftClear = new Vector2(b.b.x, b.b.z); if (raftClear.magnitude < 8.5f) { raftClear = raftClear.sqrMagnitude < .1f ? Vector2.right * 8.5f : raftClear.normalized * 8.5f; b.b.x = raftClear.x; b.b.z = raftClear.y; }
                    float sea = RaftBuoyancy.WaterHeight(P); var tgt = b.b; tgt.y = sea - .6f; float k = Mathf.SmoothStep(0, 1, b.t / .8f); want = (tgt - P).normalized * Mathf.Lerp(sp, 16, k); tuck = k; turn = 210; if (P.y < sea + .02f) { b.st = State.Under; b.t = 0; b.near.enabled = b.far.enabled = false; b.lods.enabled = false; Activities.I?.SplashAt(new Vector3(P.x, sea, P.z), 46); GameAudio.I?.Play("splash", P, .9f); b.vel *= .2f; } if (b.t > 7) { b.st = State.Circle; b.t = 0; } break;
                }
                case State.Under: if (b.t > .9f) { b.near.enabled = b.far.enabled = true; b.lods.enabled = true; float sea = RaftBuoyancy.WaterHeight(P); b.pos.y = sea + .12f; b.st = State.Leave; b.t = 0; b.life = 0; b.a = new Vector3(b.vel.x, 0, b.vel.z).normalized; if (b.a.sqrMagnitude < .1f) b.a = Vector3.forward; b.vel = b.a * 2.4f + Vector3.up * 2.4f; b.h = R(12, 20); Activities.I?.SplashAt(b.pos, 16); } return;
                case State.Approach:
                {
                    var g = PerchPos(b); var d = g + Vector3.up * .05f - P; float m = d.magnitude; if (!_manual && PlayerNear(g, 3.6f)) { FreePerch(b); b.st = State.Circle; break; } var aim = m > 9 ? d + Vector3.up * 1.6f : d; want = aim.normalized * Mathf.Clamp(m * .85f, 1.3f, sp); turn = m < 9 ? 190 : 85; effort = m < 7 ? 1 : 0; if (m < .28f) { b.pos = g; Land(b); return; } if (b.t > 60) { FreePerch(b); b.st = State.Circle; b.t = 0; } break;
                }
                case State.Perch:
                {
                    b.pos = PerchPos(b); float look = Smooth.Noise(b.t * .19f, b.seed) * 34; b.tr.SetPositionAndRotation(b.pos, raft.rotation * Quaternion.Euler(0, b.yaw + Mathf.Round(look / 9) * 9 * .5f + look * .5f, 0)); if ((b.call -= dt) < 0) { b.call = R(14, 50); GameAudio.I?.Play("gull", b.pos, .5f); }
                    if (PlayerNear(b.pos, 3.4f) && !_manual) TakeOff(b, true); else if (b.t > b.life || WeatherSystem.I.localRain > .15f || SkyDriver.I.SunElevation < -5) TakeOff(b, false); return;
                }
                case State.Leave: want = Quaternion.Euler(0, n1 * 16, 0) * b.a * sp; want.y = Mathf.Clamp((b.h - P.y) * .5f, -1.5f, 3.2f); if (b.t < 2.2f) effort = 1; if (b.life == 0 && b.t > 6) { b.st = State.Circle; b.t = 0; b.life = R(40, 120); b.r = R(15, 32); b.a = Vector3.zero; } else if (b.life > 0 && new Vector2(P.x, P.z).magnitude > 330) { Off(b); return; } break;
            }
            // 轉向、傾斜與速度
            var h0 = new Vector3(b.vel.x, 0, b.vel.z); var nd = Vector3.RotateTowards(b.vel.sqrMagnitude < .01f ? want : b.vel.normalized, want.normalized, turn * Mathf.Deg2Rad * dt, 0); float v = Smooth.To(b.vel.magnitude, want.magnitude, .7f, dt); b.vel = nd * v; b.pos += b.vel * dt; if (b.st != State.Dive) b.pos.y = Mathf.Max(b.pos.y, .35f + (b.pos.y < 5 ? RaftBuoyancy.WaterHeight(b.pos) : -9));
            float yr = Vector3.SignedAngle(h0, new Vector3(b.vel.x, 0, b.vel.z), Vector3.up) * Mathf.Deg2Rad / dt; b.bank = Smooth.To(b.bank, Mathf.Clamp(Mathf.Atan(v * yr / 9.81f) * Mathf.Rad2Deg * 1.15f, -66, 66), .28f, dt);
            // 拍翅：爬升或速度不足時才拍，其餘時間滑翔，偶爾連拍幾下
            b.burst -= dt; if (b.burst < -R(.9f, 2.4f)) b.burst = s == 1 ? R(14, 40) : R(3.5f, 11); effort = Mathf.Max(effort, Mathf.Clamp01((b.vel.y - .7f) * .7f)); if (b.burst < 0 && b.st != State.Dive) effort = Mathf.Max(effort, s == 1 ? .45f : .75f); if (b.st == State.Dive) effort = 0; if (s == 1 && b.st == State.Skim) effort *= .25f;
            b.flap = Smooth.To(b.flap, effort, .22f, dt); b.tuck = Smooth.To(b.tuck, tuck, .15f, dt); b.phase += dt * Freq[s] * Mathf.PI * 2 * (.82f + .3f * b.flap); float ph = b.phase, sn = Mathf.Sin(ph); float A = b.flap * (s == 1 ? .52f : .66f);
            float a1 = GlideA[s] + A * (sn * .92f + .10f) + Smooth.Noise(b.t * .9f, b.seed + 7) * .025f, a2 = GlideB[s] + A * .85f * Mathf.Sin(ph - 1.05f) - A * .12f; a1 = Mathf.Lerp(a1, .62f, b.tuck); a2 = Mathf.Lerp(a2, -.95f, b.tuck); float sweep = b.tuck * 1.15f + b.flap * .10f * (1 - sn), twist = -A * .35f * Mathf.Cos(ph);
            float bob = A * -.045f * Mathf.Sin(ph) * shape[s].y * 3; var fw = b.vel.sqrMagnitude > .01f ? b.vel.normalized : Vector3.forward; if (b.st != State.Dive) { fw.y = Mathf.Clamp(fw.y, -.6f, .6f); if (b.st == State.Approach) fw.y += .25f; } b.tr.SetPositionAndRotation(b.pos + Vector3.up * bob, Quaternion.LookRotation(fw) * Quaternion.Euler(0, 0, -b.bank)); Push(b, a1, a2, sweep, twist);
            if ((b.call -= dt) < 0) { b.call = R(9, 40); if (s == 0 && P.sqrMagnitude < 90 * 90) GameAudio.I?.Play("gull", P, .8f); else if (s == 2 && P.sqrMagnitude < 2500 && R(0, 1) < .3f) GameAudio.I?.Play("frigate", P, .4f); }
        }

        void Push(Bird b, float a1, float a2, float sweep, float twist) { _mpb.SetVector(Pose, new Vector4(a1, a2, sweep, twist)); _mpb.SetVector(Shape, shape[b.species]); b.near.SetPropertyBlock(_mpb); b.far.SetPropertyBlock(_mpb); if (b.perched) { _mpb.SetVector(Shape, Vector4.zero); b.perched.SetPropertyBlock(_mpb); } }
    }
}
