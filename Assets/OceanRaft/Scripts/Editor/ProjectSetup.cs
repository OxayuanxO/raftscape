using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft.EditorTools
{
    /// 建立四段畫質的 HDRP Asset、Quality Level 與 Player 設定。可重複執行。
    public static class ProjectSetup
    {
        public const string Root = "Assets/OceanRaft";
        public const string SettingsDir = Root + "/Settings";
        public static readonly string[] Tiers = { "Low", "Medium", "High", "Ultra" };

        [MenuItem("OceanRaft/1 專案與畫質設定")]
        public static void Run()
        {
            EnsureFolder(SettingsDir);
            var assets = new HDRenderPipelineAsset[4];
            for (int i = 0; i < 4; i++) assets[i] = BuildAsset(i);
            AssetDatabase.SaveAssets();
            GraphicsSettings.defaultRenderPipeline = assets[2];
            WriteQualityLevels(assets);
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[OceanRaft] ProjectSetup 完成");
        }

        static HDRenderPipelineAsset BuildAsset(int tier)
        {
            string path = $"{SettingsDir}/HDRP_{Tiers[tier]}.asset";
            var a = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(path);
            if (a == null)
            {
                a = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
                AssetDatabase.CreateAsset(a, path);
            }
            var s = a.currentPlatformRenderPipelineSettings;
            s.supportedLitShaderMode = RenderPipelineSettings.SupportedLitShaderMode.DeferredOnly;
            s.colorBufferFormat = tier >= 3 ? RenderPipelineSettings.ColorBufferFormat.R16G16B16A16
                                            : RenderPipelineSettings.ColorBufferFormat.R11G11B10;
            s.supportShadowMask = false;
            s.supportSSR = true;
            s.supportSSRTransparent = true;
            s.supportSSAO = true;
            s.supportSSGI = false;
            s.supportSubsurfaceScattering = false;
            s.supportVolumetrics = true;
            s.supportVolumetricClouds = true;
            s.supportLightLayers = true;
            s.supportWater = true;
            s.waterSimulationResolution = tier == 0 ? WaterSimulationResolution.Medium128 : WaterSimulationResolution.High256;
            s.supportWaterExclusion = true;
            s.supportWaterDecals = true;
            s.supportWaterHorizontalDeformation = false;
            s.waterDecalAtlasSize = WaterAtlasSize.AtlasSize1024;
            s.maximumWaterDecalCount = 32;
            s.waterScriptInteractionsMode = WaterScriptInteractionsMode.GPUReadback;
            s.supportDistortion = false;
            s.supportTransparentBackface = false;
            s.supportTransparentDepthPrepass = true;
            s.supportTransparentDepthPostpass = false;
            s.supportCustomPass = false;
            s.supportMotionVectors = true;
            s.supportDecals = true;
            s.supportDecalLayers = false;
            s.supportSurfaceGradient = false;
            s.supportDitheringCrossFade = true;
            s.supportTerrainHole = false;
            s.supportRuntimeAOVAPI = false;
            s.supportScreenSpaceLensFlare = false;
            s.supportDataDrivenLensFlare = false;
            s.supportHighQualityLineRendering = false;
            s.supportProbeVolumeScenarios = false;
            s.supportRayTracing = false;

            var ll = s.lightLoopSettings;
            ll.maxDirectionalLightsOnScreen = 4;
            ll.maxPunctualLightsOnScreen = 64;
            ll.maxAreaLightsOnScreen = 8;
            ll.maxDecalsOnScreen = 128;
            ll.skyReflectionSize = tier <= 1 ? SkyResolution.SkyResolution128 : SkyResolution.SkyResolution256;
            ll.supportFabricConvolution = false;
            s.lightLoopSettings = ll;

            var sh = s.hdShadowInitParams;
            sh.maxShadowRequests = 64;
            sh.maxDirectionalShadowMapResolution = tier >= 2 ? 2048 : 1024;
            sh.maxPunctualShadowMapResolution = tier >= 2 ? 1024 : 512;
            int atlas = tier >= 3 ? 4096 : 2048;
            sh.punctualLightShadowAtlas.shadowAtlasResolution = atlas;
            sh.punctualLightShadowAtlas.useDynamicViewportRescale = true;
            sh.cachedPunctualLightShadowAtlas = 512;
            sh.cachedAreaLightShadowAtlas = 512;
            sh.areaLightShadowAtlas.shadowAtlasResolution = 512;
            sh.punctualShadowFilteringQuality = tier == 0 ? HDShadowFilteringQuality.Low : HDShadowFilteringQuality.Medium;
            sh.directionalShadowFilteringQuality = tier == 0 ? HDShadowFilteringQuality.Low
                : tier == 3 ? HDShadowFilteringQuality.High : HDShadowFilteringQuality.Medium;
            sh.supportScreenSpaceShadows = false;
            s.hdShadowInitParams = sh;

            var dr = s.dynamicResolutionSettings;
            dr.enabled = tier < 2;           // 只有低、中縮放解析度，比例由 QualityManager 控制
            dr.advancedUpscalerNames = new System.Collections.Generic.List<string>(); // HDRP 預設放了 STP，會取代 SMAA 並跨格累積；水面沒有 motion vectors，會糊掉或出現網點
            dr.dynResType = DynamicResolutionType.Hardware;
            dr.minPercentage = 50;
            dr.maxPercentage = 100;
            dr.upsampleFilter = DynamicResUpscaleFilter.EdgeAdaptiveScalingUpres;
            dr.forceResolution = false;
            s.dynamicResolutionSettings = dr;

            var de = s.decalSettings;
            de.atlasWidth = de.atlasHeight = 1024;
            de.drawDistance = 60;
            s.decalSettings = de;

            a.currentPlatformRenderPipelineSettings = s;
            EditorUtility.SetDirty(a);
            return a;
        }

        static void WriteQualityLevels(HDRenderPipelineAsset[] assets)
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var arr = so.FindProperty("m_QualitySettings");
            arr.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                var q = arr.GetArrayElementAtIndex(i);
                q.FindPropertyRelative("name").stringValue = Tiers[i];
                q.FindPropertyRelative("customRenderPipeline").objectReferenceValue = assets[i];
                var ex = q.FindPropertyRelative("excludedTargetPlatforms"); if (ex != null) ex.ClearArray(); // 範本把「低」排除在 Windows 之外，會讓 exe 的畫質整個錯位
                Set(q, "vSyncCount", 1);
                Set(q, "globalTextureMipmapLimit", i == 0 ? 1 : 0);
                Set(q, "anisotropicTextures", 1);
                SetF(q, "lodBias", i == 0 ? 0.7f : i == 3 ? 2f : 1.25f);
                Set(q, "streamingMipmapsActive", 1, true);
                SetF(q, "streamingMipmapsMemoryBudget", i <= 1 ? 768 : i == 2 ? 1024 : 2048);
                Set(q, "skinWeights", 2);
            }
            var cur = so.FindProperty("m_CurrentQuality");
            if (cur != null) cur.intValue = 2;
            var map = so.FindProperty("m_PerPlatformDefaultQuality");
            if (map != null && map.isArray)
                for (int i = 0; i < map.arraySize; i++) map.GetArrayElementAtIndex(i).FindPropertyRelative("second").intValue = 2;
            so.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(2, true);
        }

        static void Set(SerializedProperty q, string n, int v, bool isBool = false)
        {
            var p = q.FindPropertyRelative(n);
            if (p == null) return;
            if (isBool) p.boolValue = v != 0; else p.intValue = v;
        }

        static void SetF(SerializedProperty q, string n, float v)
        {
            var p = q.FindPropertyRelative(n);
            if (p != null) p.floatValue = v;
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "OceanRaft";
            PlayerSettings.productName = "OceanRaft";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12 });
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.gcIncremental = true;
            PlayerSettings.graphicsJobs = true;
            PlayerSettings.useHDRDisplay = false;
            // 1 = 只使用新的 Input System
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var h = so.FindProperty("activeInputHandler");
            if (h != null) h.intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// 開啟水面貼花的「遮罩與海流」輸出（HDRP 全域設定，內部類別，用序列化屬性寫入）
        public static bool EnableWaterDecalMask()
        {
            var gs = UnityEngine.Rendering.GraphicsSettings.GetSettingsForRenderPipeline<UnityEngine.Rendering.HighDefinition.HDRenderPipeline>(); if (gs == null) return false; var so = new SerializedObject(gs); var it = so.GetIterator(); bool ok = false;
            while (it.Next(true)) if (it.name == "m_EnableMaskAndCurrentWaterDecals") { it.boolValue = true; ok = true; }
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(gs); AssetDatabase.SaveAssetIfDirty(gs); return ok;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
