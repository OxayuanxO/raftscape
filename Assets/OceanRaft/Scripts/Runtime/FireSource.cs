using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft
{
    public enum FireKind { Torch, Lantern, Cabin, Hand }

    /// 火把與燈籠：流明單位、暖橘色溫、柔和雜訊搖曳、入夜自動點亮、大雨澆熄。
    [DefaultExecutionOrder(-60)]
    public class FireSource : MonoBehaviour
    {
        public static readonly List<FireSource> All = new();
        public FireKind kind; public Light lamp, glint; public float glintGain = 1; public Renderer flame; public ParticleSystem sparks; public Transform flameRoot;
        public float lumen = 200, kelvin = 2000; public bool sheltered = true, castShadow; public string label = "燈籠";
        public bool Lit { get; private set; }
        public float Amount { get; private set; }
        public float Flicker { get; private set; }
        public bool ShadowOff { get; set; } // 同時投影的火光上限 4 盞，由 FireShadows 指派

        HDAdditionalLightData _hd; MaterialPropertyBlock _mpb; Vector3 _base; float _seed, _delay = -1, _rainT, _dryT, _bend; bool _want, _autoPrev, _init, _doused;
        static readonly int Amt = Shader.PropertyToID("_Amount"), Wind = Shader.PropertyToID("_Wind"), Nits = Shader.PropertyToID("_Nits"), Seed = Shader.PropertyToID("_Seed");

        void OnEnable() { All.Add(this); _mpb = new MaterialPropertyBlock(); _hd = lamp.GetComponent<HDAdditionalLightData>(); _seed = Mathf.Repeat(transform.position.x * 13.7f + transform.position.z * 7.3f + (int)kind * 3.1f, 97f); _base = lamp.transform.localPosition; Apply(0); }
        void OnDisable() => All.Remove(this);

        /// 時間被直接跳轉時，讓所有火光立即對上該時刻
        public static void SyncAll() { foreach (var f in All) if (f.kind != FireKind.Hand) f.SetNow(f.WantAuto() && (f.sheltered || WeatherSystem.I.localRain < .42f)); }
        public static void SetAll(bool on) { foreach (var f in All) if (f.kind != FireKind.Hand) f.SetNow(on); }

        public void Toggle() { if (Lit) Extinguish(); else Ignite(); }
        public void Ignite() { if (!sheltered && WeatherSystem.I != null && WeatherSystem.I.localRain > .45f) return; Lit = true; _doused = false; _delay = -1; _rainT = 0; }
        public void Extinguish() { Lit = false; _delay = -1; }
        public void SetNow(bool lit) { Lit = lit; Amount = lit ? 1 : 0; _delay = -1; _init = true; _autoPrev = WantAuto(); }

        bool WantAuto() => kind != FireKind.Hand && SkyDriver.I != null && (SkyDriver.I.SunElevation < -1.6f || SkyDriver.I.gloomDark);

        void Update()
        {
            var w = WeatherSystem.I; var sky = SkyDriver.I; if (w == null || sky == null) return; float dt = Time.deltaTime, t = Time.time;
            bool auto = WantAuto(); if (!_init) { _init = true; _autoPrev = auto; Lit = auto; Amount = Lit ? 1 : 0; }
            if (auto != _autoPrev) { _autoPrev = auto; _want = auto; _delay = auto ? 1f + Mathf.Repeat(_seed * 3.7f, 22f) : 2f + Mathf.Repeat(_seed * 5.1f, 30f); }
            if (_delay >= 0 && (_delay -= dt) < 0) { if (_want) Ignite(); else Extinguish(); }
            if (!sheltered) // 沒有遮蔽的火把：大雨澆熄，雨停後若仍是夜晚會重新點起
            {
                if (Lit && w.localRain > .42f) { _rainT += dt * w.localRain; if (_rainT > 5f + _seed % 5f) { Lit = false; _doused = true; _dryT = 0; } } else _rainT = Mathf.Max(0, _rainT - dt);
                if (_doused && w.localRain < .06f && auto) { _dryT += dt; if (_dryT > 45f + _seed % 20f) Ignite(); }
            }
            Amount = Mathf.MoveTowards(Amount, Lit ? 1 : 0, dt / (Lit ? 1.6f : .7f));
            Apply(dt);
        }

        void Apply(float dt)
        {
            var w = WeatherSystem.I; var sky = SkyDriver.I; float t = Time.time; bool on = Amount > .002f; if (lamp.enabled != on) lamp.enabled = on; if (glint != null && glint.enabled != on) glint.enabled = on; if (flame.enabled != on) flame.enabled = on;
            if (sparks != null) { var em = sparks.emission; em.enabled = Lit; }
            if (!on || w == null || sky == null) return;
            float wind = w.WindMps, expo = kind == FireKind.Torch ? 1 : kind == FireKind.Cabin ? .02f : .10f;
            // 三個不同步的雜訊疊加，沒有固定週期
            float n = Smooth.Noise(t * 1.7f, _seed) * .5f + Smooth.Noise(t * 4.9f + 7, _seed * 1.7f) * .32f + Smooth.Noise(t * 10.3f + 3, _seed * 2.3f) * .18f;
            float amp = (kind == FireKind.Torch ? .17f : .055f) + expo * Mathf.Clamp01(wind / 20f) * .22f; Flicker = Mathf.Max(.25f, 1 + n * 2f * amp - expo * Mathf.Clamp01((wind - 8) / 16f) * .22f);
            lamp.intensity = lumen / (4 * Mathf.PI) * Flicker * Mathf.SmoothStep(0, 1, Amount); lamp.colorTemperature = kelvin + n * 120f; if (glint != null) { glint.intensity = lamp.intensity * glintGain; glint.colorTemperature = lamp.colorTemperature; }
            float j = kind == FireKind.Torch ? .020f : .004f; lamp.transform.localPosition = _base + new Vector3(Smooth.Noise(t * 3.1f, _seed + 11), Smooth.Noise(t * 3.7f, _seed + 23) * 1.3f, Smooth.Noise(t * 2.9f, _seed + 37)) * j;
            _hd.lightDimmer = castShadow && !ShadowOff || kind == FireKind.Hand ? 1 : 1 - .92f * sky.indoor; // 不投影的燈在玩家進屋時淡出，避免光線穿牆
            _bend = Smooth.To(_bend, expo * Mathf.Clamp(wind / 13f, 0, 1.5f), .25f, dt); var dir = SkyDriver.WindDir * _bend + new Vector3(Smooth.Noise(t * 1.3f, _seed + 51), 0, Smooth.Noise(t * 1.5f, _seed + 67)) * .10f;
            _mpb.SetFloat(Amt, Amount * Mathf.Lerp(.92f, 1.08f, n + .5f)); _mpb.SetVector(Wind, dir); _mpb.SetFloat(Nits, 9f * Mathf.Pow(2, Mathf.Max(0, sky.EV - 1f) * .8f)); _mpb.SetFloat(Seed, _seed); flame.SetPropertyBlock(_mpb);
        }
    }
}
