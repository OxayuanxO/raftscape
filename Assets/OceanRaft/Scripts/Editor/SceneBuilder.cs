using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft.EditorTools
{
    /// 一鍵重建整個場景：天空、海面、Volume、木筏與所有系統。
    public static partial class SceneBuilder
    {
        public const string ScenePath = ProjectSetup.Root + "/Scenes/OceanRaft.unity";

        [MenuItem("OceanRaft/2 重建場景")]
        public static void Build()
        {
            Mats.Reset(); MeshStore.Begin();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sys = new GameObject("Systems");
            sys.AddComponent<GameClock>(); sys.AddComponent<WeatherSystem>();
            var sky = sys.AddComponent<SkyDriver>(); sky.sun = MakeSun(); sky.moon = MakeMoon(sky.sun); sky.volume = MakeVolume(); sky.skyMaterial = SkyMat();
            var water = MakeWater(); var od = sys.AddComponent<OceanDriver>(); od.water = water; od.oceanMaterial = OceanMaterial();

            var raft = new GameObject("Raft"); var buoy = raft.AddComponent<RaftBuoyancy>(); buoy.water = water; raft.AddComponent<RaftWaterFx>().decal = MakeRaftDecal();
            if (!ProjectSetup.EnableWaterDecalMask()) Debug.LogWarning("[OceanRaft] 找不到水面貼花遮罩設定"); RaftBuilder.Build(raft.transform);
            MakeExcluder(raft.transform);

            var cam = MakeCamera(); cam.transform.SetParent(raft.transform, false); cam.transform.localPosition = new Vector3(0, 1.65f, 1.2f);
            sys.AddComponent<CaptureDirector>().cam = cam;
            Extend(sys, raft, cam, water);

            RenderSettings.ambientMode = AmbientMode.Skybox; Lightmapping.lightingSettings = null;
            ProjectSetup.EnsureFolder(ProjectSetup.Root + "/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets(); Debug.Log("[OceanRaft] 場景重建完成");
        }

        static partial void Extend(GameObject sys, GameObject raft, Camera cam, WaterSurface water);

        static Light MakeSun()
        {
            var go = new GameObject("Sun"); var hd = go.AddHDLight(LightType.Directional); var l = go.GetComponent<Light>();
            l.lightUnit = LightUnit.Lux; l.intensity = 125000; l.useColorTemperature = true; l.colorTemperature = 6300; l.color = Color.white;
            hd.angularDiameter = .53f; hd.interactsWithSky = true; hd.EnableShadows(true); hd.SetShadowResolutionOverride(false); hd.SetShadowResolutionLevel(2);
            hd.flareSize = 2.2f; hd.flareFalloff = 5f; hd.flareMultiplier = .9f; hd.normalBias = .55f; hd.slopeBias = .35f; hd.affectsVolumetric = true; hd.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)3; return l;
        }

        static Light MakeMoon(Light sun)
        {
            var go = new GameObject("Moon"); var hd = go.AddHDLight(LightType.Directional); var l = go.GetComponent<Light>();
            l.lightUnit = LightUnit.Lux; l.intensity = 2.6f; l.useColorTemperature = true; l.colorTemperature = 7600; l.color = Color.white;
            hd.angularDiameter = .62f; hd.interactsWithSky = true; hd.EnableShadows(false); hd.surfaceTexture = SkyBuilder.Moon(); hd.celestialBodyShadingSource = HDAdditionalLightData.CelestialBodyShadingSource.ReflectSunLight; hd.sunLightOverride = sun;
            hd.earthshine = .4f; hd.flareSize = 3f; hd.flareFalloff = 6f; hd.flareMultiplier = .25f; hd.distance = 384400000f; hd.normalBias = .55f; hd.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)3; return l;
        }

        static T Add<T>(VolumeProfile p) where T : VolumeComponent
        {
            var c = p.Add<T>(true); c.SetAllOverridesTo(false); c.name = typeof(T).Name; c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(c, p); return c;
        }

        static Material SkyMat()
        {
            string path = ProjectSetup.Root + "/Generated/Materials/OceanSky.mat"; var sh = Shader.Find("OceanRaft/OceanSky"); if (sh == null) { Debug.LogError("[OceanRaft] 找不到著色器 OceanRaft/OceanSky"); return null; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } m.shader = sh; EditorUtility.SetDirty(m); return m;
        }

        static Volume MakeVolume()
        {
            string path = ProjectSetup.SettingsDir + "/OceanVolume.asset"; AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path);
            var env = Add<VisualEnvironment>(p); env.skyType.Override((int)SkyType.PhysicallyBased); env.cloudType.Override(0); env.skyAmbientMode.Override(SkyAmbientMode.Dynamic); env.renderingSpace.Override(RenderingSpace.Camera); // 理由見 SkyDriver.Awake
            env.windOrientation.Override(SkyDriver.WindAngle); env.windSpeed.Override(20);
            var sky = Add<PhysicallyBasedSky>(p); sky.type.Override(PhysicallyBasedSkyModel.EarthAdvanced); sky.atmosphericScattering.Override(true);
            sky.aerosolDensity.Override(.012f); sky.aerosolAnisotropy.Override(.8f); sky.aerosolTint.Override(new Color(.93f, .92f, .90f)); sky.groundTint.Override(new Color(.010f, .032f, .055f));
            sky.spaceEmissionTexture.Override(SkyBuilder.Stars()); sky.spaceEmissionMultiplier.Override(0); sky.spaceRotation.Override(Vector3.zero);
            sky.updateMode.Override(EnvironmentUpdateMode.Realtime); sky.updatePeriod.Override(0f); // 每格更新：間歇更新時約 3% 會漏畫星空，夜間海面會忽明忽暗
            var fog = Add<Fog>(p); fog.enabled.Override(true); fog.colorMode.Override(FogColorMode.SkyColor); fog.meanFreePath.Override(12000); fog.baseHeight.Override(0); fog.maximumHeight.Override(220); fog.maxFogDistance.Override(30000);
            fog.enableVolumetricFog.Override(true); fog.albedo.Override(new Color(.95f, .96f, 1f)); fog.anisotropy.Override(.7f); fog.depthExtent.Override(48); fog.sliceDistributionUniformity.Override(.7f); fog.globalLightProbeDimmer.Override(1); fog.denoisingMode.Override(FogDenoisingMode.Both);
            var cl = Add<VolumetricClouds>(p); cl.enable.Override(true); cl.cloudControl.Override(VolumetricClouds.CloudControl.Simple); cl.cloudSimpleMode.Override(VolumetricClouds.CloudSimpleMode.Quality);
            cl.cloudPreset = VolumetricClouds.CloudPresets.Custom; cl.densityMultiplier.Override(.3f); cl.shapeFactor.Override(.94f); cl.shapeScale.Override(4.2f); cl.erosionFactor.Override(.85f); cl.erosionScale.Override(95f); cl.erosionNoiseType.Override(VolumetricClouds.CloudErosionNoise.Perlin32);
            cl.microErosion.Override(true); cl.microErosionFactor.Override(.45f); cl.microErosionScale.Override(160f); cl.bottomAltitude.Override(1300); cl.altitudeRange.Override(1700); cl.multiScattering.Override(.6f); cl.powderEffectIntensity.Override(.3f);
            cl.numPrimarySteps.Override(64); cl.numLightSteps.Override(6); cl.temporalAccumulationFactor.Override(.93f); cl.ghostingReduction.Override(true); cl.shadows.Override(true); cl.shadowResolution.Override(VolumetricClouds.CloudShadowResolution.High512); cl.shadowDistance.Override(6000); cl.shadowOpacity.Override(1);
            cl.scatteringTint.Override(Color.black); cl.ambientLightProbeDimmer.Override(1); cl.sunLightDimmer.Override(1);
            var ex = Add<Exposure>(p); ex.mode.Override(ExposureMode.Fixed); ex.fixedExposure.Override(13);
            var wr = Add<WaterRendering>(p); wr.enable.Override(true); wr.triangleSize.Override(24); wr.ambientProbeDimmer.Override(.6f);
            var sh = Add<HDShadowSettings>(p); sh.maxShadowDistance.Override(70); sh.cascadeShadowSplitCount.Override(4); sh.cascadeShadowSplit0.Override(.07f); sh.cascadeShadowSplit1.Override(.18f); sh.cascadeShadowSplit2.Override(.42f);
            var ssr = Add<ScreenSpaceReflection>(p); ssr.enabled.Override(true); ssr.enabledTransparent.Override(true); ssr.quality.Override(1);
            var ao = Add<ScreenSpaceAmbientOcclusion>(p); ao.intensity.Override(1.1f); ao.radius.Override(1.4f); ao.quality.Override(1);
            var cs = Add<ContactShadows>(p); cs.enable.Override(true); cs.length.Override(.12f); cs.maxDistance.Override(18); cs.distanceScaleFactor.Override(.5f);
            var tm = Add<Tonemapping>(p); tm.mode.Override(TonemappingMode.ACES);
            var bl = Add<Bloom>(p); bl.quality.Override(1); bl.threshold.Override(0); bl.intensity.Override(.10f); bl.scatter.Override(.70f);
            var ca = Add<ColorAdjustments>(p); ca.saturation.Override(4); ca.contrast.Override(4); ca.postExposure.Override(.75f);
            var wb = Add<WhiteBalance>(p); wb.temperature.Override(0); wb.tint.Override(0);
            var vg = Add<Vignette>(p); vg.intensity.Override(.16f); vg.smoothness.Override(.55f);
            var gr = Add<FilmGrain>(p); gr.type.Override(FilmGrainLookup.Thin1); gr.intensity.Override(.12f);
            var mb = Add<MotionBlur>(p); mb.intensity.Override(0);
            var dof = Add<DepthOfField>(p); dof.focusMode.Override(DepthOfFieldMode.Off);
            var il = Add<IndirectLightingController>(p); il.indirectDiffuseLightingMultiplier.Override(1); il.reflectionLightingMultiplier.Override(1);
            EditorUtility.SetDirty(p); AssetDatabase.SaveAssets();
            var go = new GameObject("Global Volume"); var v = go.AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = p; return v;
        }

        static WaterSurface MakeWater()
        {
            var go = new GameObject("Ocean"); var w = go.AddComponent<WaterSurface>();
            w.surfaceType = WaterSurfaceType.OceanSeaLake; w.geometryType = WaterGeometryType.Infinite; w.timeMultiplier = 1; w.scriptInteractions = true; w.cpuEvaluateRipples = false;
            w.tessellation = true; w.maxTessellationFactor = 4; w.tessellationFactorFadeStart = 120; w.tessellationFactorFadeRange = 900;
            w.repetitionSize = 1350; w.largeOrientationValue = SkyDriver.WindAngle; w.largeWindSpeed = 30; w.largeChaos = .62f; w.largeBand0Multiplier = .35f; w.largeBand1Multiplier = .35f; w.largeCurrentSpeedValue = 1.6f;
            w.ripples = true; w.ripplesMotionMode = WaterPropertyOverrideMode.Custom; w.ripplesOrientationValue = SkyDriver.WindAngle + 18; w.ripplesWindSpeed = 7; w.ripplesChaos = .85f; w.ripplesCurrentSpeedValue = 1.6f;
            w.startSmoothness = .925f; w.endSmoothness = .80f; w.smoothnessFadeStart = 12; w.smoothnessFadeDistance = 420;
            w.refractionColor = new Color(.03f, .42f, .56f); w.maxRefractionDistance = .7f; w.absorptionDistance = 3.2f; w.scatteringColor = new Color(.004f, .062f, .11f);
            w.ambientScattering = .30f; w.heightScattering = .22f; w.displacementScattering = .30f; w.directLightTipScattering = .85f; w.directLightBodyScattering = .5f; w.maximumHeightOverride = 0;
            w.caustics = true; w.causticsIntensity = .4f; w.causticsPlaneBlendDistance = 1.2f; w.virtualPlaneDistance = 4;
            w.foam = true; w.foamResolution = WaterSurface.WaterDecalRegionResolution.Resolution1024; w.simulationFoamAmount = .2f; w.foamPersistenceMultiplier = .5f; w.foamTextureTiling = .22f; w.foamSmoothness = .35f; w.foamCurrentInfluence = .6f; w.foamColor = new Color(.92f, .95f, .96f);
            w.simulationFoamWindCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(.08f, .15f), new Keyframe(.2f, 1), new Keyframe(1, 1));
            w.renderingLayerMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)2; w.simulationMask = true; w.maskRes = WaterSurface.WaterDecalRegionResolution.Resolution256; w.decalRegionSize = new Vector2(48, 48); w.decalRegionAnchor = go.transform; w.deformation = false; w.underWater = false;
            return w;
        }

        static Material OceanMaterial() => AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Root + "/ThirdParty/UnityWater/Rain/Shader Graphs_RainOcean.mat");

        static WaterDecal MakeRaftDecal()
        {
            string path = ProjectSetup.Root + "/Generated/Materials/RaftWaterDecal.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("OceanRaft/RaftWaterDecal")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Region", 24); m.SetVector("_Half", new Vector4(3.05f, 4.05f)); m.SetVector("_Calm", new Vector4(.93f, .28f, .95f, 0)); EditorUtility.SetDirty(m);
            var go = new GameObject("Raft Water Decal"); var d = go.AddComponent<WaterDecal>(); d.regionSize = new Vector2(24, 24); d.resolution = new Vector2Int(512, 512); d.updateMode = CustomRenderTextureUpdateMode.Realtime; d.material = m; d.surfaceFoamDimmer = 1; d.deepFoamDimmer = 1; return d;
        }

        static void MakeExcluder(Transform raft)
        {
            // 覆蓋甲板與船艙的薄板，標記過的像素不會畫出海水
            var mb = new MeshBuilder(); void Rect(float x0, float z0, float x1, float z1, float y) { int a = mb.Vert(new Vector3(x0, y, z0), Vector3.up, Vector2.zero), b = mb.Vert(new Vector3(x0, y, z1), Vector3.up, Vector2.up), c = mb.Vert(new Vector3(x1, y, z1), Vector3.up, Vector2.one), d = mb.Vert(new Vector3(x1, y, z0), Vector3.up, Vector2.right); mb.Quad(a, b, c, d); }
            Rect(-2.98f, -3.98f, 2.98f, 3.98f, .02f);
            // 船艙內牆下半部也加上標記，大浪高過甲板時室內仍看不到海水
            void Wall(Vector3 p, Vector3 q) { var n = Vector3.Cross(Vector3.up, q - p).normalized; int a = mb.Vert(p, n, Vector2.zero), b = mb.Vert(q, n, Vector2.right), c = mb.Vert(q + Vector3.up * .92f, n, Vector2.one), d = mb.Vert(p + Vector3.up * .92f, n, Vector2.up); mb.Quad(a, b, c, d); mb.Quad(d, c, b, a); }
            const float wx0 = -.355f, wx1 = 2.555f, wz0 = -2.555f, wz1 = -.145f; Wall(new Vector3(wx0, .02f, wz0), new Vector3(wx0, .02f, wz1)); Wall(new Vector3(wx1, .02f, wz0), new Vector3(wx1, .02f, wz1)); Wall(new Vector3(wx0, .02f, wz0), new Vector3(wx1, .02f, wz0)); Wall(new Vector3(.98f, .02f, wz1), new Vector3(wx1, .02f, wz1));
            var mesh = MeshStore.Save(mb.ToMesh("WaterExcluder"));
            var go = new GameObject("Water Excluder"); go.transform.SetParent(raft, false); var ex = go.AddComponent<WaterExcluder>(); var r = new GameObject("Water Excluder Renderer", typeof(MeshFilter), typeof(MeshRenderer)); r.transform.SetParent(go.transform, false);
            var mr = r.GetComponent<MeshRenderer>(); mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/Material/MaterialWaterExclusion.mat"); mr.shadowCastingMode = ShadowCastingMode.Off;
            var so = new SerializedObject(ex); so.FindProperty("m_ExclusionRenderer").objectReferenceValue = r; so.FindProperty("m_InternalMesh").objectReferenceValue = mesh; so.ApplyModifiedPropertiesWithoutUndo(); ex.SetExclusionMesh(mesh);
        }

        static Camera MakeCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" }; var c = go.AddComponent<Camera>(); go.AddComponent<AudioListener>(); var h = go.AddComponent<HDAdditionalCameraData>();
            c.nearClipPlane = .04f; c.farClipPlane = 60000; c.fieldOfView = 62; h.antialiasing = HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing; h.SMAAQuality = HDAdditionalCameraData.SMAAQualityLevel.High; h.dithering = true; h.stopNaNs = true; h.allowDynamicResolution = true;
            h.customRenderingSettings = true; ref var fs = ref h.renderingPathCustomFrameSettings; ref var mk = ref h.renderingPathCustomFrameSettingsOverrideMask;
            void On(FrameSettingsField f, bool v, ref FrameSettings s, ref FrameSettingsOverrideMask m) { s.SetEnabled(f, v); m.mask[(uint)f] = true; }
            foreach (var f in new[] { FrameSettingsField.Water, FrameSettingsField.WaterDecals, FrameSettingsField.WaterExclusion, FrameSettingsField.SSR, FrameSettingsField.TransparentSSR, FrameSettingsField.VolumetricClouds, FrameSettingsField.Volumetrics, FrameSettingsField.ReprojectionForVolumetrics, FrameSettingsField.SSAO, FrameSettingsField.ContactShadows, FrameSettingsField.AtmosphericScattering, FrameSettingsField.Decals }) On(f, true, ref fs, ref mk);
            foreach (var f in new[] { FrameSettingsField.MotionBlur, FrameSettingsField.SSGI, FrameSettingsField.LensFlareScreenSpace }) On(f, false, ref fs, ref mk);
            return c;
        }
    }

    /// 集中存放產生的網格
    public static class MeshStore
    {
        const string Path = ProjectSetup.Root + "/Generated/Meshes.asset"; static bool _open;
        public static void Begin() { ProjectSetup.EnsureFolder(ProjectSetup.Root + "/Generated"); AssetDatabase.DeleteAsset(Path); _open = false; }
        public static Mesh Save(Mesh m) { if (!_open) { AssetDatabase.CreateAsset(m, Path); _open = true; } else AssetDatabase.AddObjectToAsset(m, Path); return m; }

        /// 將 Assembly 轉為子物件
        public static void Emit(Assembly a, Transform parent, string name, bool shadows = true)
        {
            foreach (var kv in a.parts.OrderBy(k => k.Key.name))
            {
                if (kv.Value.t.Count == 0) continue; var go = new GameObject(name + "_" + kv.Key.name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false);
                go.GetComponent<MeshFilter>().sharedMesh = Save(kv.Value.ToMesh(go.name)); var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = kv.Key; r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes; r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            }
        }
    }
}
