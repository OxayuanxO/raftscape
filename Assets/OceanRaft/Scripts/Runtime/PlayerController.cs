using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanRaft
{
    /// 第一人稱玩家。位置以木筏本地座標計算；鏡頭依設定只繼承部分搖晃。
    [DefaultExecutionOrder(100)]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController I { get; private set; }
        public enum Mode { Walk, Move, Anchor, Telescope, Photo }

        public Transform raft; public Camera cam; public WalkMap deck, roof; public FireSource handLamp; public Transform handRoot;
        public Vector2 spawn = new(-.55f, 2.2f); public float spawnYaw = 0;

        const float R = .21f, EyeStand = 1.64f, EyeCrouch = 1.02f;
        public Mode mode { get; private set; }
        public bool OnRoof { get; private set; }
        public Vector3 Local { get; private set; }   // 腳底位置（木筏本地）
        public Vector3 Velocity => new(_vel.x, 0, _vel.y);
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public bool Indoor => !OnRoof && Local.x > -.36f && Local.x < 2.56f && Local.z > -2.56f && Local.z < -.14f;
        public bool Lying => mode == Mode.Anchor && _seat != null && (_seat.kind == ActKind.Bed || _seat.kind == ActKind.Hammock);
        public Interactable Seat => _seat;
        public Interactable Target { get; private set; }
        public float StepPhase { get; private set; }
        public event Action<bool> Step; // true = 室內
        public static bool Driven;      // 自動測試時由腳本操控
        public static bool Hold;        // 載入預熱期間鏡頭交給 Boot
        public Vector2 AutoMove; public bool AutoRun;

        Vector2 _vel; float _eye = EyeStand, _bob, _bobAmp; bool _crouch; Interactable _seat; Vector3 _camLocal; Vector3 _backPos; bool _backRoof;
        Vector3 _from, _mid, _to; float _t, _dur; Action _done; float _yawFrom, _pitchFrom, _yawTo, _pitchTo; bool _turn; float _zoom = 14, _fov; Interactable _door; Vector3 _handVel, _handPos; Quaternion _handRot = Quaternion.identity;

        void Awake() { I = this; Driven = false; Hold = false; }
        void Start()
        {
            Yaw = spawnYaw; Pitch = 2; var p = deck.Nearest(spawn, R); Local = new Vector3(p.x, deck.Floor(p.y), p.y); _fov = GameSettings.Fov; if (handLamp) handLamp.SetNow(false);
            foreach (var a in Interactable.All) if (a.kind == ActKind.Door) _door = a;
        }

        public bool Active => !Hold && (!CaptureDirector.Active || Driven);

        void Update()
        {
            if (!Active) return; float dt = Mathf.Min(Time.deltaTime, .1f); var ui = GameUI.I; bool free = ui == null || !ui.Blocking; var kb = Keyboard.current; var ms = Mouse.current;
            if (mode == Mode.Photo) return;
            if (free && ms != null && !Driven && Cursor.lockState == CursorLockMode.Locked)
            {
                var d = ms.delta.ReadValue() * (.075f * GameSettings.MouseSpeed * Mathf.Clamp(cam.fieldOfView / 62f, .12f, 1.2f)); Yaw = Mathf.Repeat(Yaw + d.x, 360); Pitch = Mathf.Clamp(Pitch + (GameSettings.InvertY ? d.y : -d.y), -86, 86);
            }
            Vector2 wish = Vector2.zero; bool run = false;
            if (free && kb != null && !Driven)
            {
                wish = new Vector2((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0)); run = kb.leftShiftKey.isPressed;
                if (kb.cKey.wasPressedThisFrame && mode == Mode.Walk) _crouch = !_crouch; if (kb.fKey.wasPressedThisFrame) ToggleLamp();
                if (kb.eKey.wasPressedThisFrame) PressE();
            }
            if (Driven) { wish = AutoMove; run = AutoRun; }
            if (mode == Mode.Walk) Walk(wish, run, dt); else if (mode == Mode.Move) MoveTo(dt); else if (wish.sqrMagnitude > .1f && _t > .6f) Leave(); else _t += dt;
            if (mode == Mode.Telescope && ms != null && free && !Driven) _zoom = Mathf.Clamp(_zoom * Mathf.Exp(-ms.scroll.ReadValue().y * .12f), 3.2f, 24);
            PickTarget(free);
        }

        void Walk(Vector2 wish, bool run, float dt)
        {
            if (wish.sqrMagnitude > 1) wish.Normalize(); float speed = _crouch ? .85f : run ? 2.7f : 1.55f, a = Yaw * Mathf.Deg2Rad;
            var dir = new Vector2(wish.x * Mathf.Cos(a) + wish.y * Mathf.Sin(a), -wish.x * Mathf.Sin(a) + wish.y * Mathf.Cos(a));
            _vel = Vector2.Lerp(_vel, dir * speed, 1 - Mathf.Exp(-dt * (wish.sqrMagnitude > 0 ? 9 : 12))); if (_vel.sqrMagnitude < 1e-5f) _vel = Vector2.zero;
            var map = OnRoof ? roof : deck; var p = new Vector2(Local.x, Local.z); int n = Mathf.Max(1, Mathf.CeilToInt(_vel.magnitude * dt / .04f));
            for (int i = 0; i < n; i++) { var q = map.Resolve(p + _vel * dt / n, R); q = Door(p, q); if (map.Distance(q) > R * .6f) p = q; }
            var moved = (p - new Vector2(Local.x, Local.z)) / Mathf.Max(dt, 1e-4f); if (moved.sqrMagnitude < _vel.sqrMagnitude) _vel = Vector2.Lerp(_vel, moved, .5f);
            Local = new Vector3(p.x, map.Floor(p.y), p.y); float sp = moved.magnitude; _bobAmp = Smooth.To(_bobAmp, Mathf.Clamp01(sp / 1.6f), .12f, dt); float prev = StepPhase; StepPhase += sp * dt / (run ? .84f : .66f);
            if (Mathf.Floor(StepPhase) != Mathf.Floor(prev)) Step?.Invoke(Indoor);
            _eye = Smooth.To(_eye, _crouch ? EyeCrouch : EyeStand, .11f, dt);
        }

        /// 關上的門會擋住去路
        Vector2 Door(Vector2 p, Vector2 q)
        {
            if (_door == null || OnRoof || _door.Amount > .55f || q.x < -.1f || q.x > 1.2f) return q; const float z0 = -.14f, z = R + .05f;
            if (p.y >= z0) q.y = Mathf.Max(q.y, z0 + z); else q.y = Mathf.Min(q.y, z0 - z); return q;
        }

        void MoveTo(float dt)
        {
            _t += dt; float q = Mathf.Clamp01(_t / _dur), s = q * q * q * (q * (q * 6 - 15) + 10); var a = Vector3.Lerp(_from, _mid, s); var b = Vector3.Lerp(_mid, _to, s); _camLocal = Vector3.Lerp(a, b, s);
            if (_turn) { Yaw = Mathf.LerpAngle(_yawFrom, _yawTo, s); Pitch = Mathf.Lerp(_pitchFrom, _pitchTo, s); }
            if (q >= 1) { var d = _done; _done = null; d?.Invoke(); }
        }

        void Go(Vector3 to, Vector3 mid, float dur, Vector2? look, Action done)
        {
            _from = CamLocal(); _mid = mid; _to = to; _dur = dur; _t = 0; _done = done; _turn = look.HasValue; _yawFrom = Yaw; _pitchFrom = Pitch; if (look is { } l) { _yawTo = l.x; _pitchTo = l.y; }
            mode = Mode.Move; _vel = Vector2.zero; Target = null;
        }

        Vector3 CamLocal() => mode == Mode.Walk ? Local + Vector3.up * _eye : _camLocal;

        public void Sit(Interactable a)
        {
            _backPos = Local; _backRoof = OnRoof; _seat = a; _crouch = false; _zoom = 14; var from = CamLocal(); var mid = Vector3.Lerp(from, a.viewPos, .55f); mid.y = Mathf.Max(from.y, a.viewPos.y) - .05f;
            Go(a.viewPos, mid, a.kind == ActKind.Telescope ? .7f : 1.3f, a.viewAngles, () => { mode = a.kind == ActKind.Telescope ? Mode.Telescope : Mode.Anchor; _t = 0; _camLocal = a.viewPos; if (a.kind == ActKind.Bed) GameUI.I?.OpenSleep(); });
        }

        public void Leave()
        {
            if (_seat == null || mode == Mode.Move) return; GameUI.I?.CloseSleep(); var map = _backRoof ? roof : deck; var p = map.Nearest(new Vector2(_backPos.x, _backPos.z), R); var foot = new Vector3(p.x, map.Floor(p.y), p.y); var to = foot + Vector3.up * EyeStand; var from = _camLocal; _seat = null;
            Go(to, new Vector3(Mathf.Lerp(from.x, to.x, .4f), Mathf.Max(from.y, to.y) + .02f, Mathf.Lerp(from.z, to.z, .4f)), 1.0f, new Vector2(Yaw, Mathf.Clamp(Pitch, -30, 30)), () => { Local = foot; OnRoof = _backRoof; _eye = EyeStand; mode = Mode.Walk; });
        }

        void Climb(bool up)
        {
            // 梯子在房間左側外牆：下端 x=-1.04，頂端越過屋簷
            var map = up ? roof : deck; var p = map.Nearest(up ? new Vector2(-.22f, -.62f) : new Vector2(-1.30f, -.45f), R); var foot = new Vector3(p.x, map.Floor(p.y), p.y); var to = foot + Vector3.up * EyeStand; var top = new Vector3(-1.02f, up ? 3.7f : 3.75f, -.56f);
            _crouch = false; Go(to, top, 2.6f, new Vector2(up ? 80 : 95, up ? 6 : 22), () => { Local = foot; OnRoof = up; _eye = EyeStand; mode = Mode.Walk; }); GameAudio.I?.Play("rope", raft.TransformPoint(top), .5f);
        }

        public void ToggleLamp() { if (!handLamp) return; handLamp.Toggle(); GameAudio.I?.Play(handLamp.Lit ? "ignite" : "blow", cam.transform.position, .5f); }

        public void PressE()
        {
            if (mode == Mode.Anchor || mode == Mode.Telescope) { if (_t > .3f) Leave(); return; }
            if (mode == Mode.Walk && Target != null) Use(Target);
        }

        public void Use(Interactable a)
        {
            switch (a.kind)
            {
                case ActKind.Seat: case ActKind.Bed: case ActKind.Hammock: case ActKind.RoofSeat: case ActKind.Telescope: Sit(a); break;
                case ActKind.LadderUp: Climb(true); break;
                case ActKind.LadderDown: Climb(false); break;
                default: Activities.I?.Use(a); break;
            }
        }

        void PickTarget(bool free)
        {
            Target = null; if (!free || mode != Mode.Walk) return; var o = cam.transform.position; var f = cam.transform.forward; float best = 1; var zone = OnRoof ? Zone.Roof : Indoor ? Zone.Cabin : Zone.Deck;
            foreach (var a in Interactable.All)
            {
                if (a.zone != Zone.Any && a.zone != zone) continue; if (a.fire != null && a.fire.kind == FireKind.Hand) continue; var d = a.WorldCenter - o; float m = d.magnitude; if (m > a.reach + .35f || m < .05f) continue;
                float ang = Vector3.Angle(f, d), lim = Mathf.Atan2(a.radius, m) * Mathf.Rad2Deg + 2.5f, k = ang / lim * (.7f + .3f * m / a.reach); if (ang < lim && k < best) { best = k; Target = a; }
            }
        }

        void LateUpdate()
        {
            if (!Active || mode == Mode.Photo) return; float dt = Mathf.Min(Time.deltaTime, .1f), sway = GameSettings.Sway; var up = Quaternion.Slerp(Quaternion.identity, raft.rotation, sway);
            // 腳永遠踩在甲板上；身體與視線依搖晃強度保持直立
            Vector3 eye; if (mode == Mode.Walk) { float ph = StepPhase * Mathf.PI; eye = raft.TransformPoint(Local) + up * new Vector3(Mathf.Sin(ph) * .010f * _bobAmp, _eye - Mathf.Abs(Mathf.Cos(ph)) * .018f * _bobAmp + .010f * _bobAmp, 0); } else eye = raft.TransformPoint(_camLocal);
            var rot = up * Quaternion.Euler(Pitch, Yaw, 0); cam.transform.SetPositionAndRotation(eye, rot);
            float want = mode == Mode.Telescope ? _zoom : GameSettings.Fov; _fov = Smooth.To(_fov, want, .10f, dt); cam.fieldOfView = _fov;
            if (SkyDriver.I) SkyDriver.I.indoor = Mathf.MoveTowards(SkyDriver.I.indoor, mode == Mode.Walk ? (Indoor ? 1 : 0) : InCabin(_camLocal) ? 1 : 0, dt / 1.1f);
            if (handRoot) Hand(dt, eye, rot);
        }

        public static bool InCabin(Vector3 l) => l.x > -.36f && l.x < 2.56f && l.z > -2.56f && l.z < -.14f && l.y < 2.3f;

        /// 手提燈籠：延遲跟隨視線，走動時擺動
        void Hand(float dt, Vector3 eye, Quaternion rot)
        {
            bool show = handLamp.Amount > .002f || handLamp.Lit; if (handRoot.gameObject.activeSelf != show) { handRoot.gameObject.SetActive(show); _handRot = rot; } if (!show) return;
            _handRot = Quaternion.Slerp(_handRot, Quaternion.Euler(Mathf.Clamp(Pitch, -35, 40) * .55f, Yaw, 0), 1 - Mathf.Exp(-dt * 9)); float ph = StepPhase * Mathf.PI, lift = Mathf.SmoothStep(-.35f, 0, handLamp.Amount);
            var want = eye + _handRot * new Vector3(.37f + Mathf.Sin(ph) * .012f * _bobAmp, -.07f + lift + Mathf.Abs(Mathf.Sin(ph)) * .012f * _bobAmp, .66f); handRoot.position = want;
            // 鐘擺：以手的加速度推動
            var acc = Vector3.zero; var v = (want - _handPos) / Mathf.Max(dt, 1e-4f); if (_handPos != Vector3.zero && v.magnitude < 12) acc = (v - _handVel) * 2.2f; _handPos = want; _handVel = v.magnitude < 12 ? v : Vector3.zero; acc = Vector3.ClampMagnitude(acc, 6);
            _swing += _swingV * dt; _swingV += (-_swing * 34f - _swingV * 3.2f - new Vector2(acc.x, acc.z) * 1.6f) * dt; _swing = Vector2.ClampMagnitude(_swing, .45f);
            handRoot.rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(-_swing.x, 1, -_swing.y).normalized) * Quaternion.Euler(0, _handRot.eulerAngles.y, 0);
        }
        Vector2 _swing, _swingV;

        public void EnterPhoto() { if (mode == Mode.Move) return; _photoBack = mode; mode = Mode.Photo; Target = null; }
        public void ExitPhoto() { mode = _photoBack; _fov = cam.fieldOfView; }
        Mode _photoBack;

        // ── 自動測試用 ──
        public void Teleport(Vector2 p, float yaw, float pitch, bool toRoof = false) { _seat = null; mode = Mode.Walk; OnRoof = toRoof; var map = toRoof ? roof : deck; p = map.Nearest(p, R); Local = new Vector3(p.x, map.Floor(p.y), p.y); Yaw = yaw; Pitch = pitch; _vel = Vector2.zero; _eye = EyeStand; _crouch = false; }
        public void Look(float yaw, float pitch) { Yaw = yaw; Pitch = pitch; }
        public void SetZoom(float f) => _zoom = f;
    }
}
