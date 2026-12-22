using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft.EditorTools
{
    /// 天氣特效、鳥類、玩家、介面與聲音等執行期系統的場景配置。
    public static partial class SceneBuilder
    {
        static Shader Sh(string n) { var s = Shader.Find(n); if (s == null) Debug.LogError("[OceanRaft] 找不到著色器 " + n); return s; }

        static partial void Extend(GameObject sys, GameObject raft, Camera cam, WaterSurface water)
        {
            var fx = new GameObject("Weather FX");
            var rain = fx.AddComponent<RainFx>(); rain.raft = raft.transform; rain.cam = cam; rain.rainShader = Sh("OceanRaft/RainFx"); rain.veilShader = Sh("OceanRaft/RainVeil");
            rain.roofRect = new[] { new Vector4(-.60f, -2.85f, 2.80f, .04f), new Vector4(-.57f, -.12f, 2.70f, 1.38f) }; rain.roofH = new[] { new Vector4(2.33f, 2.27f, 2.41f), new Vector4(2.20f, 2.31f, 2.12f) };
            rain.eaves = new[] { new Vector3(-.60f, 2.24f, -2.86f), new Vector3(2.80f, 2.24f, -2.86f), new Vector3(-.61f, 2.27f, -2.8f), new Vector3(-.61f, 2.36f, -.05f), new Vector3(2.81f, 2.27f, -2.8f), new Vector3(2.81f, 2.36f, -.05f), new Vector3(-.58f, 2.28f, 0f), new Vector3(-.58f, 2.10f, 1.36f), new Vector3(2.71f, 2.28f, 0f), new Vector3(2.71f, 2.10f, 1.36f), new Vector3(-.5f, 2.02f, 1.50f), new Vector3(2.7f, 2.02f, 1.50f) };
            var lg = new GameObject("Lightning Light"); lg.transform.SetParent(fx.transform, false); var hd = lg.AddHDLight(LightType.Directional); var l = lg.GetComponent<Light>(); l.lightUnit = LightUnit.Lux; l.intensity = 0; hd.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)3; l.color = new Color(.78f, .86f, 1f); hd.EnableShadows(false); hd.interactsWithSky = false; hd.affectsVolumetric = false; l.enabled = false;
            var sf = fx.AddComponent<SkyFx>(); sf.cam = cam; sf.shader = Sh("OceanRaft/SkyFx"); sf.boltLight = l;
            Life(sys, raft, cam, water);
        }
    }
}
