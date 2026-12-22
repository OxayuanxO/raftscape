using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft.EditorTools
{
    /// 可互動點、手提燈籠、釣具、烤魚、水花粒子、室內灰塵與光束。
    public static partial class RaftBuilder
    {
        public static float RoofFloor(float z) => RoofY(z) + .10f;

        static Mesh Bead(string name, int lat, int lon, float squash)
        {
            var b = new MeshBuilder(); for (int i = 0; i <= lat; i++) for (int k = 0; k <= lon; k++) { float a = i / (float)lat * Mathf.PI, c = k / (float)lon * Mathf.PI * 2; var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(c), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(c)); b.Vert(new Vector3(d.x, d.y * squash, d.z) * .5f, d, new Vector2(.5f, .5f)); }
            for (int i = 0; i < lat; i++) for (int k = 0; k < lon; k++) { int o = i * (lon + 1) + k; b.Quad(o, o + 1, o + lon + 2, o + lon + 1); } return MeshStore.Save(b.ToMesh(name));
        }

        static Material Plain(string name, Color c, float smooth) => Mats.Make(name, null, new Mats.Opt { tint = c, metalMax = 0, smoothMax = smooth * 2, wet = false });

        static ParticleSystem Droplets(Transform parent, string name, Mesh mesh, Material m, Vector2 size, Vector2 life, float gravity, int max)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var mn = ps.main; mn.loop = true; mn.playOnAwake = false; mn.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y); mn.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y); mn.gravityModifier = gravity; mn.simulationSpace = ParticleSystemSimulationSpace.World; mn.maxParticles = max;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = mesh; r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.enableGPUInstancing = true; return ps;
        }

        static Material SmokeMat()
        {
            string t = ProjectSetup.Root + "/Generated/Art/SoftPuff.png"; if (!File.Exists(t)) { var tx = new Texture2D(128, 128, TextureFormat.RGBA32, false); for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) { float dx = (x - 63.5f) / 64, dy = (y - 63.5f) / 64, d = Mathf.Sqrt(dx * dx + dy * dy); float n = Mathf.PerlinNoise(x * .05f, y * .05f) * .6f + Mathf.PerlinNoise(x * .11f + 9, y * .11f) * .4f; tx.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 1.5f) * Mathf.Lerp(.35f, 1.2f, n))); } File.WriteAllBytes(t, tx.EncodeToPNG()); AssetDatabase.ImportAsset(t); var ti = (TextureImporter)AssetImporter.GetAtPath(t); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            var m = Mats.Make("GrillSmoke", null, new Mats.Opt { tint = new Color(.80f, .80f, .82f, .30f), metalMax = 0, smoothMax = 0, transparent = true, wet = false }); m.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(t)); m.SetFloat("_DoubleSidedEnable", 1); m.SetFloat("_EnableBlendModePreserveSpecularLighting", 0); m.SetFloat("_SpecularAAScreenSpaceVariance", 0); HDMaterial.ValidateMaterial(m); return m;
        }

        public static FireSource HandLantern(Transform root)
        {
            // 提把在上、燈身在下，掛在手的位置
            const float sc = 1.0f, hang = .02f; float top = .29f * sc; var a = new Assembly(51) { exposed = 0 }; a.Tube(Mats.Iron, Enumerable.Range(0, 13).Select(i => { float t = i / 12f * Mathf.PI; return new Vector3(Mathf.Cos(t) * .052f, -.055f + Mathf.Sin(t) * .055f, 0); }).ToArray(), .0021f, 6, 10); a.Push(new Vector3(0, -hang - top, 0)); a.Model(Load("Lantern_01"), m => m && m.name.ToLowerInvariant().Contains("glass") ? Mats.LampGlass : Mats.ForModel("Lantern_01", m), Vector3.zero, Quaternion.identity, sc, .02f); a.Pop();
            MeshStore.Emit(a, root, "HandLantern", false); var f = MakeFire(root.gameObject, FireKind.Hand, new Vector3(0, -hang - top + .072f * sc, 0), new Vector2(.040f, .060f), 260, 2100, 9, true, true, "手提燈籠", .30f); return f;
        }

        public static Activities Life(Transform raft, GameObject host)
        {
            // ── 觀景點與床 ──
            Interactable V(ActKind k, string n, Vector3 c, float r, Zone z, Vector3 eye, float yaw, float pitch, float reach = 2.1f) { var a = Act(raft, k, n, c, r, z, reach); a.viewPos = eye; a.viewAngles = new Vector2(yaw, pitch); return a; }
            V(ActKind.Seat, "船頭座椅", new Vector3(-.25f, .62f, 2.95f), .42f, Zone.Deck, new Vector3(-.25f, 1.16f, 2.93f), 8, 3); V(ActKind.RoofSeat, "屋頂坐墊", new Vector3(1.05f, 2.50f, -1.15f), .42f, Zone.Roof, new Vector3(1.05f, 3.24f, -1.15f), -5, 6);
            V(ActKind.Hammock, "吊床", new Vector3(-1.0f, .84f, -3.42f), .52f, Zone.Deck, new Vector3(-1.62f, 1.16f, -3.43f), 100, -14, 2.3f); V(ActKind.Bed, "床鋪", new Vector3(2.10f, .50f, -1.45f), .62f, Zone.Cabin, new Vector3(2.12f, .80f, -2.18f), -8, -4, 2.2f);
            V(ActKind.Telescope, "望遠鏡", new Vector3(.78f, 1.22f, 3.32f), .30f, Zone.Deck, new Vector3(.80f, 1.52f, 3.86f), 5, 1);
            Act(raft, ActKind.LadderUp, "梯子", new Vector3(-.86f, 1.25f, -.58f), .36f, Zone.Deck); Act(raft, ActKind.LadderDown, "梯子", new Vector3(-.58f, 2.80f, -.58f), .40f, Zone.Roof);
            Act(raft, ActKind.Fishing, "釣竿", new Vector3(-2.88f, .72f, 1.95f), .34f, Zone.Deck, 2.0f); Act(raft, ActKind.Grill, "烤架", new Vector3(-2.35f, .64f, 1.15f), .32f, Zone.Deck, 2.0f); Act(raft, ActKind.WaterBarrel, "雨水桶", new Vector3(-.80f, .78f, 1.46f), .30f, Zone.Deck, 1.9f);
            Act(raft, ActKind.Planter, "菜圃", new Vector3(-2.60f, .56f, -1.28f), .40f, Zone.Deck, 2.0f); Act(raft, ActKind.Planter, "菜圃", new Vector3(-2.64f, .54f, -2.46f), .36f, Zone.Deck, 2.0f);

            var act = host.AddComponent<Activities>(); act.raft = raft; act.rodTip = new Vector3(-4.04f, 1.89f, 2.37f);
            // ── 釣線、浮標、釣到的魚 ──
            var lg = new GameObject("Fishing Line"); lg.transform.SetParent(host.transform, false); var line = lg.AddComponent<LineRenderer>(); line.useWorldSpace = true; line.widthMultiplier = .0026f; line.sharedMaterial = Plain("FishingLine", new Color(.62f, .66f, .66f), .55f); line.shadowCastingMode = ShadowCastingMode.Off; line.enabled = false; act.line = line;
            var bg = new GameObject("Bobber"); bg.transform.SetParent(host.transform, false); bg.transform.localScale = Vector3.one * 2.2f; var ba = new Assembly(61) { exposed = 0 }; ba.Lathe(Mats.RedPaint, Vector3.zero, Quaternion.identity, new[] { new Vector2(0, -.004f), new Vector2(.026f, .002f), new Vector2(.034f, .020f), new Vector2(.030f, .040f), new Vector2(.014f, .054f), new Vector2(.004f, .058f) }, 16); ba.Lathe(Mats.LaundryPale, Vector3.zero, Quaternion.identity, new[] { new Vector2(0, -.046f), new Vector2(.012f, -.040f), new Vector2(.028f, -.022f), new Vector2(.0345f, 0), new Vector2(.026f, .003f) }, 16); ba.Tube(Mats.WoodPale, new[] { new Vector3(0, -.085f, 0), new Vector3(0, .125f, 0) }, .0032f, 6); MeshStore.Emit(ba, bg.transform, "Bobber", false); act.bobber = bg.transform;
            var cg = new GameObject("Caught Fish"); cg.transform.SetParent(host.transform, false); var ca = new Assembly(62) { exposed = 0 }; Fish(ca, Vector3.zero, Quaternion.identity, .30f); MeshStore.Emit(ca, cg.transform, "Caught"); act.caught = cg.transform;
            // ── 烤架上的魚、炭火與煙 ──
            var gr = new GameObject("Grill Food"); gr.transform.SetParent(raft, false); gr.transform.localPosition = new Vector3(-2.35f, 0, 1.15f); gr.transform.localRotation = Quaternion.Euler(0, 12, 0); var gf = new List<Transform>(); for (int i = 0; i < 3; i++) { var fg = new GameObject("Grill Fish " + i); fg.transform.SetParent(gr.transform, false); fg.transform.localPosition = new Vector3(-.19f + i * .19f, .655f, (i - 1) * .025f); fg.transform.localRotation = Quaternion.Euler(90, 80 + i * 11, 0); var fa = new Assembly(63 + i) { exposed = 0 }; Fish(fa, Vector3.zero, Quaternion.identity, .28f - i * .015f); MeshStore.Emit(fa, fg.transform, "GrillFish"); gf.Add(fg.transform); } act.grillFish = gf.ToArray();
            var clg = new GameObject("Coal Light"); clg.transform.SetParent(gr.transform, false); clg.transform.localPosition = new Vector3(0, .56f, 0); var hd = clg.AddHDLight(LightType.Point); var cl = clg.GetComponent<Light>(); cl.lightUnit = LightUnit.Lumen; cl.useColorTemperature = true; cl.colorTemperature = 1650; cl.range = 2.6f; cl.shapeRadius = .14f; cl.intensity = 0; cl.enabled = false; hd.EnableShadows(false); hd.affectsVolumetric = false; act.coalLight = cl;
            var sg = new GameObject("Smoke"); sg.transform.SetParent(gr.transform, false); sg.transform.localPosition = new Vector3(0, .66f, 0); var sm = sg.AddComponent<ParticleSystem>(); var mm = sm.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4f); mm.startSpeed = .32f; mm.startSize = new ParticleSystem.MinMaxCurve(.10f, .20f); mm.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); mm.gravityModifier = -.012f; mm.simulationSpace = ParticleSystemSimulationSpace.World; mm.maxParticles = 40; var se = sm.emission; se.rateOverTime = 0; var sh = sm.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(.4f, .02f, .28f); sh.rotation = new Vector3(-90, 0, 0); var sz = sm.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 3.4f)); var co = sm.colorOverLifetime; co.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(0, 1) }); co.color = g; var fo = sm.forceOverLifetime; fo.enabled = true; fo.space = ParticleSystemSimulationSpace.World; fo.x = SkyDriver.WindDir.x * .22f; fo.z = SkyDriver.WindDir.z * .22f; var sn = sm.noise; sn.enabled = true; sn.strength = .12f; sn.frequency = .8f; var sr = sg.GetComponent<ParticleSystemRenderer>(); sr.sharedMaterial = SmokeMat(); sr.normalDirection = .3f; sr.shadowCastingMode = ShadowCastingMode.Off; act.smoke = sm;
            // ── 水珠與水花 ──
            var bead = Bead("Droplet", 5, 7, 1.5f); var drop = Plain("WaterDroplet", new Color(.50f, .58f, .62f), .95f); var spray = Plain("SprayDroplet", new Color(.86f, .90f, .92f), .45f);
            var dr = Droplets(host.transform, "Watering", bead, drop, new Vector2(.004f, .009f), new Vector2(.28f, .40f), 1.0f, 260); var de = dr.emission; de.rateOverTime = 420; var ds = dr.shape; ds.shapeType = ParticleSystemShapeType.Cone; ds.angle = 13; ds.radius = .026f; var dm = dr.main; dm.startSpeed = new ParticleSystem.MinMaxCurve(.55f, .95f); act.drops = dr;
            var kg = new GameObject("Watering Can"); kg.transform.SetParent(raft, false); kg.transform.localPosition = new Vector3(-2.18f, .004f, -1.95f); kg.transform.localRotation = Quaternion.Euler(0, 125, 0); var ka = new Assembly(67) { exposed = .8f }; M(ka, "watering_can_metal_01", Vector3.zero); MeshStore.Emit(ka, kg.transform, "WateringCan", false); act.can = kg.transform;
            var sp = Droplets(host.transform, "Splash", bead, spray, new Vector2(.012f, .045f), new Vector2(.5f, 1.1f), 1.0f, 300); var pe = sp.emission; pe.enabled = true; pe.rateOverTime = 0; var ps = sp.shape; ps.shapeType = ParticleSystemShapeType.Cone; ps.angle = 24; ps.radius = .10f; ps.rotation = new Vector3(-90, 0, 0); var pm = sp.main; pm.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 3.9f); act.splash = sp;
            // ── 雨水桶水面 ──
            var wr = new GameObject("Barrel Water"); wr.transform.SetParent(raft, false); wr.transform.localPosition = new Vector3(-.80f, 0, 1.46f); var wl = new GameObject("Level"); wl.transform.SetParent(wr.transform, false); var wa = new Assembly(66) { exposed = 0 }; wa.Lathe(Mats.BasinWater, Vector3.zero, Quaternion.identity, new[] { new Vector2(.262f, 0), new Vector2(0, .001f) }, 28); MeshStore.Emit(wa, wl.transform, "BarrelWater", false); act.barrelWater = wl.transform;
            // ── 室內灰塵：極小的實體微粒，只有照到光的才看得見 ──
            var dust = Droplets(raft, "Dust", Bead("DustMote", 2, 4, 1), Plain("DustMote", new Color(.90f, .87f, .80f), .1f), new Vector2(.0012f, .0028f), new Vector2(9, 18), 0, 420); dust.transform.localPosition = new Vector3(1.1f, 1.15f, -1.35f); var um = dust.main; um.playOnAwake = true; um.prewarm = true; um.simulationSpace = ParticleSystemSimulationSpace.Local; um.startSpeed = .004f; var ue = dust.emission; ue.rateOverTime = 28; var us = dust.shape; us.shapeType = ParticleSystemShapeType.Box; us.scale = new Vector3(2.7f, 2.0f, 2.2f); var un = dust.noise; un.enabled = true; un.strength = .035f; un.frequency = .35f; un.scrollSpeed = .06f;
            var fog = new GameObject("Cabin Haze"); fog.transform.SetParent(raft, false); fog.transform.localPosition = new Vector3(1.1f, 1.12f, -1.35f); var lv = fog.AddComponent<LocalVolumetricFog>(); lv.parameters = new LocalVolumetricFogArtistParameters(new Color(1, .97f, .92f), 26, .35f) { size = new Vector3(2.86f, 2.1f, 2.36f) };
            return act;
        }
    }

    public static partial class SceneBuilder
    {
        static readonly Vector3[] Perch = { new(CabinX(0), 2.795f, -2.77f), new(CabinX(1), 2.795f, -2.77f), new(-1.33f, 5.33f, .75f), new(2.90f, 2.03f, -3.88f), new(.72f, 1.71f, -3.47f), new(-2.72f, 1.63f, -3.43f) };
        static readonly float[] PerchYaw = { 170, 200, 30, 150, 190, 200 };
        static float CabinX(int i) => i == 0 ? RaftBuilder.CX0 - .1f : RaftBuilder.CX1 + .1f;

        static void Life(GameObject sys, GameObject raft, Camera cam, WaterSurface water)
        {
            var sky = sys.GetComponent<SkyDriver>(); var game = new GameObject("Game"); var act = RaftBuilder.Life(raft.transform, game);
            // 玩家與手提燈籠
            var hand = new GameObject("Hand Lantern"); var hf = RaftBuilder.HandLantern(hand.transform); var pl = game.AddComponent<PlayerController>(); pl.raft = raft.transform; pl.cam = cam; pl.handLamp = hf; pl.handRoot = hand.transform; hand.transform.position = new Vector3(0, -50, 0);
            // 門先不計入（由程式即時判斷），窗以推開的姿勢計算
            var ignore = new List<Transform>(); var restore = new List<(Transform, Quaternion)>(); foreach (var it in raft.GetComponentsInChildren<Interactable>()) { if (it.kind == ActKind.Door) ignore.Add(it.part); if (it.kind == ActKind.Window) { restore.Add((it.part, it.part.localRotation)); it.part.localRotation = Quaternion.Euler(it.openEuler); } }
            pl.deck = WalkMapBuilder.Bake(raft.transform, "WalkDeck", Rect.MinMaxRect(-2.95f, -3.95f, 2.95f, 3.95f), z => 0, .14f, 1.60f, -4, 4, ignore); pl.roof = WalkMapBuilder.Bake(raft.transform, "WalkRoof", Rect.MinMaxRect(-.52f, -2.74f, 2.72f, .02f), RaftBuilder.RoofFloor, .16f, 1.60f, RaftBuilder.CZ0, RaftBuilder.CZ1, ignore); SkyVisBaker.Apply(raft.transform, raft.GetComponent<RaftWaterFx>(), ignore); foreach (var (t, q) in restore) t.localRotation = q; Debug.Log("[OceanRaft] " + WalkMapBuilder.Check(raft.transform, pl.deck, pl.roof, pl.spawn));

            var ui = game.AddComponent<GameUI>(); string fd = ProjectSetup.Root + "/ThirdParty/Fonts/"; ui.font = AssetDatabase.LoadAssetAtPath<Font>(fd + "NotoSansTC-Regular.ttf"); ui.fontBold = AssetDatabase.LoadAssetAtPath<Font>(fd + "NotoSansTC-SemiBold.ttf"); if (!ui.font || !ui.fontBold) Debug.LogError("[OceanRaft] 缺少中文字型");
            var ph = game.AddComponent<PhotoMode>(); ph.cam = cam; ph.volume = sky.volume; var qm = game.AddComponent<QualityManager>(); qm.volume = sky.volume; qm.cam = cam; qm.water = water; qm.sun = sky.sun; game.AddComponent<FireShadows>().cam = cam; game.AddComponent<Boot>().cam = cam; game.AddComponent<AutoTest>();
            var birds = BirdBuilder.Build(raft.transform, cam); birds.perches = Perch; birds.perchYaw = PerchYaw;
            // 聲音：檔名 loop_<id>_<n>.ogg 與 shot_<id>_<n>.ogg
            var ag = new GameObject("Audio"); var au = ag.AddComponent<GameAudio>(); au.cam = cam; au.raft = raft.transform; au.sail = raft.GetComponentsInChildren<ClothSheet>().FirstOrDefault(c => c.name == "Sail"); string sd = ProjectSetup.Root + "/ThirdParty/Audio"; var gain = new Dictionary<string, float>(); if (File.Exists(sd + "/gains.txt")) foreach (var l in File.ReadAllLines(sd + "/gains.txt")) { var p = l.Split(' '); if (p.Length == 2) gain[p[0]] = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture); }
            GameAudio.Entry[] Load(string pre) => !Directory.Exists(sd) ? new GameAudio.Entry[0] : Directory.GetFiles(sd, pre + "*.ogg").Select(f => f.Replace('\\', '/')).GroupBy(f => { var n = Path.GetFileNameWithoutExtension(f).Substring(pre.Length); return n.Substring(0, n.LastIndexOf('_')); }).Select(k => new GameAudio.Entry { id = k.Key, clips = k.OrderBy(x => x).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c).ToArray(), volume = gain.TryGetValue(k.Key, out var v) ? v : 1, range = k.Key is "gull" or "splash" or "frigate" ? 40 : 14, pitchVar = k.Key is "ui" ? 0 : .06f }).ToArray();
            au.loops = Load("loop_"); au.shots = Load("shot_");
        }
    }
}
