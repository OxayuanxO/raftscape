using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft
{
    /// 太陽、月亮、星空、曝光、霧與雲，全部由時間與天氣推導。
    [DefaultExecutionOrder(-180)]
    public class SkyDriver : MonoBehaviour
    {
        public static SkyDriver I { get; private set; }

        public Light sun, moon;
        public Volume volume;
        [Tooltip("木筏船頭(+Z)相對正西方的偏角")] public float headingOffset = 14f;
        public float latitude = 18f;
        public float sunLux = 125000f;
        public float moonLux = 1.7f;
        public float exposureOffset;   // 使用者設定與攝影模式
        [Range(0, 1)] public float indoor; // 玩家在室內的程度
        public float moonPhaseDays = 0;    // 0 = 滿月

        public Vector3 SunDir { get; private set; }  // 指向太陽
        public Vector3 MoonDir { get; private set; }
        public float SunElevation { get; private set; }
        public float NightAmount { get; private set; } // 0 白天 1 深夜
        public float EV { get; private set; }
        public bool gloomDark { get; private set; }   // 暴風雨白天也需要點燈
        public float lightning;        // 閃電瞬間亮度 0..1

        HDAdditionalLightData _sunHd, _moonHd;
        Exposure _exposure; IndirectLightingController _il; PhysicallyBasedSky _sky; Fog _fog; VolumetricClouds _clouds; VisualEnvironment _env;
        ColorAdjustments _color; WhiteBalance _wb;
        bool _moonShadows;
        Vector2 _cloudDrift;

        // 時間 → EV100（依需求表的參考範圍）
        static readonly DayCurve ExposureCurve = new DayCurve(
            0f, .7f, 3.9f, .7f, 4.6f, 2.4f, 4.8f, 3.7f, 5.0f, 5.0f, 5.25f, 6.1f, 5.38f, 6.65f, 5.46f, 7.4f, 5.55f, 8.2f, 5.75f, 9.4f, 5.9f, 10.5f, 6.1f, 11.6f, 6.6f, 12.4f, 7.5f, 13.1f, 9f, 13.6f,
            11f, 14f, 12.5f, 14.05f, 14f, 14f, 16f, 13.4f, 16.75f, 13f, 17.5f, 12.6f, 17.9f, 11.8f, 18.1f, 10.6f, 18.25f, 9.6f, 18.4f, 8.8f, 18.6f, 7.6f,
            18.8f, 6.0f, 19.0f, 4.45f, 19.15f, 3.2f, 19.3f, 2.3f, 19.8f, 1.35f, 21.5f, .7f);

        // 天空查找表每 3.6° 一格，太陽通過 -5.4° 與 -9° 時天光斜率會突變，所以那兩段走得更慢。
        // 時鐘 → 太陽時。日輪沒入後放慢，讓藍調時刻維持到 19:15；入夜後再追上。
        static readonly DayCurve SolarHour = DayCurve.Clock(0f, 0f, 3f, 3f, 4.2f, 4.55f, 4.75f, 5.24f, 5.0f, 5.42f, 5.28f, 5.60f, 5.5f, 5.68f, 5.75f, 5.84f, 6f, 6f, 9f, 9f, 12f, 12f, 15f, 15f, 18f, 18f, 18.25f, 18.17f, 18.5f, 18.36f, 19.0f, 18.60f, 19.22f, 18.695f, 19.45f, 18.90f, 19.8f, 19.38f, 21f, 21f, 23.9f, 23.9f);

        void Awake()
        {
            I = this;
            _sunHd = sun.GetComponent<HDAdditionalLightData>();
            _moonHd = moon.GetComponent<HDAdditionalLightData>();
            var p = volume.profile; // 執行階段複本，不會改到資產
            p.TryGet(out _il); p.TryGet(out _exposure); p.TryGet(out _sky); p.TryGet(out _fog); p.TryGet(out _clouds); p.TryGet(out _env); _env.renderingSpace.Override(RenderingSpace.Camera); // World 模式打包後會隨機漏算第二個天體光（海面反射閃黑），且大氣一變就重算整組 3D 查表，FPS 剩一半
            p.TryGet(out _color); p.TryGet(out _wb);
            if (skyMaterial) // 反射用天空改讀緩衝區，理由見 OceanSky.shader
            {
                _skyMat = new Material(skyMaterial); _skyMat.SetTexture("_SpaceEmissionTexture", _sky.spaceEmissionTexture.value); _skyBuf = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _skyData.Length, 16); _skyMat.SetBuffer("_OceanSky", _skyBuf);
                _airExt = Coef<Vector3>("GetAirExtinctionCoefficient"); _aerExt = Coef<float>("GetAerosolExtinctionCoefficient"); _aerSca = Coef<Vector3>("GetAerosolScatteringCoefficient"); _ozoExt = Coef<Vector3>("GetOzoneExtinctionCoefficient");
                PushSky(0); _sky.renderingMode.Override(PhysicallyBasedSky.RenderingMode.Material); _sky.material.Override(_skyMat);
            }
        }

        /// 反射用天空的材質（場景建置時指定）
        public Material skyMaterial;
        Material _skyMat; GraphicsBuffer _skyBuf; readonly Vector4[] _skyData = new Vector4[7]; System.Func<Vector3> _airExt, _aerSca, _ozoExt; System.Func<float> _aerExt;
        System.Func<T> Coef<T>(string n) => (System.Func<T>)System.Delegate.CreateDelegate(typeof(System.Func<T>), _sky, typeof(PhysicallyBasedSky).GetMethod(n, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public));
        void PushSky(float stars)
        {
            if (_skyBuf == null) return; Vector4 air = _airExt(), sca = _aerSca(), ozo = _ozoExt(), g = _sky.groundTint.value; air.w = _aerExt(); ozo.w = stars; g.w = _env.planetRadius.value * 1000f;
            _skyData[0] = air; _skyData[1] = sca; _skyData[2] = ozo; _skyData[3] = g; var r = Matrix4x4.Rotate(Quaternion.Euler(_sky.spaceRotation.value)); for (int i = 0; i < 3; i++) _skyData[4 + i] = r.GetRow(i);
            _skyBuf.SetData(_skyData);
        }
        void OnDestroy() { _skyBuf?.Release(); if (_skyMat) Destroy(_skyMat); }

        void Start() => Apply(true);
        void Update() => Apply(false);

        /// HDRP 17.7 把「最亮光源強度 × 高度角」存成天空的整體倍率，畫反射用天空時偶爾會拿到好幾秒前的舊值，
        /// 海面反光就會單格閃亮或變暗。強度固定為 1、把照度放進顏色，兩個天體也一直開著，倍率與光源數就永遠不變，舊值等於新值。
        public static bool SteadySky = true;
        /// 時間暫停時天空查表不會重算，跳時間後反射天空會一直混用舊的大氣參數。亮度每格改百萬分之幾，查表就和時間流動時一樣每格更新。
        public static bool Refresh = true;
        static void SetLux(Light l, float lux)
        {
            if (SteadySky) { l.intensity = 1; var c = new Color(lux, lux, lux).gamma; c.a = 1; l.color = c; } else { l.intensity = lux; l.color = Color.white; }
        }

        /// 太陽在當地天球上的方向：E 東 U 上 N 北
        Vector3 CelestialDir(float hourAngleDeg, float declination)
        {
            float H = hourAngleDeg * Mathf.Deg2Rad, d = declination * Mathf.Deg2Rad, f = latitude * Mathf.Deg2Rad;
            float e = -Mathf.Cos(d) * Mathf.Sin(H);
            float n = Mathf.Sin(d) * Mathf.Cos(f) - Mathf.Cos(d) * Mathf.Sin(f) * Mathf.Cos(H);
            float u = Mathf.Sin(d) * Mathf.Sin(f) + Mathf.Cos(d) * Mathf.Cos(f) * Mathf.Cos(H);
            // 西 = +Z（船頭），北 = +X，再加上船頭偏角
            return Quaternion.Euler(0, headingOffset, 0) * new Vector3(n, u, -e);
        }

        public void Apply(bool immediate)
        {
            var clock = GameClock.I; var w = WeatherSystem.I;
            if (clock == null || w == null) return;
            float h = clock.hour; var s = w.state;

            SunDir = CelestialDir((SolarHour.At(h) - 12f) * 15f, 0f);
            SunElevation = Mathf.Asin(Mathf.Clamp(SunDir.y, -1, 1)) * Mathf.Rad2Deg;
            NightAmount = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-3f, -13f, SunElevation));

            // 月亮：滿月與太陽相對，每過一天延後約 50 分鐘
            float phase = Mathf.Repeat(moonPhaseDays + (clock.day + h / 24f) * .5f, 29.53f);
            float lag = phase / 29.53f * 360f;
            MoonDir = CelestialDir((h - 12f) * 15f + 180f - lag, 9f);
            float moonElev = Mathf.Asin(MoonDir.y) * Mathf.Rad2Deg;
            float lit = .5f + .5f * Mathf.Cos(lag * Mathf.Deg2Rad); // 滿月 1，新月 0

            sun.transform.rotation = Quaternion.LookRotation(-SunDir, Vector3.up);
            moon.transform.rotation = Quaternion.LookRotation(-MoonDir, Vector3.up);

            // 日月陰影切換：太陽低於 -6° 時直射光早已為零，此時交換看不出來
            bool wantMoon = SunElevation < -6f;
            if (wantMoon != _moonShadows || immediate)
            {
                _moonShadows = wantMoon;
                sun.shadows = wantMoon ? LightShadows.None : LightShadows.Soft;
                moon.shadows = wantMoon ? LightShadows.Soft : LightShadows.None;
            }

            float over = Mathf.Lerp(1f, .10f, s.gloom), veil = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.10f, .60f, s.gloom)), direct = over * (1 - veil); // over 仍照亮雲層；落到海面與甲板的直射光改由雲影擋住 // 雲層遮蔽造成的直射衰減（雲影之外的額外陰沉）
            bool sunOn = SunElevation > -19f;
            bool sunLit = SteadySky || sunOn; if (sun.enabled != sunLit) sun.enabled = sunLit;
            // 暮光與破曉的天光在物理上比需求表的曝光範圍暗，日輪沒入後逐步增益，讓藍紫漸層留得更久
            float dip = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-1.5f, -9f, SunElevation));
            // 被太陽照亮的甲板與海面反射到陰影處的暖光
            float sinE = Mathf.Max(0, Mathf.Sin(SunElevation * Mathf.Deg2Rad)), lux = 118000f * Mathf.Exp(-.21f / Mathf.Max(sinE, .03f)) * sinE * direct; var bc = Color.Lerp(new Color(1f, .52f, .24f), new Color(1f, .92f, .80f), Mathf.Clamp01(SunElevation / 25f)); Shader.SetGlobalVector("_RaftBounce", new Vector4(bc.r, bc.g, bc.b, 0) * (lux * .042f));
            // 陰雨天太陽貼近海平線時，雲、霾與霧不該還被直射光從側面照亮，整體天光要跟著太陽高度一起降（天空只認 intensity，不認 lightDimmer）
            float high = Mathf.Clamp01(sinE * 1.8f + .10f);
            SetLux(sun, sunLux * Mathf.Pow(2f, 1.6f * dip) * Mathf.Lerp(1f, high, veil) * (Refresh ? 1f + (Time.frameCount & 7) * 1e-6f : 1f)); _sunHd.lightDimmer = sunOn ? over : 0;
            float dusk = 1500f * Mathf.Exp(Mathf.Min(0, SunElevation) * .62f) * Mathf.Exp(-Mathf.Max(0, SunElevation) * .02f);
            // 陰雨天的光來自整片雲層，顏色接近中性灰；沒有這一項，甲板會變成偏藍的剪影
            float skyLux = 118000f * Mathf.Exp(-.21f / Mathf.Max(sinE, .03f)) * sinE + dusk, cloudLux = skyLux * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, .62f, s.gloom)) * Mathf.Lerp(.090f, .078f, s.gloom); Shader.SetGlobalVector("_RaftOvercast", new Vector4(.94f, .98f, 1f, 0) * (cloudLux / Mathf.PI));
            _sunHd.volumetricDimmer = Mathf.Lerp(1f, .5f, veil);

            float moonFade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-5f, -12f, SunElevation)) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-1f, 7f, moonElev));
            bool moonOn = moonElev > -4f && SunElevation < 12f;
            bool moonLit = SteadySky || moonOn; if (moon.enabled != moonLit) moon.enabled = moonLit;
            SetLux(moon, moonLux); _moonHd.surfaceTint = _moonHd.flareTint = moonOn ? Color.white : Color.black;
            _moonHd.lightDimmer = moonFade * Mathf.Lerp(.04f, 1f, lit) * Mathf.Lerp(1, .06f, s.gloom);

            // 曝光：曲線為主，天氣與室內做小幅平滑補償
            float day = 1 - NightAmount;
            float target = ExposureCurve.At(h) - (s.gloom * 4.1f - s.gloom * s.gloom * 1.3f + veil * (.65f + 2.4f * (1 - high))) * Mathf.Lerp(.15f, 1f, day) - indoor * Mathf.Lerp(.25f, 3.0f - 1.75f * s.gloom, day) + exposureOffset;
            EV = immediate ? target : Smooth.To(EV, target, .45f, Time.deltaTime);
            _exposure.fixedExposure.value = EV; RainLight = Mathf.Min(1.15f, skyLux * .08f / Mathf.Pow(2f, EV) / 4f); // 以正午雨天為 1

            // 星空：隨恆星時旋轉，並由曝光自然決定何時看得見
            float sidereal = h * 15f + clock.day * 1f;
            Quaternion axis = Quaternion.AngleAxis(sidereal, Quaternion.Euler(0, headingOffset, 0) * new Vector3(Mathf.Cos(latitude * Mathf.Deg2Rad), Mathf.Sin(latitude * Mathf.Deg2Rad), 0));
            _sky.spaceRotation.value = axis.eulerAngles;
            float stars = Mathf.InverseLerp(-4f, -14f, SunElevation) * starNits; _sky.spaceEmissionMultiplier.value = stars;

            // 大氣氣膠：清晨與雨前較濃，形成薄霧與金色光暈
            float mist = Mathf.Max(Bell(h, 6.1f, 1.1f), .55f * Bell(h, 18f, 1.2f));
            // 厚雲被高空藍天照亮，反射貼圖裡會整片偏藍，海面就變成藏青色。陰雨天把三色空氣密度拉成一致，天空、雲底與海面才會一起變灰
            _sky.airDensityR.Override(Mathf.Lerp(.0453f, .0820f, veil)); _sky.airDensityG.Override(.1024f); _sky.airDensityB.Override(Mathf.Lerp(.2326f, .1420f, veil));
            _sky.ozoneDensityDimmer.Override(1f - .8f * veil); _sky.groundTint.Override(Color.Lerp(new Color(.010f, .032f, .055f), new Color(.024f, .036f, .044f), veil));
            _sky.aerosolDensity.value = Mathf.Lerp(.010f, .034f, mist) + .05f * s.gloom; PushSky(stars);

            _fog.meanFreePath.value = Mathf.Lerp(s.fogDistance, Mathf.Min(s.fogDistance, 3800f), mist * (1 - s.gloom));
            _fog.maximumHeight.value = Mathf.Lerp(220f, 260f, s.gloom);
            _fog.anisotropy.value = Mathf.Lerp(.72f, .35f, s.gloom);
            _fog.globalLightProbeDimmer.value = Mathf.Lerp(1f, .25f, indoor) * Mathf.Lerp(1f, .50f, veil); // 雨霧太亮時海面會相對變成剪影
             _fog.depthExtent.value = Mathf.Lerp(48f, 11f, indoor); // 室內把體積霧格子集中在房間裡，光束才細緻

            _env.windOrientation.value = WindAngle;
            _env.windSpeed.value = Mathf.Lerp(14, 60, Mathf.InverseLerp(10, 70, s.wind));

            // 反射貼圖不含雨霧的亮度，陰雨天海面與白沫會太暗；只補海面那一層（光照層 1），木筏不受影響
            float seaFill = veil * (1 - NightAmount);
            _il.indirectDiffuseLightingLayers.Override(UnityEngine.Rendering.HighDefinition.RenderingLayerMask.LightLayer1); _il.reflectionLightingLayers.Override(UnityEngine.Rendering.HighDefinition.RenderingLayerMask.LightLayer1);
            _il.indirectDiffuseLightingMultiplier.Override(Mathf.Lerp(1f, Mathf.Lerp(2.0f, 3.6f, Mathf.InverseLerp(.62f, .9f, s.gloom)), seaFill)); _il.reflectionLightingMultiplier.Override(1f);

            _clouds.densityMultiplier.value = s.cloudDensity * Mathf.Lerp(1f, .72f, veil * (1 - high)); _clouds.multiScattering.Override(Mathf.Lerp(.6f, 1f, veil)); // 斜射光要靠多重散射才穿得過厚雲，否則傍晚的雨天海面會是黑的
            _clouds.scatteringTint.Override(new Color(0f, .36f, .80f) * (veil * Mathf.Pow(1 - high, .6f))); // 低日角穿過厚雲的光太紅，海面會變成泥水色；這個參數是降低該色的消光，所以加在藍綠
            _clouds.shapeFactor.value = s.cloudShape;
            _clouds.erosionFactor.value = s.cloudErosion;
            _clouds.bottomAltitude.value = s.cloudBottom;
            _clouds.altitudeRange.value = s.cloudRange;
            _clouds.sunLightDimmer.value = 1f;
            _clouds.shadowOpacity.value = Mathf.Lerp(Mathf.SmoothStep(0, .85f, Mathf.InverseLerp(5f, 24f, SunElevation)), 1f, veil); _clouds.shadowOpacityFallback.value = veil; // 低日角時淡出雲影，光路才不會被切斷
            gloomDark = s.gloom > (gloomDark ? .55f : .75f);
            _clouds.ambientLightProbeDimmer.value = Mathf.Lerp(1f, .8f, s.gloom);

            // 色調：夜晚略冷、暮光飽和度略高，幅度很小
            float twi = Mathf.Max(Bell(h, 5.05f, .55f), Bell(h, 18.75f, .5f)) * (1 - s.gloom);
            if (_color != null) _color.saturation.value = Mathf.Lerp(6f, -20f, s.gloom) - 6f * NightAmount + 20f * twi;
            if (_wb != null) { _wb.temperature.value = -16f * twi + 4f * s.gloom * (1 - NightAmount); _wb.tint.value = 7f * twi + 1f * s.gloom * (1 - NightAmount); }
        }

        /// 雨絲與雨幕的顯示亮度，跟著雲下的實際天光走
        public float RainLight { get; private set; } = 1;
        public int AirHash => _sky.aerosolDensity.value.GetHashCode() * 31 + _sky.airDensityR.value.GetHashCode() * 17 + _sky.ozoneDensityDimmer.value.GetHashCode() * 7 + _sky.groundTint.value.GetHashCode();
        public float starNits = 22f;
        /// 風吹向的方位（度，HDRP 慣例：0 = +X）
        public const float WindAngle = 62f;
        public static Vector3 WindDir => new Vector3(Mathf.Cos(WindAngle * Mathf.Deg2Rad), 0, Mathf.Sin(WindAngle * Mathf.Deg2Rad));
        static float Bell(float h, float c, float w) { float d = Mathf.DeltaAngle(h * 15, c * 15) / 15f / w; return Mathf.Exp(-d * d); }
    }
}
