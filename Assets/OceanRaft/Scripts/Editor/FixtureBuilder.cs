using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft.EditorTools
{
    /// 會動、會發光、可互動的部分：門窗、桅杆與船帆、晾曬布、火把、燈籠、儲物箱、熔爐。
    public static partial class RaftBuilder
    {
        static Material FlameMat() { string p = ProjectSetup.Root + "/Generated/Materials/Flame.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(Shader.Find("OceanRaft/Flame")); AssetDatabase.CreateAsset(m, p); } m.renderQueue = 3020; EditorUtility.SetDirty(m); return m; }
        static Mesh _quad; static Mesh FlameQuad() { if (_quad != null && AssetDatabase.Contains(_quad)) return _quad; const int n = 10; var mb = new MeshBuilder(); for (int i = 0; i <= n; i++) for (int k = 0; k < 2; k++) mb.Vert(new Vector3(k - .5f, i / (float)n, 0), Vector3.back, new Vector2(k, i / (float)n)); for (int i = 0; i < n; i++) mb.Quad(i * 2, i * 2 + 2, i * 2 + 3, i * 2 + 1); var m = mb.ToMesh("FlameQuad"); m.bounds = new Bounds(Vector3.up * .5f, Vector3.one * 2); return _quad = MeshStore.Save(m); }

        public static Interactable Act(Transform parent, ActKind k, string label, Vector3 c, float radius, Zone z, float reach = 2.1f) { var go = new GameObject("Act " + k + " " + label); go.transform.SetParent(parent, false); go.transform.localPosition = c; var a = go.AddComponent<Interactable>(); a.kind = k; a.label = label; a.radius = radius; a.zone = z; a.reach = reach; return a; }

        static FireSource MakeFire(GameObject host, FireKind kind, Vector3 flamePos, Vector2 flameSize, float lumen, float kelvin, float range, bool shadow, bool sheltered, string label, float detail)
        {
            var lg = new GameObject("Light"); lg.transform.SetParent(host.transform, false); lg.transform.localPosition = flamePos + Vector3.up * flameSize.y * .45f; var hd = lg.AddHDLight(LightType.Point); var l = lg.GetComponent<Light>();
            l.lightUnit = LightUnit.Lumen; l.intensity = lumen / (4 * Mathf.PI); l.useColorTemperature = true; l.colorTemperature = kelvin; l.color = new Color(1f, .97f, .90f); l.range = range; l.shapeRadius = kind == FireKind.Torch ? .06f : .022f; hd.affectsVolumetric = true; hd.volumetricDimmer = .5f; hd.applyRangeAttenuation = true;
            hd.EnableShadows(shadow); if (shadow) { hd.SetShadowResolutionOverride(false); hd.SetShadowResolutionLevel(1); hd.shadowNearPlane = .05f; hd.shadowDimmer = .93f; hd.volumetricShadowDimmer = 1; hd.normalBias = .6f; hd.slopeBias = .5f; hd.softnessScale = 1.4f; }
            hd.fadeDistance = 90; hd.shadowFadeDistance = 60; hd.volumetricFadeDistance = 60;
            var fg = new GameObject("Flame", typeof(MeshFilter), typeof(MeshRenderer)); fg.transform.SetParent(host.transform, false); fg.transform.localPosition = flamePos; fg.GetComponent<MeshFilter>().sharedMesh = FlameQuad(); var fr = fg.GetComponent<MeshRenderer>(); string mp = ProjectSetup.Root + "/Generated/Materials/Flame_" + kind + ".mat"; var fm = AssetDatabase.LoadAssetAtPath<Material>(mp); if (fm == null) { fm = new Material(FlameMat()); AssetDatabase.CreateAsset(fm, mp); } fm.shader = Shader.Find("OceanRaft/Flame"); fm.renderQueue = 3020; fm.SetVector("_Size", new Vector4(flameSize.x, flameSize.y)); fm.SetFloat("_Detail", detail); EditorUtility.SetDirty(fm);
            fr.sharedMaterial = fm; fr.shadowCastingMode = ShadowCastingMode.Off; fr.receiveShadows = false; fr.lightProbeUsage = LightProbeUsage.Off;
            // 火把的漫射光不照海面，否則會染成一片均勻的紅；燈籠較弱，保留附近的亮度
            if (kind != FireKind.Torch && kind != FireKind.Cabin) lg.GetComponent<HDAdditionalLightData>().lightlayersMask = UnityEngine.Rendering.HighDefinition.RenderingLayerMask.LightLayerDefault | UnityEngine.Rendering.HighDefinition.RenderingLayerMask.RenderingLayer2;
            Light gl = null; if (kind != FireKind.Cabin) // 只照水面的高光燈：讓火光在海面留下被波浪打碎的光紋
            {
                var gg = new GameObject("Water Glint"); gg.transform.SetParent(lg.transform, false); var gh = gg.AddHDLight(LightType.Point); gl = gg.GetComponent<Light>(); gl.lightUnit = LightUnit.Lumen; gl.intensity = l.intensity; gl.useColorTemperature = true; gl.colorTemperature = kelvin; gl.color = l.color; gl.range = 22; gl.shapeRadius = .42f; gh.affectDiffuse = false; gh.affectsVolumetric = false; gh.EnableShadows(false); gh.lightlayersMask = UnityEngine.Rendering.HighDefinition.RenderingLayerMask.RenderingLayer2; gh.fadeDistance = 90;
            }
            var f = host.AddComponent<FireSource>(); f.glint = gl; f.glintGain = kind == FireKind.Torch ? 1.9f : 2.4f; f.kind = kind; f.lamp = l; f.flame = fr; f.lumen = lumen; f.kelvin = kelvin; f.castShadow = shadow; f.sheltered = sheltered; f.label = label; f.flameRoot = fg.transform; return f;
        }

        static void AddFireAct(Transform raft, FireSource f, Zone z, float radius, float reach = 2.4f) { var go = new GameObject("Act"); go.transform.SetParent(f.transform, false); go.transform.localPosition = f.flameRoot.localPosition; var a = go.AddComponent<Interactable>(); a.kind = ActKind.Fire; a.label = f.label; a.fire = f; a.zone = z; a.radius = radius; a.reach = reach; }

        static FireSource Torch(Transform raft, Vector3 p, Vector3 lean, bool shadow, string label)
        {
            var go = new GameObject("Torch " + label); go.transform.SetParent(raft, false); go.transform.localPosition = p; go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, lean.normalized); var a = new Assembly((int)(p.x * 100 + p.z * 37)); float H = 2.15f;
            a.Log(Mats.Bark, Mats.WoodPale, new Vector3(0, -.30f, 0), new Vector3(.01f, H, 0), .034f, .030f, 11); a.Lashing(Mats.Rope, new Vector3(0, .10f, 0), Vector3.up, .036f, 7, .009f); a.Lashing(Mats.Rope, new Vector3(0, .62f, 0), Vector3.up, .034f, 5, .008f);
            a.Lathe(Mats.Coal, new Vector3(.01f, H - .06f, 0), Quaternion.identity, new[] { new Vector2(.034f, 0), new Vector2(.052f, .03f), new Vector2(.060f, .09f), new Vector2(.056f, .16f), new Vector2(.036f, .20f), new Vector2(0, .215f) }, 14, 2, 2); for (int i = 0; i < 4; i++) a.Lashing(Mats.Coal, new Vector3(.01f, H - .02f + i * .045f, 0), new Vector3(a.R(-.2f, .2f), 1, a.R(-.2f, .2f)), .054f, 2, .010f);
            foreach (float y in new[] { -.07f, .04f, .15f }) { var ring = new List<Vector3>(); float r = .062f + (y + .07f) * .16f; for (int i = 0; i <= 20; i++) { float t = i / 20f * 6.2832f; ring.Add(new Vector3(.01f + Mathf.Cos(t) * r, H + y, Mathf.Sin(t) * r)); } a.Tube(Mats.Iron, ring, .0055f, 6, 4); } for (int i = 0; i < 6; i++) { float t = i * 1.047f; var d = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)); a.Tube(Mats.Iron, new[] { new Vector3(.01f, H - .16f, 0) + d * .034f, new Vector3(.01f, H - .07f, 0) + d * .062f, new Vector3(.01f, H + .05f, 0) + d * .082f, new Vector3(.01f, H + .19f, 0) + d * .102f }, .005f, 6, 4); }
            MeshStore.Emit(a, go.transform, "Torch"); var f = MakeFire(go, FireKind.Torch, new Vector3(.01f, H + .02f, 0), new Vector2(.30f, .52f), 2300, 2050, 18, shadow, false, label, 1f); f.sparks = Sparks(go.transform, new Vector3(.01f, H + .14f, 0)); AddFireAct(raft, f, Zone.Deck, .30f); return f;
        }

        /// 伸出船外的竹竿燈架，讓燈火直接照在水面上
        static void Boom(Assembly a, Vector3 p0, Vector3 p1, Vector3 lash, Vector3 stay)
        {
            a.Log(Mats.WoodPale, Mats.WoodPale, p0, p1, .026f, .015f, 10, .03f); var d = p1 - p0; for (int i = 1; i < 7; i++) a.Lathe(Mats.WoodPale, p0 + d * (i / 7f), Quaternion.FromToRotation(Vector3.up, d), new[] { new Vector2(.020f, -.006f), new Vector2(.029f - i * .0014f, 0), new Vector2(.020f, .006f) }, 10); // 竹節
            var q = p0 + d * Mathf.Clamp01(Vector3.Dot(lash - p0, d) / d.sqrMagnitude); a.Lashing(Mats.Rope, q, d + Vector3.up * .3f, .034f, 6, .007f); a.Rope(Mats.Rope, stay, p0 + d * .82f, .03f, .0055f); a.Lashing(Mats.Rope, p0 + d * .965f, d, .019f, 5, .005f);
        }

        static ParticleSystem Sparks(Transform parent, Vector3 p)
        {
            var go = new GameObject("Sparks"); go.transform.SetParent(parent, false); go.transform.localPosition = p; var ps = go.AddComponent<ParticleSystem>(); var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.7f); m.startSpeed = new ParticleSystem.MinMaxCurve(.25f, 1.1f); m.startSize = new ParticleSystem.MinMaxCurve(.004f, .011f); m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = -.035f; m.maxParticles = 60; m.playOnAwake = true;
            var e = ps.emission; e.rateOverTime = 5; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 16; sh.radius = .045f; sh.rotation = new Vector3(-90, 0, 0); var n = ps.noise; n.enabled = true; n.strength = .55f; n.frequency = 1.6f; n.scrollSpeed = .5f; var c = ps.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(1, .62f, .22f), 0), new GradientColorKey(new Color(1, .22f, .04f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.9f, .5f), new GradientAlphaKey(0, 1) }); c.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .02f; r.lengthScale = 1.4f; r.sharedMaterial = GlowMat("Spark", new Color(1, 1, 1), 30); r.shadowCastingMode = ShadowCastingMode.Off; return ps;
        }

        /// 自發光、無光照的粒子材質
        public static Material GlowMat(string name, Color c, float nits)
        {
            string p = ProjectSetup.Root + "/Generated/Materials/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(Shader.Find("OceanRaft/Glow")); AssetDatabase.CreateAsset(m, p); } m.shader = Shader.Find("OceanRaft/Glow"); m.SetColor("_Color", c); m.SetFloat("_Nits", nits); m.renderQueue = 3030; EditorUtility.SetDirty(m); return m;
        }

        static FireSource Lantern(Transform raft, string model, Vector3 hook, float hang, float scale, float lumen, float kelvin, bool shadow, FireKind kind, Zone z, string label, float ry = 0)
        {
            var go = new GameObject("Lantern " + label); go.transform.SetParent(raft, false); go.transform.localPosition = hook; go.transform.localRotation = Quaternion.Euler(0, ry, 0); bool wood = model == "wooden_lantern_01"; float top = (wood ? .505f : .29f) * scale; var a = new Assembly(5) { exposed = .3f };
            a.Tube(wood ? Mats.Rope : Mats.Iron, new[] { Vector3.zero, new Vector3(.003f, -hang * .5f, .002f), new Vector3(0, -hang - .012f, 0) }, wood ? .0045f : .0022f, 6, 10); a.Push(new Vector3(0, -hang - top, 0)); var pf = Load(model); if (pf) a.Model(pf, m => { string n = m ? m.name.ToLowerInvariant() : ""; return n.Contains("glass") ? Mats.LampGlass : Mats.ForModel(model, m); }, Vector3.zero, Quaternion.identity, scale, .03f, null, false); a.Pop();
            MeshStore.Emit(a, go.transform, "Lantern", false); float fy = wood ? .115f : .072f; var f = MakeFire(go, kind, new Vector3(0, -hang - top + fy * scale, 0), wood ? new Vector2(.075f, .115f) : new Vector2(.042f, .062f), lumen, kelvin, kind == FireKind.Cabin ? 7 : 11, shadow, true, label, .30f);
            var s = go.AddComponent<LanternSwing>(); s.length = hang + top * .62f; s.maxAngle = kind == FireKind.Cabin ? 24 : 46; s.windArea = kind == FireKind.Cabin ? .02f : wood ? .75f : 1f; AddFireAct(raft, f, z, .22f, hook.z < -5 ? 3.75f : Mathf.Abs(hook.x) > 3 || hook.z > 5 ? 3.1f : 2.4f); return f;
        }

        static void Fixtures(Transform raft)
        {
            // ── 門窗 ──
            var door = DoorLeaf(raft); var da = Act(raft, ActKind.Door, "門", new Vector3(.54f, 1.0f, CZ1), .42f, Zone.Any, 2.0f); da.part = door.transform; da.openEuler = new Vector3(0, -104, 0); da.on = true;
            for (int s = 0; s < 2; s++) { var leaf = Shutter(raft, s); var wa = Act(raft, ActKind.Window, "木窗", s == 0 ? new Vector3(CX0, 1.31f, WinPort.center.x) : new Vector3(WinStern.center.x, 1.31f, CZ0), .38f, Zone.Any, 2.1f); wa.part = leaf.transform; wa.openEuler = new Vector3(-72, 0, 0); wa.on = true; }
            // ── 桅杆、帆桁、支索 ──
            var a = new Assembly(303); Vector3 mt = new(-1.33f, 5.25f, .75f); a.Log(Mats.Log, Mats.WoodPale, new Vector3(-1.35f, -.35f, .75f), mt, .078f, .048f, 16, .04f); foreach (float y in new[] { .16f, .9f, 2.2f }) a.Lashing(Mats.Rope, new Vector3(-1.35f, y, .75f), Vector3.up, .074f, 7, .010f); a.Lathe(Mats.Brass, mt, Quaternion.identity, new[] { new Vector2(.05f, 0), new Vector2(.05f, .015f), new Vector2(.03f, .03f), new Vector2(.035f, .06f), new Vector2(0, .095f) }, 14);
            foreach (float s in new[] { -1f, 1f }) a.Beam(Mats.WoodDark, new Vector3(-1.35f + s * .62f, .03f, .75f), new Vector3(-1.35f + s * .07f, .72f, .75f), .06f, .06f); a.Beam(Mats.WoodDark, new Vector3(-2.05f, .035f, .75f), new Vector3(-.65f, .035f, .75f), .10f, .07f);
            Vector3 y0 = new(-2.78f, 4.62f, .86f), y1 = new(.10f, 4.66f, .86f); a.Log(Mats.WoodPale, Mats.WoodPale, y0, y1, .038f, .034f, 12); a.Lashing(Mats.Rope, new Vector3(-1.335f, 4.64f, .80f), new Vector3(.5f, 1, 0), .066f, 8, .010f); foreach (var e in new[] { y0, y1 }) a.Rope(Mats.Rope, mt - Vector3.up * .06f, e, .01f, .007f);
            foreach (var q in new[] { new Vector3(-3.02f, .10f, 3.0f), new Vector3(-3.02f, .10f, -2.2f), new Vector3(CX1 + .05f, RoofFront + .06f, CZ1 - .1f) }) { a.Rope(Mats.Rope, mt - Vector3.up * .15f, q, .10f, .009f, 18); a.Lashing(Mats.Rope, q, Vector3.up, .03f, 4, .008f); }
            // 收起的船帆
            var fu = new Assembly(9); fu.Sheet(Mats.Sail, (u, v) => { float an = v * 6.2832f, r = .085f * (.8f + .35f * Mathf.PerlinNoise(u * 14, 2)) * Mathf.Pow(Mathf.Clamp01(Mathf.Sin(u * Mathf.PI) * 6), .3f) * (1 - .16f * Mathf.Pow(Mathf.Abs(Mathf.Sin(u * Mathf.PI * 6)), 12)); return Vector3.Lerp(y0, y1, .03f + u * .94f) + new Vector3(0, -.075f + Mathf.Sin(an) * r * .9f, Mathf.Cos(an) * r + .02f); }, 70, 14, 3f, .7f, .006f, .02f); for (int i = 1; i < 6; i++) fu.Lashing(Mats.Rope, Vector3.Lerp(y0, y1, i / 6f) + new Vector3(0, -.05f, .015f), Vector3.right, .085f, 3, .007f, 1.1f);
            var fgo = new GameObject("Furled Sail"); fgo.transform.SetParent(raft, false); MeshStore.Emit(fu, fgo.transform, "Furled"); fgo.SetActive(false);
            Vector3 cl = new(-2.98f, .30f, -.15f), cr = new(CX0 + .02f, 2.0f, 1.08f); foreach (float s in new[] { -.07f, .07f }) a.Tube(Mats.WoodDark, new[] { cl + new Vector3(0, 0, -.09f), cl, cl + new Vector3(0, 0, .09f) }, .014f, 8, 3); a.Beam(Mats.WoodDark, cl - Vector3.up * .32f, cl + Vector3.up * .02f, .05f, .05f);
            var sail = Cloth(raft, "Sail", Mats.Sail, y0 + new Vector3(.10f, -.045f, .01f), y1 + new Vector3(-.10f, -.045f, .01f), 2.18f, 18, 15, new Vector2(1.6f, 1.3f), .55f, 1f); sail.tied = true; sail.tieLeft = cl; sail.tieRight = cr; sail.tieLength = .1f; sail.furledModel = fgo; sail.tieLength = 2.42f; sail.tieLengthRight = .72f; sail.ropeLeft = RopeLine(sail.transform, "Sheet L"); sail.ropeRight = RopeLine(sail.transform, "Sheet R"); sail.slack = 1.04f;
            var sa = Act(raft, ActKind.Sail, "船帆", new Vector3(-1.35f, 1.25f, .75f), .26f, Zone.Deck, 1.9f); sa.cloth = sail; for (int i = 0; i < 5; i++) for (int k = 0; k < 2; k++) { } // 帆繩固定在桅杆上
            a.Coil(Mats.Rope, new Vector3(-1.22f, 1.02f, .75f), .0f, 0); a.Rope(Mats.Rope, new Vector3(-1.29f, 4.5f, .80f), new Vector3(-1.29f, 1.30f, .80f), .02f, .008f, 10); a.Lashing(Mats.Rope, new Vector3(-1.35f, 1.25f, .75f), Vector3.up, .072f, 6, .010f);
            // 三角旗與晾曬布
            Cloth(raft, "Pennant", Mats.RedCloth, mt + new Vector3(0, -.08f, .05f), mt + new Vector3(0, -.36f, .05f), .85f, 14, 6, new Vector2(1, .4f), .7f, .35f, ClothSheet.Pin.LeftEdge, .15f);
            a.Log(Mats.Log, Mats.WoodPale, new Vector3(2.86f, -.2f, -3.86f), new Vector3(2.90f, 2.02f, -3.88f), .040f, .033f, 10); Vector3 l0 = new(2.62f, 1.98f, CZ0 - .06f), l1 = new(2.89f, 1.93f, -3.86f); a.Rope(Mats.Rope, l0, l1, .035f, .006f); a.Lashing(Mats.Rope, l1, Vector3.up, .036f, 4, .006f);
            Cloth(raft, "Towel", Mats.LaundryBlue, Vector3.Lerp(l0, l1, .10f) + Vector3.down * .02f, Vector3.Lerp(l0, l1, .46f) + Vector3.down * .035f, .72f, 9, 12, new Vector2(.6f, .9f), .55f, .55f); Cloth(raft, "Shirt", Mats.LaundryPale, Vector3.Lerp(l0, l1, .55f) + Vector3.down * .035f, Vector3.Lerp(l0, l1, .90f) + Vector3.down * .02f, .58f, 9, 10, new Vector2(.6f, .7f), .55f, .5f);
            // ── 燈架 ──
            a.Log(Mats.Log, Mats.WoodPale, new Vector3(-1.12f, -.2f, 3.90f), new Vector3(-1.10f, 1.98f, 3.92f), .036f, .030f, 10); Boom(a, new Vector3(-1.06f, .92f, 3.62f), new Vector3(-.92f, 2.10f, 5.62f), new Vector3(-1.10f, 1.10f, 3.92f), new Vector3(-1.10f, 1.95f, 3.92f));
            Boom(a, new Vector3(.76f, .85f, -3.20f), new Vector3(.95f, 1.98f, -5.55f), new Vector3(.71f, 1.0f, -3.48f), new Vector3(.72f, 1.66f, -3.47f)); Boom(a, new Vector3(-2.78f, .42f, .52f), new Vector3(-4.92f, 1.86f, .62f), new Vector3(-3.0f, .58f, .5f), new Vector3(-3.0f, .74f, .5f)); a.Log(Mats.Log, Mats.WoodPale, new Vector3(-2.80f, -.05f, .56f), new Vector3(-2.80f, .62f, .56f), .034f, .030f, 9); Boom(a, new Vector3(CX1 + .02f, 1.28f, -.66f), new Vector3(CX1 + 1.95f, 2.12f, -.60f), new Vector3(CX1 + .05f, 1.30f, -.66f), new Vector3(CX1 + .04f, 2.16f, -.66f));
            Furnace(a, raft); MeshStore.Emit(a, raft, "Rig");
            Lantern(raft, "wooden_lantern_01", new Vector3(1.32f, 2.03f, 1.10f), .06f, .78f, 620, 2150, true, FireKind.Lantern, Zone.Deck, "屋簷燈籠", 20); Lantern(raft, "Lantern_01", new Vector3(-4.85f, 1.80f, .617f), .06f, 1.3f, 520, 2050, false, FireKind.Lantern, Zone.Deck, "左舷燈籠", 40);
            Lantern(raft, "Lantern_01", new Vector3(.95f, 2.20f, -1.42f), .16f, 1.25f, 420, 2200, true, FireKind.Cabin, Zone.Cabin, "掛燈", 15); Lantern(raft, "wooden_lantern_01", new Vector3(-.925f, 2.06f, 5.55f), .06f, .66f, 460, 2080, false, FireKind.Lantern, Zone.Deck, "船頭燈籠", -25);
            Lantern(raft, "Lantern_01", new Vector3(.945f, 1.94f, -5.48f), .05f, 1.25f, 420, 2050, false, FireKind.Lantern, Zone.Deck, "船尾燈籠", 70); Lantern(raft, "Lantern_01", new Vector3(CX1 + 1.89f, 2.07f, -.60f), .06f, 1.3f, 520, 2050, false, FireKind.Lantern, Zone.Deck, "右舷燈籠", 0);
            Torch(raft, new Vector3(-2.92f, .02f, 3.70f), new Vector3(-.60f, 1, .48f), true, "船頭火把"); Torch(raft, new Vector3(2.93f, .02f, 1.02f), new Vector3(.66f, 1, .05f), false, "右舷火把"); Torch(raft, new Vector3(-2.92f, .02f, -3.74f), new Vector3(-.58f, 1, -.46f), true, "船尾火把");
            Chest(raft);
        }

        static LineRenderer RopeLine(Transform p, string n) { var go = new GameObject(n); go.transform.SetParent(p, false); var l = go.AddComponent<LineRenderer>(); l.useWorldSpace = false; l.positionCount = 16; l.widthMultiplier = .016f; l.sharedMaterial = Mats.Rope; l.textureMode = LineTextureMode.Tile; l.textureScale = new Vector2(.35f, 1); l.numCapVertices = 2; l.shadowCastingMode = ShadowCastingMode.On; l.startColor = l.endColor = new Color(.9f, .9f, .9f, 1); return l; }

        static ClothSheet Cloth(Transform raft, string name, Material m, Vector3 a, Vector3 b, float drop, int nx, int ny, Vector2 uv, float gain, float weight, ClothSheet.Pin pin = ClothSheet.Pin.TopEdge, float taper = 1)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(raft, false); var c = go.AddComponent<ClothSheet>(); c.a = a; c.b = b; c.drop = drop; c.nx = nx; c.ny = ny; c.uvScale = uv; c.windGain = gain; c.weight = weight; c.pin = pin; c.taper = taper; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.TwoSided; r.lightProbeUsage = LightProbeUsage.Off; return c;
        }

        static void Chest(Transform raft)
        {
            Vector3 p = new(-.735f, 0, -1.86f); float s = .84f; var a = new Assembly(31); a.Push(Vector3.zero, 0, 90, 0, s); var pf = Load("treasure_chest"); a.Model(pf, m => Mats.ForModel("treasure_chest", m), Vector3.zero, Quaternion.identity, 1, .02f, n => !n.EndsWith("_lid"), false); a.Pop(); var root = new GameObject("Chest"); root.transform.SetParent(raft, false); root.transform.localPosition = p; MeshStore.Emit(a, root.transform, "Chest");
            var hinge = new Vector3(0, .43f, .25f) * s; hinge = Quaternion.Euler(0, 90, 0) * hinge; var b = new Assembly(32); b.x = Matrix4x4.Translate(-hinge) * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, 90, 0), Vector3.one * s); b.Model(pf, m => Mats.ForModel("treasure_chest", m), Vector3.zero, Quaternion.identity, 1, .02f, n => n.EndsWith("_lid"), false); var lid = new GameObject("Lid"); lid.transform.SetParent(root.transform, false); lid.transform.localPosition = hinge; MeshStore.Emit(b, lid.transform, "ChestLid");
            // 箱內物品
            var c = new Assembly(33) { exposed = 0 }; Pillow(c, new Vector3(0, .26f, -.12f), 8, Mats.Tarp, .30f, .12f, .36f); c.Coil(Mats.Rope, new Vector3(.02f, .24f, .20f), .11f, 4, .009f, 2); M(c, "vintage_binocular", new Vector3(-.06f, .32f, -.12f), 50, .9f); MeshStore.Emit(c, root.transform, "ChestInside");
            var act = Act(raft, ActKind.Chest, "儲物箱", p + new Vector3(-.12f, .45f, 0), .36f, Zone.Deck); act.part = lid.transform; act.openEuler = new Vector3(0, 0, -78);
        }

        static readonly List<Renderer> _glow = new();
        static void Furnace(Assembly a, Transform raft)
        {
            // 小熔爐：鐵桶為底、上半砌黏土爐膛，正面開口可見炭火
            Vector3 p = new(2.43f, 0, 1.62f); a.Lathe(Mats.Clay, p + Vector3.up * .70f, Quaternion.identity, new[] { new Vector2(.265f, 0), new Vector2(.285f, .03f), new Vector2(.275f, .12f), new Vector2(.235f, .24f), new Vector2(.150f, .34f), new Vector2(.075f, .385f), new Vector2(.060f, .40f) }, 28, 1.6f, .7f);
            a.Push(p + new Vector3(-.262f, .47f, 0), 0, -90, 0); a.Plank(Mats.Iron, new Vector3(0, .145f, .012f), Quaternion.Euler(-90, 0, 0), new Vector3(.30f, .022f, .035f), .004f); a.Plank(Mats.Iron, new Vector3(0, -.13f, .03f), Quaternion.Euler(-90, 0, 0), new Vector3(.34f, .08f, .03f), .004f); foreach (float x in new[] { -.14f, .14f }) a.Plank(Mats.Iron, new Vector3(x, 0, .012f), Quaternion.Euler(-90, 0, 0), new Vector3(.03f, .022f, .27f), .004f); for (int i = -2; i <= 2; i++) a.Tube(Mats.Iron, new[] { new Vector3(i * .045f, -.12f, .014f), new Vector3(i * .045f, 0, .016f), new Vector3(i * .045f, .13f, .014f) }, .0055f, 6, 4); a.Pop();
            var g = new Assembly(12) { exposed = 0 }; g.Push(p + new Vector3(-.262f, .47f, 0), 0, -90, 0); g.Plank(Mats.Embers, new Vector3(0, 0, -.004f), Quaternion.Euler(-90, 0, 0), new Vector3(.25f, .008f, .24f), .001f, 0, 0); g.Pop(); var go = new GameObject("Furnace Glow"); go.transform.SetParent(raft, false); MeshStore.Emit(g, go.transform, "Embers", false);
            // 坩堝與鐵錠
            a.Lathe(Mats.Clay, p + new Vector3(-.34f, 0, .34f), Quaternion.identity, new[] { new Vector2(0, 0), new Vector2(.05f, 0), new Vector2(.068f, .11f), new Vector2(.060f, .11f), new Vector2(.045f, .02f), new Vector2(0, .02f) }, 18); for (int i = 0; i < 3; i++) a.Plank(Mats.Copper, p + new Vector3(-.40f + i * .055f, .018f + (i == 1 ? .032f : 0), -.36f), Quaternion.Euler(0, 78 + i * 9, 0), new Vector3(.045f, .030f, .13f), .008f, 0);
        }
    }
}
