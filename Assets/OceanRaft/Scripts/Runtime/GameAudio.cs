using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanRaft
{
    /// 分層環境音與單次音效。各層用不同長度的無縫循環交疊，再加上緩慢的隨機起伏，聽不出循環接點。
    [DefaultExecutionOrder(150)]
    public class GameAudio : MonoBehaviour
    {
        public static GameAudio I { get; private set; }
        [Serializable] public class Entry { public string id; public AudioClip[] clips; public float volume = 1, range = 14, pitchVar = .06f; }
        public Entry[] shots, loops; public Camera cam; public Transform raft; public ClothSheet sail;
        public bool muteForCapture;

        enum Bus { Sea, Weather, Life }
        class Layer { public AudioSource a; public AudioLowPassFilter lp; public float vol, cur, seed, drift; public Bus bus; public bool outdoor; public Func<float> want; public Vector3 local; public bool spatial; }
        readonly List<Layer> _layers = new(); readonly List<AudioSource> _pool = new(); readonly List<AudioLowPassFilter> _poolLp = new(); readonly Dictionary<string, Entry> _map = new(); int _p; float _open, _in, _creak = 3, _drip, _gullT; readonly List<Interactable> _openings = new(); AudioSource _ui; float _stepSide;
        public float Interior => _in; public string Report() { var s = ""; foreach (var l in _layers) s += l.a.clip.name + "=" + (l.cur).ToString("0.00") + "@" + (int)l.lp.cutoffFrequency + " "; return s; }

        void Awake() { I = this; foreach (var e in shots) _map[e.id] = e; }
        void OnDestroy() { SkyFx.Thunder -= Thunder; if (PlayerController.I) PlayerController.I.Step -= Footstep; }

        void Start()
        {
            for (int i = 0; i < 14; i++) { var g = new GameObject("Shot"); g.transform.SetParent(transform, false); var a = g.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 1; a.dopplerLevel = 0; a.rolloffMode = AudioRolloffMode.Logarithmic; _pool.Add(a); var lp = g.AddComponent<AudioLowPassFilter>(); lp.cutoffFrequency = 22000; _poolLp.Add(lp); }
            _ui = gameObject.AddComponent<AudioSource>(); _ui.playOnAwake = false; _ui.ignoreListenerPause = true; foreach (var x in Interactable.All) if (x.kind == ActKind.Door || x.kind == ActKind.Window) _openings.Add(x);
            SkyFx.Thunder += Thunder; if (PlayerController.I) PlayerController.I.Step += Footstep; var W = WeatherSystem.I; float Sw() => W.state.swell; float Edge() { var l = raft.InverseTransformPoint(cam.transform.position); float d = Mathf.Min(3f - Mathf.Abs(l.x), 4f - Mathf.Abs(l.z)); return Mathf.Clamp01(1 - Mathf.Max(0, d) / 2.6f) * Mathf.Clamp01(1.4f - Mathf.Max(0, l.y - 1.6f) * .5f); } float Tilt() => RaftBuoyancy.I ? Mathf.Clamp01(RaftBuoyancy.I.AngularVelocity.magnitude * 6f) : 0;
            Add("sea_calm", Bus.Sea, true, () => .30f * (1 - .55f * Mathf.InverseLerp(.8f, 1.6f, Sw())) * (1 + .5f * Edge())); Add("sea_calm2", Bus.Sea, true, () => .22f * (1 - .4f * Mathf.InverseLerp(.9f, 1.6f, Sw()))); Add("sea_mid", Bus.Sea, true, () => .42f * Mathf.InverseLerp(.62f, 1.15f, Sw())); Add("sea_storm", Bus.Sea, true, () => .62f * Mathf.InverseLerp(1.0f, 1.7f, Sw()));
            Add("hull", Bus.Sea, false, () => (.20f + .25f * Edge()) * Mathf.Lerp(.7f, 1.4f, Mathf.InverseLerp(.5f, 1.4f, Sw()))); Add("hull2", Bus.Sea, false, () => (.14f + .16f * Edge()) * Mathf.Lerp(.6f, 1.5f, Mathf.InverseLerp(.5f, 1.4f, Sw())));
            Add("creak", Bus.Sea, false, () => (.10f + .36f * Tilt()) * Mathf.Lerp(.7f, 1.5f, Mathf.InverseLerp(8, 20, W.WindMps)) * (1 + .5f * _in)); Add("creak2", Bus.Sea, false, () => .05f + .30f * Tilt() * Mathf.InverseLerp(5, 18, W.WindMps));
            Add("wind_soft", Bus.Weather, true, () => .26f * Mathf.InverseLerp(1.5f, 9f, W.WindMps) * (1 - .5f * Mathf.InverseLerp(10, 20, W.WindMps))); Add("wind_strong", Bus.Weather, true, () => .70f * Mathf.Pow(Mathf.InverseLerp(7, 22, W.WindMps), 1.2f)); Add("wind_howl", Bus.Weather, true, () => .34f * Mathf.InverseLerp(12, 24, W.WindMps));
            Add("rain_out", Bus.Weather, true, () => .60f * Mathf.Clamp01(W.localRain * 1.1f)); Add("rain_far", Bus.Weather, true, () => .22f * Mathf.Clamp01(Mathf.InverseLerp(.35f, 1, W.curtain)) * Mathf.Clamp01(W.state.rain)); Add("rain_roof", Bus.Weather, false, () => .62f * W.localRain * Under()); Add("drip", Bus.Weather, false, () => .30f * Mathf.Clamp01(W.wetness * 2) * (1 - .6f * W.localRain) * (W.wetness > .55f ? 1 : 0) * Under());
            if (sail) Add("sail", Bus.Weather, true, () => .75f * Mathf.Clamp01(sail.Flap) * Mathf.InverseLerp(3.5f, 14f, W.WindMps), new Vector3(-1.3f, 3.4f, .9f), 9);
            foreach (var f in FireSource.All) { if (f.kind == FireKind.Torch) { var src = f; Add("fire", Bus.Life, false, () => .55f * src.Amount * Mathf.Lerp(.8f, 1.25f, src.Flicker - .5f), raft.InverseTransformPoint(f.flameRoot.position), 2.6f); } }
            foreach (var x in Interactable.All) if (x.kind == ActKind.Grill) Add("sizzle", Bus.Life, false, () => Activities.I && Activities.I.Sizzling ? .5f : 0, raft.InverseTransformPoint(x.WorldCenter), 2.2f);
        }

        /// 在屋頂或雨遮下
        float Under() { var l = raft.InverseTransformPoint(cam.transform.position); return Mathf.Max(_in, l.y < 2.2f && l.x > -.5f && l.x < 2.7f && l.z > -.12f && l.z < 1.4f ? .75f : 0); }

        void Add(string id, Bus bus, bool outdoor, Func<float> want, Vector3 local = default, float min = 0)
        {
            Entry e = null; foreach (var x in loops) if (x.id == id) e = x; if (e == null || e.clips.Length == 0) { Debug.LogWarning("[OceanRaft] 缺少環境音 " + id); return; }
            var g = new GameObject("Loop " + id); bool sp = min > 0; g.transform.SetParent(sp ? raft : transform, false); g.transform.localPosition = sp ? local : Vector3.zero; var a = g.AddComponent<AudioSource>(); a.clip = e.clips[_layers.Count % e.clips.Length]; a.loop = true; a.playOnAwake = false; a.volume = 0; a.spatialBlend = sp ? 1 : 0; a.minDistance = Mathf.Max(min, .1f); a.maxDistance = 60; a.dopplerLevel = 0; a.priority = 32; a.time = UnityEngine.Random.value * a.clip.length * .95f; var lp = g.AddComponent<AudioLowPassFilter>(); lp.cutoffFrequency = 22000; a.Play();
            _layers.Add(new Layer { a = a, lp = lp, vol = e.volume, bus = bus, outdoor = outdoor, want = want, seed = _layers.Count * 7.7f, spatial = sp });
        }

        static float Vol(Bus b) => b == Bus.Sea ? GameSettings.Sea : b == Bus.Weather ? GameSettings.Weather : GameSettings.Life;

        void Update()
        {
            if (!cam || WeatherSystem.I == null) return; float dt = Mathf.Min(Time.unscaledDeltaTime, .1f), t = Time.unscaledTime; AudioListener.volume = Boot.Done ? Mathf.MoveTowards(AudioListener.volume, GameSettings.Master, dt * .6f) : 0; _in = SkyDriver.I ? SkyDriver.I.indoor : 0;
            float op = 0; foreach (var x in _openings) op += x.Amount * (x.kind == ActKind.Door ? .45f : .30f); _open = Smooth.To(_open, Mathf.Clamp01(op), .3f, dt);
            float cut = Mathf.Lerp(22000, Mathf.Lerp(620, 3600, _open), Mathf.Pow(_in, .35f)), gain = Mathf.Lerp(1, Mathf.Lerp(.34f, .66f, _open), _in);
            foreach (var l in _layers)
            {
                float v = Mathf.Max(0, l.want()) * l.vol * (1 + .22f * Smooth.Noise(t * .045f, l.seed)) * (l.outdoor ? gain : 1); l.cur = Smooth.To(l.cur, v, .55f, dt); l.a.volume = Mathf.Clamp01(l.cur * Vol(l.bus)); l.lp.cutoffFrequency = l.outdoor || l.spatial ? cut : 22000; if (!l.spatial) l.a.pitch = 1 + .025f * Smooth.Noise(t * .021f, l.seed + 40);
                bool on = l.cur > .0015f; if (on && !l.a.isPlaying) l.a.UnPause(); else if (!on && l.a.isPlaying) l.a.Pause();
            }
            // 零星的木頭吱嘎：跟著木筏搖擺出現，間隔不固定
            if ((_creak -= dt * (.5f + (RaftBuoyancy.I ? RaftBuoyancy.I.AngularVelocity.magnitude * 14 : 0))) < 0) { _creak = UnityEngine.Random.Range(2.2f, 7f); var d = UnityEngine.Random.insideUnitCircle * 3; Play("creak", raft.TransformPoint(new Vector3(d.x, .1f, d.y * 1.2f)), UnityEngine.Random.Range(.16f, .45f)); }
        }

        void Footstep(bool inside) { var p = PlayerController.I; _stepSide = -_stepSide; Play("step", p.raft.TransformPoint(p.Local), (inside ? .30f : .36f) * Mathf.Clamp(p.Velocity.magnitude / 1.6f, .5f, 1.5f)); }

        public void Play(string id, Vector3 pos, float vol = 1)
        {
            if (!Boot.Done || !_map.TryGetValue(id, out var e) || e.clips.Length == 0) return; _p = (_p + 1) % _pool.Count; var a = _pool[_p]; var lp = _poolLp[_p]; a.transform.position = pos; a.clip = e.clips[UnityEngine.Random.Range(0, e.clips.Length)]; a.pitch = 1 + UnityEngine.Random.Range(-e.pitchVar, e.pitchVar); a.minDistance = e.range * .18f; a.maxDistance = e.range * 12; a.spatialBlend = 1; bool outside = !PlayerController.InCabin(raft.InverseTransformPoint(pos)); lp.cutoffFrequency = outside ? Mathf.Lerp(22000, Mathf.Lerp(1100, 5200, _open), _in) : 22000; bool life = id != "creak" && id != "splash"; a.volume = Mathf.Clamp01(vol * e.volume * (life ? GameSettings.Life : GameSettings.Sea) * (outside ? Mathf.Lerp(1, .6f, _in) : 1)); a.Play();
        }
        public void Ui() { if (_map.TryGetValue("ui", out var e) && e.clips.Length > 0) _ui.PlayOneShot(e.clips[0], .25f * e.volume); }

        /// 雷聲：SkyFx 已依距離延遲（音速 343 m/s），這裡處理遠近的音色與音量
        void Thunder(float dist, Vector3 dir)
        {
            string id = dist < 1700 ? "thunder_near" : "thunder_far"; if (!Boot.Done || !_map.TryGetValue(id, out var e) || e.clips.Length == 0) return; _p = (_p + 1) % _pool.Count; var a = _pool[_p]; var lp = _poolLp[_p]; a.transform.position = cam.transform.position + dir * 30; a.clip = e.clips[UnityEngine.Random.Range(0, e.clips.Length)]; a.pitch = UnityEngine.Random.Range(.86f, 1.04f); a.spatialBlend = .45f; a.minDistance = 40; a.maxDistance = 500; lp.cutoffFrequency = Mathf.Lerp(9000, 700, Mathf.InverseLerp(700, 5500, dist)) * Mathf.Lerp(1, .5f, _in); a.volume = Mathf.Clamp01(Mathf.Lerp(1f, .34f, Mathf.InverseLerp(500, 5000, dist)) * e.volume * GameSettings.Weather * Mathf.Lerp(1, .75f, _in)); a.Play();
        }
    }
}
