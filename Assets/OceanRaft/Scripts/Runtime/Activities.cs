using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft
{
    /// 木筏上的日常活動：開門窗、點燈、升降帆、釣魚、烤魚、裝水、澆菜。
    [DefaultExecutionOrder(110)]
    public class Activities : MonoBehaviour
    {
        public static Activities I { get; private set; }
        public Transform raft; public Vector3 rodTip; public LineRenderer line; public Transform bobber, caught, can; public Transform[] grillFish; public Light coalLight; public ParticleSystem smoke, drops, splash; public Transform barrelWater; public float barrelLow = .28f, barrelHigh = .73f;

        public int fish { get; private set; }
        public int canWater { get; private set; } = 1;
        public float barrel { get; private set; } = .78f;
        enum Fish { Idle, Cast, Wait, Bite, Reel }
        Fish _f; float _t, _until; Vector3 _bobPos, _castTo; readonly float[] _cook = new float[4]; MaterialPropertyBlock _mpb; float _dropT; Interactable _planter; float _heat; bool _gotFish;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void Awake() { I = this; _mpb = new MaterialPropertyBlock(); }
        void Start() { bobber.gameObject.SetActive(false); caught.gameObject.SetActive(false); line.enabled = false; foreach (var g in grillFish) g.gameObject.SetActive(false); }

        // 水壺：澆菜時飛到菜圃上方傾斜出水，裝水時浸入雨水桶，再放回原位
        int _canMode; float _canT; Vector3 _canHome, _canAt; Quaternion _canRot; bool _canInit;
        void Can(float dt)
        {
            if (!can) return; if (!_canInit) { _canInit = true; _canHome = can.localPosition; _canRot = can.localRotation; } if (_canMode == 0) return; _canT += dt; const float go = .7f, back = .8f; float hold = _canMode == 1 ? 2.5f : 1.8f, k = _canT < go ? Mathf.SmoothStep(0, 1, _canT / go) : _canT < go + hold ? 1 : Mathf.SmoothStep(1, 0, (_canT - go - hold) / back), h = Mathf.Clamp01((_canT - go) / hold);
            Vector3 p = _canAt; Quaternion r = Quaternion.Euler(0, 90, 0); if (_canMode == 1) { p += new Vector3(.34f, .40f, Mathf.Lerp(-.28f, .28f, Mathf.SmoothStep(0, 1, h))); r *= Quaternion.Euler(-40 * k, 0, 0); } else { float dip = Mathf.Sin(h * Mathf.PI); p.y = Mathf.Lerp(.92f, barrelWater.localPosition.y - .10f, dip); r *= Quaternion.Euler(24 * dip, 0, 0); }
            can.localPosition = Vector3.Lerp(_canHome, p, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * .22f); can.localRotation = Quaternion.Slerp(_canRot, r, k);
            if (_canMode == 1) { var f = can.TransformDirection(new Vector3(0, .12f, -1)); drops.transform.SetPositionAndRotation(can.TransformPoint(new Vector3(0, .165f, -.222f)), Quaternion.LookRotation(f)); bool on = _canT > go && _canT < go + hold; if (on != drops.isEmitting) { if (on) drops.Play(); else drops.Stop(true, ParticleSystemStopBehavior.StopEmitting); } }
            if (_canT > go + hold + back) { _canMode = 0; can.localPosition = _canHome; can.localRotation = _canRot; }
        }

        static string Nm(Interactable a) => a.label;
        public string Prompt(Interactable a)
        {
            switch (a.kind)
            {
                case ActKind.Door: return a.on ? "關門" : "開門";
                case ActKind.Window: return a.on ? "關上木窗" : "推開木窗";
                case ActKind.Fire: return a.fire.Lit ? "熄滅" + Nm(a) : !a.fire.sheltered && WeatherSystem.I.localRain > .45f ? Nm(a) + "　雨太大，點不著" : "點燃" + Nm(a);
                case ActKind.Seat: return "坐下看海";
                case ActKind.RoofSeat: return "坐在屋頂";
                case ActKind.Bed: return "躺下休息";
                case ActKind.Hammock: return "躺上吊床";
                case ActKind.Telescope: return "使用望遠鏡";
                case ActKind.Chest: return a.on ? "蓋上儲物箱" : "打開儲物箱";
                case ActKind.Sail: return a.cloth.furled ? "升起船帆" : "收起船帆";
                case ActKind.LadderUp: return "爬上屋頂";
                case ActKind.LadderDown: return "爬下梯子";
                case ActKind.Fishing: return _f == Fish.Idle ? "拋竿釣魚" : _f == Fish.Bite ? "有魚上鉤了，快收線" : "收線";
                case ActKind.Grill: { int r = Ready(); return r >= 0 ? "拿起烤好的魚" : fish > 0 && Free() >= 0 ? $"放上一條魚（還有 {fish} 條）" : Cooking() ? "魚還在烤" : "烤架　先去釣一條魚"; }
                case ActKind.WaterBarrel: return canWater >= 3 ? "水壺已經滿了" : barrel < .06f ? "雨水桶見底了，等下一場雨" : "用水壺裝水";
                case ActKind.Planter: return canWater > 0 ? "澆菜" : "水壺是空的，先去裝水";
            }
            return a.label;
        }

        int Free() { for (int i = 0; i < grillFish.Length; i++) if (_cook[i] <= 0) return i; return -1; }
        int Ready() { for (int i = 0; i < grillFish.Length; i++) if (_cook[i] >= 1) return i; return -1; }
        bool Cooking() { for (int i = 0; i < grillFish.Length; i++) if (_cook[i] > 0) return true; return false; }
        static void Snd(string id, Vector3 p, float v = 1) => GameAudio.I?.Play(id, p, v);
        static void Say(string s) => GameUI.I?.Toast(s);

        public void Use(Interactable a)
        {
            var p = a.WorldCenter;
            switch (a.kind)
            {
                case ActKind.Door: a.on = !a.on; Snd(a.on ? "door_open" : "door_close", p); break;
                case ActKind.Window: a.on = !a.on; Snd("window", p, .8f); break;
                case ActKind.Chest: a.on = !a.on; Snd("chest", p, .8f); break;
                case ActKind.Fire: { bool was = a.fire.Lit; a.fire.Toggle(); if (a.fire.Lit != was) Snd(was ? "blow" : "ignite", p, .7f); break; }
                case ActKind.Sail: a.cloth.furled = !a.cloth.furled; Snd("rope", p); Snd("sail_drop", p + Vector3.up * 2, .8f); break;
                case ActKind.Fishing: Fishing(p); break;
                case ActKind.Grill:
                {
                    int r = Ready(); if (r >= 0) { _cook[r] = 0; grillFish[r].gameObject.SetActive(false); Say("烤魚外皮焦香，配著海風吃完了"); Snd("chest", p, .2f); }
                    else if (fish > 0 && (r = Free()) >= 0) { fish--; _cook[r] = .001f; grillFish[r].gameObject.SetActive(true); Snd("sizzle", p, .8f); Say("把魚放上烤架，大約四十秒就能吃"); }
                    break;
                }
                case ActKind.WaterBarrel: if (_canMode == 0 && canWater < 3 && barrel >= .06f) { _canMode = 2; _canT = 0; _canAt = new Vector3(barrelWater.parent.localPosition.x, 0, barrelWater.parent.localPosition.z); canWater = 3; barrel = Mathf.Max(0, barrel - .09f); Snd("pour", p, .8f); Say("水壺裝滿了，可以澆三次菜"); } break;
                case ActKind.Planter: if (_canMode == 0 && canWater > 0) { canWater--; a.state = 1; _planter = a; _canMode = 1; _canT = 0; _canAt = raft.InverseTransformPoint(p); Snd("watering", p, .8f); } break;
            }
        }

        void Fishing(Vector3 p)
        {
            if (_f == Fish.Idle)
            {
                _f = Fish.Cast; _t = 0; float a = Random.Range(-28f, 28f) * Mathf.Deg2Rad, r = Random.Range(6.5f, 9.5f); var tip = raft.TransformPoint(rodTip); var o = raft.rotation * new Vector3(-Mathf.Cos(a), 0, Mathf.Sin(a)); o.y = 0; _castTo = tip + o.normalized * r; _bobPos = tip; bobber.gameObject.SetActive(true); line.enabled = true; Snd("reel", p, .7f);
            }
            else if (_f != Fish.Reel)
            {
                _gotFish = _f == Fish.Bite; _f = Fish.Reel; _t = 0; Snd("reel", p, .8f); if (_gotFish) { caught.gameObject.SetActive(true); Snd("plop", _bobPos, 1); }
            }
        }

        void Update()
        {
            float dt = Time.deltaTime; var w = WeatherSystem.I; if (w == null) return; _t += dt; var tip = raft.TransformPoint(rodTip);
            switch (_f)
            {
                case Fish.Cast: { float q = Mathf.Clamp01(_t / 1.1f); var to = _castTo; to.y = RaftBuoyancy.WaterHeight(to); _bobPos = Vector3.Lerp(tip, to, q) + Vector3.up * (Mathf.Sin(q * Mathf.PI) * 2.1f); if (q >= 1) { _f = Fish.Wait; _t = 0; _until = Random.Range(7f, 24f); Snd("plop", _bobPos, .7f); Splash(_bobPos, 10); } break; }
                case Fish.Wait: Float(0); if (_t > _until) { _f = Fish.Bite; _t = 0; Snd("plop", _bobPos, .8f); Splash(_bobPos, 14); } break;
                case Fish.Bite: Float(.10f + .07f * Mathf.Sin(_t * 17) * Mathf.Sin(_t * 5.3f)); if (_t > 3.2f) { _f = Fish.Wait; _t = 0; _until = Random.Range(8f, 22f); Say("魚溜走了，再等等"); } break;
                case Fish.Reel: { float q = Mathf.Clamp01(_t / (_gotFish ? 2.2f : 1.3f)); q = q * q * (3 - 2 * q); var to = tip + Vector3.down * .55f; var s = _castTo; s.y = RaftBuoyancy.WaterHeight(s); _bobPos = Vector3.Lerp(s, to, q); if (q >= 1 && _t > (_gotFish ? 3.4f : 1.3f)) { _f = Fish.Idle; bobber.gameObject.SetActive(false); caught.gameObject.SetActive(false); line.enabled = false; if (_gotFish) { fish++; Say(fish == 1 ? "釣到一條鯖魚，可以拿去烤" : $"又釣到一條，現在有 {fish} 條"); } } break; }
            }
            if (_f != Fish.Idle)
            {
                bobber.position = _bobPos; bobber.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.LookRotation(Vector3.forward, (tip - _bobPos).normalized), .35f); if (_gotFish && _f == Fish.Reel) { caught.position = _bobPos + Vector3.down * .24f; caught.rotation = Quaternion.Euler(0, Time.time * 70, -90 + Mathf.Sin(Time.time * 19) * 16); }
                const int n = 18; line.positionCount = n; float len = (tip - _bobPos).magnitude, sag = _f == Fish.Wait ? len * .10f : len * .03f; for (int i = 0; i < n; i++) { float q = i / (n - 1f); line.SetPosition(i, Vector3.Lerp(tip, _bobPos + Vector3.up * .05f, q) + Vector3.down * (sag * 4 * q * (1 - q))); }
            }
            // 烤架
            bool hot = false; for (int i = 0; i < grillFish.Length; i++) if (_cook[i] > 0)
            {
                hot = true; _cook[i] = Mathf.Min(1.6f, _cook[i] + dt / 40f); float c = Mathf.Clamp01(_cook[i]); _mpb.SetColor(BaseColor, Color.Lerp(Color.white, new Color(.50f, .30f, .15f), c * c)); foreach (var r in grillFish[i].GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(_mpb);
            }
            _heat = Mathf.MoveTowards(_heat, hot ? 1 : 0, dt / 3); coalLight.enabled = _heat > .01f; coalLight.intensity = 26 / (4 * Mathf.PI) * _heat * (1 + .25f * Smooth.Noise(Time.time * 2.3f, 41)); var em = smoke.emission; em.rateOverTime = _heat * 7;
            Can(dt);
            // 雨水桶
            barrel = Mathf.Clamp01(barrel + w.localRain * dt / 160f); barrelWater.localPosition = new Vector3(0, Mathf.Lerp(barrelLow, barrelHigh, barrel), 0);
        }

        void Float(float sink) { _castTo += SkyDriver.WindDir * (WeatherSystem.I.WindMps * .004f * Time.deltaTime); var p = _castTo; p.y = Mathf.Lerp(_bobPos.y, RaftBuoyancy.WaterHeight(p) - sink, 1 - Mathf.Exp(-Time.deltaTime * 12)); _bobPos = p; }
        void Splash(Vector3 p, int n) { splash.transform.position = p; splash.Emit(n); }
        public void SplashAt(Vector3 p, int n) => Splash(p, n);
        public bool Sizzling => _heat > .3f && Cooking() && Ready() < 0;
        public void DebugFish(int n) => fish += n;
    }
}
