using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft.EditorTools
{
    /// 以貼圖名稱建立 PBR 材質。所有材質皆由此產生，可完整重建。
    public static class Mats
    {
        const string Dir = ProjectSetup.Root + "/Generated/Materials", Tex = ProjectSetup.Root + "/ThirdParty/Textures/", Mdl = ProjectSetup.Root + "/ThirdParty/Models/";
        static readonly Dictionary<string, Material> _cache = new();
        public static Shader Raft => Shader.Find("OceanRaft/RaftLit");
        public static void Reset() { _cache.Clear(); ProjectSetup.EnsureFolder(Dir); }

        public class Opt
        {
            public Color tint = Color.white; public float tile = 1, tileV = 0, normal = 1, smoothMin = 0, smoothMax = 1, metalMax = 1, aoMin = 0;
            public bool cutout, doubleSided, wet = true, transparent; public Color emissive = Color.black; public float cutoff = .4f, emissiveExposure = 1;
        }

        public static Texture2D T(string path) => new[] { ".jpg", ".png" }.Select(e => AssetDatabase.LoadAssetAtPath<Texture2D>(path + e)).FirstOrDefault(x => x != null);

        /// 自 ThirdParty/Textures 建立可平鋪材質
        public static Material Tiled(string name, string tex, Opt o = null) => Make(name, Tex + tex, o ?? new Opt());

        public static Material Make(string name, string texBase, Opt o)
        {
            if (_cache.TryGetValue(name, out var c) && c != null) return c;
            string path = $"{Dir}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("HDRP/Lit"); m.enableInstancing = true;
            var bc = texBase == null ? null : T(texBase + "_BC"); var n = texBase == null ? null : T(texBase + "_N"); var mk = texBase == null ? null : T(texBase + "_M");
            if (texBase != null && bc == null) Debug.LogWarning($"[OceanRaft] 缺少貼圖 {texBase}_BC");
            m.SetColor("_BaseColor", o.tint); m.SetTexture("_BaseColorMap", bc);
            var sc = new Vector2(o.tile, o.tileV == 0 ? o.tile : o.tileV); m.SetTextureScale("_BaseColorMap", sc);
            m.SetTexture("_NormalMap", n); m.SetFloat("_NormalScale", o.normal); m.SetTexture("_MaskMap", mk);
            m.SetFloat("_SmoothnessRemapMin", o.smoothMin); m.SetFloat("_SmoothnessRemapMax", o.smoothMax);
            m.SetFloat("_MetallicRemapMin", 0); m.SetFloat("_MetallicRemapMax", o.metalMax); m.SetFloat("_AORemapMin", o.aoMin); m.SetFloat("_AORemapMax", 1);
            m.SetFloat("_Smoothness", o.smoothMax * .5f); m.SetFloat("_Metallic", mk == null ? o.metalMax : 0);
            m.SetFloat("_AlphaCutoffEnable", o.cutout ? 1 : 0); m.SetFloat("_AlphaCutoff", o.cutoff);
            m.SetFloat("_DoubleSidedEnable", o.doubleSided ? 1 : 0); m.SetFloat("_DoubleSidedNormalMode", 1);
            m.SetFloat("_SurfaceType", o.transparent ? 1 : 0); m.SetFloat("_SupportDecals", 1);
            if (o.transparent) { m.SetFloat("_ReceivesSSRTransparent", 0); m.SetFloat("_EnableFogOnTransparent", 1); }
            m.SetColor("_EmissiveColor", o.emissive); m.SetColor("_EmissiveColorLDR", Color.black); m.SetFloat("_EmissiveExposureWeight", o.emissiveExposure); m.SetTexture("_EmissiveColorMap", o.emissive.maxColorComponent > 0 ? bc : null);
            HDMaterial.ValidateMaterial(m);
            if (o.wet && !o.transparent) { var rq = m.renderQueue; m.shader = Raft; m.renderQueue = rq; } // 保留 HDRP 驗證後的關鍵字
            EditorUtility.SetDirty(m); _cache[name] = m; return m;
        }

        /// 取得第三方模型的材質：以 FBX 材質名稱比對貼圖組
        public static Material ForModel(string modelId, Material src, Opt o = null)
        {
            string dir = Mdl + modelId; var sets = Directory.GetFiles(dir, "*_BC.*").Where(f => !f.EndsWith(".meta")).Select(f => { var s = Path.GetFileNameWithoutExtension(f); return s[..^3]; }).Distinct().ToList();
            string want = (src != null ? src.name : modelId).ToLowerInvariant(); if (sets.Count == 0) return null;
            string best = sets.OrderByDescending(s => Score(s.ToLowerInvariant(), want)).First();
            o ??= new Opt(); bool alpha = T($"{dir}/{best}_BC") is { } t && AssetDatabase.GetAssetPath(t).EndsWith(".png"); if (alpha) { o.cutout = true; }
            return Make("M_" + best + (o.wet ? "" : "_dry"), $"{dir}/{best}", o);
        }

        static float Score(string s, string want)
        {
            if (s == want) return 1000; int p = 0; while (p < s.Length && p < want.Length && s[p] == want[p]) p++;
            var a = s.Split('_'); var b = want.Split('_'); return p + a.Intersect(b).Count() * 10 - Mathf.Abs(s.Length - want.Length) * .5f;
        }

        // 常用材質
        public static Material Deck => Tiled("Deck", "rough_wood", new Opt { tint = new Color(1.0f, .96f, .90f), normal = 1.1f, smoothMax = .8f });
        public static Material DeckWarm => Tiled("DeckWarm", "rough_wood", new Opt { tint = new Color(1f, .82f, .63f), normal = 1.1f, smoothMax = .8f });
        public static Material WoodDark => Tiled("WoodDark", "rough_wood", new Opt { tint = new Color(.62f, .50f, .40f), normal = 1.1f, smoothMax = .8f });
        public static Material WoodPale => Tiled("WoodPale", "rough_wood", new Opt { tint = new Color(1.08f, 1.0f, .88f), normal = .9f, smoothMax = .75f });
        public static Material Log => Tiled("Log", "rough_wood", new Opt { tint = new Color(.88f, .78f, .66f), normal = 1.3f, smoothMax = .8f });
        public static Material Bark => Tiled("Bark", "pine_bark", new Opt { tint = new Color(.85f, .82f, .78f), normal = 1.2f, smoothMax = .7f });
        public static Material Rope => Tiled("Rope", "Rope001", new Opt { tint = new Color(1f, .92f, .78f), normal = 1.2f, smoothMax = .5f, metalMax = 0 });
        public static Material RopeGrey => Tiled("RopeGrey", "Rope002", new Opt { tint = new Color(1.1f, 1.05f, .95f), normal = 1.2f, smoothMax = .5f, metalMax = 0 });
        public static Material Tin => Tiled("Tin", "corrugated_iron_02", new Opt { tint = new Color(1.0f, .93f, .86f), normal = 1.2f });
        public static Material Rust => Tiled("Rust", "rust_coarse_01", new Opt { });
        public static Material Canvas => Tiled("Canvas", "hessian_230", new Opt { tint = new Color(1.05f, .98f, .84f), normal = .7f, smoothMax = .35f, metalMax = 0, tile = 2, doubleSided = false });
        public static Material Sail => Tiled("Sail", "rough_linen", new Opt { tint = new Color(1.12f, .97f, .74f), normal = 1.1f, smoothMax = .35f, metalMax = 0, tile = 1.5f, doubleSided = true });
        public static Material Tarp => Tiled("Tarp", "rough_linen", new Opt { tint = new Color(.35f, .42f, .33f), normal = .9f, smoothMax = .5f, metalMax = 0, tile = 1.5f });
        public static Material Wool => Tiled("Wool", "poly_wool_herringbone", new Opt { tint = new Color(.60f, .27f, .21f), normal = 1.6f, smoothMax = .3f, metalMax = 0, wet = false, tile = .55f });
        public static Material WoolBlue => Tiled("WoolBlue", "knitted_fleece", new Opt { tint = new Color(.75f, 1.05f, 1.35f), normal = 1.2f, smoothMax = .3f, metalMax = 0, wet = false });
        public static Material Linen => Tiled("Linen", "rough_linen", new Opt { tint = new Color(1.4f, 1.12f, .74f), normal = 1f, smoothMax = .3f, metalMax = 0, wet = false });
        public static Material Leather => Tiled("Leather", "brown_leather", new Opt { tint = new Color(.9f, .8f, .7f), smoothMax = .8f, metalMax = 0 });
        public static Material Soil => Tiled("Soil", "farm_soil", new Opt { tint = new Color(.6f, .55f, .5f), normal = 1.5f, smoothMax = .6f, metalMax = 0 });
        public static Material Clay => Tiled("Clay", "castle_brick_02_red", new Opt { tint = new Color(.8f, .72f, .66f), normal = 1.4f, metalMax = 0, tile = 1f });
        public static Material BluePaint => Tiled("BluePaint", "blue_metal_plate", new Opt { tint = new Color(1f, 1.05f, 1.05f), normal = 1.1f });
        public static Material RedPaint => Tiled("RedPaint", "rusty_painted_metal", new Opt { normal = 1.1f });
        public static Material GreenPaint => Tiled("GreenPaint", "green_metal_rust", new Opt { normal = 1.1f });
        public static Material Net => Tiled("Net", "Net004A", new Opt { tint = new Color(3.2f, 3.0f, 2.2f), cutout = true, doubleSided = true, metalMax = 0, smoothMax = .4f, tile = 1.3f, cutoff = .3f });
        public static Material Brass => Make("Brass", null, new Opt { tint = new Color(.78f, .57f, .28f), metalMax = 1, smoothMax = 1.35f });
        public static Material Copper => Make("Copper", null, new Opt { tint = new Color(.72f, .40f, .27f), metalMax = 1, smoothMax = 1.2f });
        public static Material Glass { get { var m = Make("Glass", null, new Opt { tint = new Color(.95f, .90f, .80f, .10f), metalMax = 0, smoothMax = 1.9f, transparent = true, wet = false }); m.SetFloat("_ReceivesSSRTransparent", 0); return m; } }
        public static Material BasinWater => Make("BasinWater", null, new Opt { tint = new Color(.07f, .115f, .115f), metalMax = 0, smoothMax = 1.92f, wet = false });
        public static Material Chart => Make("SeaChart", ProjectSetup.Root + "/Generated/Art/SeaChart", new Opt { metalMax = 0, smoothMax = .3f, wet = false });
        public static Material FishSkin => Make("FishSkin", ProjectSetup.Root + "/Generated/Birds/Fish", new Opt { metalMax = 1, smoothMax = 1 });
        public static Material Coal => Tiled("Coal", "farm_soil", new Opt { tint = new Color(.10f, .09f, .09f), normal = 2f, smoothMax = .6f, metalMax = 0, wet = false, tile = 2 });
        public static Material LampGlass { get { var m = Make("LampGlass", null, new Opt { tint = new Color(1f, .86f, .62f, .06f), metalMax = 0, smoothMax = 1.9f, transparent = true, wet = false }); m.SetFloat("_ReceivesSSRTransparent", 0); return m; } }
        public static Material Embers => Make("Embers", ProjectSetup.Root + "/Generated/Art/Embers", new Opt { tint = new Color(.06f, .05f, .05f), metalMax = 0, smoothMax = .2f, wet = false, emissive = new Color(1f, .20f, .03f) * 9f, emissiveExposure = .55f });
        public static Material RedCloth => Tiled("RedCloth", "rough_linen", new Opt { tint = new Color(.85f, .16f, .10f), normal = .8f, smoothMax = .35f, metalMax = 0, doubleSided = true });
        public static Material LaundryBlue => Tiled("LaundryBlue", "rough_linen", new Opt { tint = new Color(.42f, .55f, .66f), normal = .9f, smoothMax = .3f, metalMax = 0, doubleSided = true });
        public static Material LaundryPale => Tiled("LaundryPale", "rough_linen", new Opt { tint = new Color(1.25f, 1.08f, .86f), normal = .9f, smoothMax = .3f, metalMax = 0, doubleSided = true });
        public static Material Iron => Tiled("Iron", "rust_coarse_01", new Opt { tint = new Color(.42f, .40f, .40f), smoothMax = .8f });
    }
}
