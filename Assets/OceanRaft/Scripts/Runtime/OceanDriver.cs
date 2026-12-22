using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft
{
    /// 依天氣與太陽角度調整 HDRP Water。長湧方向固定，只改振幅與風速。
    [DefaultExecutionOrder(-170)]
    public class OceanDriver : MonoBehaviour
    {
        public static OceanDriver I { get; private set; }
        public WaterSurface water;
        public float rippleGain = 1.2f; public Material oceanMaterial;      // 含雨點漣漪的海面材質（可為空）
        Material _mat;
        static readonly int RainId = Shader.PropertyToID("_Normal_Intensity");

        void Awake()
        {
            I = this;
            if (oceanMaterial != null) { _mat = new Material(oceanMaterial); water.customMaterial = _mat; }
        }

        void Update()
        {
            var w = WeatherSystem.I; var sky = SkyDriver.I;
            if (w == null || sky == null) return;
            var s = w.state;
            water.largeWindSpeed = Mathf.Lerp(26f, 60f, Mathf.InverseLerp(14, 72, s.wind));
            water.largeBand0Multiplier = Mathf.Clamp01(s.swell * .58f);
            water.largeBand1Multiplier = Mathf.Clamp01(s.chop * .60f);
            water.ripplesWindSpeed = Mathf.Max(s.ripples, 11f * sky.NightAmount);
            water.simulationFoamAmount = s.foam;
            water.foamPersistenceMultiplier = Mathf.Lerp(.50f, .60f, s.foam) + .26f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(50f, 72f, s.wind)); // 暴風時白沫拖得更長

            // 水色：正午深藍透光，低角度偏綠透，夜晚近墨黑（主要仍由實際光照決定）
            float low = 1 - Mathf.Clamp01(sky.SunElevation / 35f);
            Color noon = new Color(.008f, .165f, .285f), gold = new Color(.014f, .135f, .165f), storm = new Color(.125f, .240f, .272f);
            water.scatteringColor = Color.Lerp(Color.Lerp(Color.Lerp(noon, gold, low), storm, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.1f, .8f, s.gloom))), new Color(.060f, .062f, .066f), sky.NightAmount); // 夜晚偏中性，火光照到的海水才會是暖色
            water.refractionColor = Color.Lerp(new Color(.03f, .42f, .56f), new Color(.08f, .33f, .36f), s.gloom);
            if (_mat != null) _mat.SetFloat(RainId, w.localRain * rippleGain);
        }
    }
}
