using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft
{
    /// 四段畫質與使用者畫面設定。
    public class QualityManager : MonoBehaviour
    {
        public static QualityManager I { get; private set; }
        public static readonly string[] Names = { "Low", "Medium", "High", "Ultra" };
        public Volume volume; public Camera cam; public WaterSurface water; public Light sun;
        public static int Tier { get; private set; } = 2;
        static float _scale = 100;

        void Awake()
        {
            I = this; DynamicResolutionHandler.SetDynamicResScaler(() => _scale, DynamicResScalePolicyType.ReturnsPercentage); int q = GameSettings.Quality; if (CaptureDirector.Active || q < 0) q = q >= 0 && !CaptureDirector.Active ? q : Application.isEditor ? 2 : Guess(); Apply(Mathf.Clamp(q, 0, 3)); GameSettings.Changed += User; CaptureDirector.Command += Cmd;
        }
        void Start() => User();
        void OnDestroy() { GameSettings.Changed -= User; CaptureDirector.Command -= Cmd; }
        void Cmd(string c) { if (c.StartsWith("ssr ") && volume.profile.TryGet(out ScreenSpaceReflection r)) r.enabledTransparent.Override(c[4] == '1');
            if (c.StartsWith("dbg "))
            {
                var a = c.Split(' '); var p = volume.profile; bool on = a[2] == "1"; var hc = cam.GetComponent<HDAdditionalCameraData>();
                if (a[1] == "ssr" && p.TryGet(out ScreenSpaceReflection s)) s.enabled.Override(on);
                if (a[1] == "clouds" && p.TryGet(out VolumetricClouds v)) v.enable.Override(on);
                if (a[1] == "skyrt" && p.TryGet(out PhysicallyBasedSky k)) k.updateMode.Override(on ? EnvironmentUpdateMode.Realtime : EnvironmentUpdateMode.OnChanged);
                if (a[1] == "period" && p.TryGet(out PhysicallyBasedSky q)) q.updatePeriod.Override(float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture));
                if (a[1] == "simple" && p.TryGet(out VolumetricClouds vs)) vs.cloudSimpleMode.Override(on ? VolumetricClouds.CloudSimpleMode.Performance : VolumetricClouds.CloudSimpleMode.Quality);
                if (a[1] == "space" && p.TryGet(out VisualEnvironment ve)) ve.renderingSpace.Override(on ? RenderingSpace.Camera : RenderingSpace.World);
                if (a[1] == "ownsky" && p.TryGet(out PhysicallyBasedSky os)) os.renderingMode.Override(on ? PhysicallyBasedSky.RenderingMode.Material : PhysicallyBasedSky.RenderingMode.Default);
                if (a[1] == "steady") SkyDriver.SteadySky = on; if (a[1] == "refresh") SkyDriver.Refresh = on;
                if (a[1] == "aa") hc.antialiasing = (HDAdditionalCameraData.AntialiasingMode)int.Parse(a[2]);
                if (a[1] == "scale") _scale = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
                if (a[1] == "steps" && p.TryGet(out VolumetricClouds vp)) vp.numPrimarySteps.Override(int.Parse(a[2]));
                if (a[1] == "cshadow" && p.TryGet(out VolumetricClouds vc)) vc.shadows.Override(on);
                if (a[1] == "mip") QualitySettings.globalTextureMipmapLimit = int.Parse(a[2]);
                if (a[1] == "startex" && p.TryGet(out PhysicallyBasedSky st) && st.spaceEmissionTexture.value != null) { int n = int.Parse(a[2]); var src = st.spaceEmissionTexture.value; var dst = new Cubemap(n, TextureFormat.RGBAHalf, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; for (int i = 0; i < 6; i++) Graphics.ConvertTexture(src, i, dst, i); st.spaceEmissionTexture.Override(dst); Debug.Log("[OceanRaft] stars " + src.width + " -> " + n); }
                if (System.Enum.TryParse(a[1], out FrameSettingsField ff)) { hc.customRenderingSettings = true; hc.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)ff] = true; hc.renderingPathCustomFrameSettings.SetEnabled(ff, on); }
            }
            if (c.StartsWith("quality ")) Apply(Mathf.Max(0, System.Array.IndexOf(Names, c.Substring(8)))); }

        /// 首次啟動依顯示卡估計畫質
        static int Guess()
        {
            int mb = SystemInfo.graphicsMemorySize; string n = SystemInfo.graphicsDeviceName; if (mb < 3500) return 0; if (mb < 5600) return 1;
            foreach (var k in new[] { "4070", "4080", "4090", "5070", "5080", "5090", "7800 XT", "7900", "9070" }) if (n.Contains(k) && !n.Contains("Laptop")) return 3; return 2;
        }

        public static void Set(int tier) { GameSettings.Quality = tier; if (I) I.Apply(tier); }

        void User()
        {
            QualitySettings.vSyncCount = GameSettings.VSync && !CaptureDirector.Active ? 1 : 0; if (GameClock.I) GameClock.I.dayMinutes = GameSettings.DayMinutes; if (WeatherSystem.I && !CaptureDirector.Active) WeatherSystem.I.autoWeather = GameSettings.AutoWeather; if (SkyDriver.I && !(PhotoMode.I && PhotoMode.I.On)) SkyDriver.I.exposureOffset = -GameSettings.Brightness;
            var h = cam.GetComponent<HDAdditionalCameraData>(); h.antialiasing = GameSettings.Taa ? HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing : HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing; h.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High;
            if (!Application.isEditor && !CaptureDirector.Active) { var want = GameSettings.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed; if (Screen.fullScreenMode != want) { var r = Screen.currentResolution; if (GameSettings.Fullscreen) Screen.SetResolution(r.width, r.height, want); else Screen.SetResolution(r.width * 3 / 4, r.height * 3 / 4, want); } }
        }

        void Apply(int t)
        {
            Tier = t; int lv = System.Array.IndexOf(QualitySettings.names, Names[t]); if (lv < 0) { Debug.LogError("[OceanRaft] 缺少畫質等級 " + Names[t]); lv = Mathf.Min(t, QualitySettings.names.Length - 1); } if (QualitySettings.GetQualityLevel() != lv) QualitySettings.SetQualityLevel(lv, true); QualitySettings.vSyncCount = GameSettings.VSync && !CaptureDirector.Active ? 1 : 0; _scale = new[] { 62f, 80f, 100f, 100f }[t]; var p = volume.profile;
            if (p.TryGet(out VolumetricClouds c)) { c.cloudSimpleMode.Override(t >= 2 ? VolumetricClouds.CloudSimpleMode.Quality : VolumetricClouds.CloudSimpleMode.Performance); c.numPrimarySteps.Override(96); /* 太陽貼近海平線時要穿過很長的雲層，步數太少會有雜訊，經光暈放大後整個畫面會抖動；加到 96 幾乎不花效能 */ c.numLightSteps.Override(new[] { 3, 4, 6, 8 }[t]); c.shadowResolution.Override(t >= 2 ? VolumetricClouds.CloudShadowResolution.High512 : VolumetricClouds.CloudShadowResolution.Medium256); }
            if (p.TryGet(out ScreenSpaceReflection s)) { s.quality.Override(t <= 0 ? 0 : t == 3 ? 2 : 1); s.enabled.Override(t >= 1); s.enabledTransparent.Override(t >= 1); }
            if (p.TryGet(out ScreenSpaceAmbientOcclusion a)) a.quality.Override(t <= 0 ? 0 : t == 3 ? 2 : 1); if (p.TryGet(out ContactShadows cs)) cs.enable.Override(t >= 2); if (p.TryGet(out Bloom b)) b.quality.Override(t <= 1 ? 0 : t == 3 ? 2 : 1); if (p.TryGet(out DepthOfField d)) d.quality.Override(t <= 0 ? 0 : t == 3 ? 2 : 1);
            if (p.TryGet(out HDShadowSettings h)) { h.maxShadowDistance.Override(new[] { 32f, 45f, 70f, 90f }[t]); h.cascadeShadowSplitCount.Override(t <= 0 ? 2 : t == 1 ? 3 : 4); }
            if (p.TryGet(out Fog f)) { f.enableVolumetricFog.Override(t >= 1); f.volumetricFogBudget = new[] { .1f, .20f, .33f, .5f }[t]; f.resolutionDepthRatio = .66f; } if (p.TryGet(out WaterRendering w)) w.triangleSize.Override(new[] { 44f, 32f, 22f, 14f }[t]);
            water.tessellation = t >= 1; water.maxTessellationFactor = new[] { 1f, 2.5f, 4f, 6f }[t]; water.caustics = t >= 2; if (sun && sun.TryGetComponent(out HDAdditionalLightData hd)) hd.SetShadowResolutionLevel(Mathf.Min(t, 2));
        }
    }
}
