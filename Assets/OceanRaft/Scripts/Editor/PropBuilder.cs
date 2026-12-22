using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace OceanRaft.EditorTools
{
    /// 生存物資與工具。依「誰會在哪裡用它」擺放，靠邊固定，不擋住看海的視線。
    public static partial class RaftBuilder
    {
        static readonly Dictionary<string, GameObject> _models = new();
        static GameObject Load(string id) { if (!_models.TryGetValue(id, out var g) || g == null) { g = AssetDatabase.LoadAssetAtPath<GameObject>($"{ProjectSetup.Root}/ThirdParty/Models/{id}/{id}.fbx"); if (g == null) Debug.LogWarning("[OceanRaft] 缺少模型 " + id); _models[id] = g; } return g; }

        public static void M(Assembly a, string id, Vector3 p, float ry = 0, float s = 1, float rx = 0, float rz = 0, Func<string, bool> filter = null, Mats.Opt o = null)
        {
            var g = Load(id); if (g == null) return;
            a.Model(g, m => { string n = m ? m.name.ToLowerInvariant() : ""; if (n.Contains("flame")) return null; if (n.Contains("glass")) return Mats.Glass; return Mats.ForModel(id, m, o); }, p, Quaternion.Euler(rx, ry, rz), s, .06f, filter);
        }

        static void Props(Assembly a, Assembly b)
        {
            var W = Mats.WoodDark; var rope = Mats.Rope;
            // ── 船頭：座椅、望遠鏡、船錨 ─────────────────────────────
            a.Push(new Vector3(-.25f, 0, 2.95f), 0, 8, 0); // 面向船頭的木椅
            foreach (float x in new[] { -.29f, .29f }) { a.Beam(W, new Vector3(x, 0, -.26f), new Vector3(x, .98f, -.42f), .05f, .05f); a.Beam(W, new Vector3(x, 0, .24f), new Vector3(x, .60f, .22f), .05f, .05f); a.Plank(Mats.DeckWarm, new Vector3(x * 1.08f, .615f, -.03f), Quaternion.identity, new Vector3(.085f, .024f, .62f), .006f); a.Beam(W, new Vector3(x, .34f, -.30f), new Vector3(x, .36f, .24f), .04f, .06f); }
            for (int i = 0; i < 5; i++) a.Plank(i % 2 == 0 ? Mats.Deck : Mats.DeckWarm, new Vector3(0, .40f - i * .006f, .20f - i * .115f), Quaternion.Euler(0, 90, -3), new Vector3(.108f, .022f, .64f), .005f); for (int i = 0; i < 5; i++) a.Plank(i % 2 == 0 ? Mats.WoodPale : Mats.Deck, new Vector3(-.23f + i * .115f, .72f, -.345f), Quaternion.Euler(-99, 0, 0), new Vector3(.10f, .018f, .60f + a.R(-.03f, .05f)), .005f); a.Pop();
            Pillow(a, new Vector3(-.25f, .435f, 2.97f), 8, Mats.WoolBlue, .50f, .10f, .46f);
            Spyglass(a, new Vector3(.78f, 0, 3.32f)); Anchor(a, new Vector3(-2.25f, .02f, 3.35f)); a.Coil(rope, new Vector3(-1.62f, .0f, 3.52f), .23f, 6, .015f, 3); a.Rope(rope, new Vector3(-1.85f, .05f, 3.50f), new Vector3(-2.16f, .09f, 3.30f), -.04f, .015f);
            M(a, "lifebuoy", new Vector3(-2.93f, .20f, 2.62f), 88, .82f, 0, 0); a.Rope(rope, new Vector3(-3.02f, .13f, 2.35f), new Vector3(-3.0f, .13f, 2.90f), -.55f, .008f);
            // ── 左舷：釣竿、烤架、蒸餾器、種菜箱 ───────────────────────
            Rods(a, new Vector3(-2.90f, 0, 1.95f)); Grill(a, new Vector3(-2.35f, 0, 1.15f)); Distiller(a, new Vector3(-2.42f, 0, .02f));
            M(a, "wooden_bucket_01", new Vector3(-2.72f, 0, .74f), 35, .72f); M(a, "wooden_stool_01", new Vector3(-1.62f, 0, 1.52f), 20, .9f);
            Planter(a, "planter_box_02", new Vector3(-2.62f, 0, -1.28f), 90, 1); Planter(a, "planter_box_01", new Vector3(-2.66f, 0, -2.46f), 88, 2); M(a, "trowel_01", new Vector3(-2.24f, .015f, -1.62f), 60); M(a, "rusted_spade_01", new Vector3(-2.86f, .52f, -1.86f), 90, 1, 12, 0);
            // ── 中央偏左：桅杆底、砍柴墩、斧頭、雨水桶 ──────────────────
            a.Log(Mats.Bark, Mats.WoodPale, new Vector3(-1.91f, -.02f, -.50f), new Vector3(-1.91f, .43f, -.49f), .19f, .175f, 18, .08f); M(a, "wooden_axe", new Vector3(-1.87f, .39f, -.58f), 25, 1, -52, 0);
            for (int i = 0; i < 7; i++) a.Beam(i % 2 == 0 ? Mats.DeckWarm : Mats.Bark, new Vector3(-1.42f + a.R(-.05f, .05f), .035f + (i > 4 ? .06f : 0), -.95f + i % 5 * .075f), new Vector3(-1.02f, .035f + (i > 4 ? .06f : 0), -.98f + i % 5 * .08f), .055f, .05f, a.R(0, 40), .012f);
            M(a, "wine_barrel_01", new Vector3(-.80f, 0, 1.46f), 40, .92f, 0, 0, n => !n.Contains("Lid")); a.Lathe(Mats.WoodDark, new Vector3(-.80f, 0, 1.46f), Quaternion.identity, new[] { new Vector2(.262f, .795f), new Vector2(.263f, .40f), new Vector2(.262f, .06f), new Vector2(0, .055f) }, 28); M(a, "pot_enamel_01", new Vector3(-1.23f, 0, 1.22f), -40);
            // ── 右舷：魚架、熔爐、工作台、備用木材 ─────────────────────
            FishRack(a, new Vector3(2.62f, 0, 2.72f)); M(a, "barrel_stove", new Vector3(2.43f, 0, 1.62f), -90, .84f); Chimney(a, new Vector3(2.43f, 1.08f, 1.62f));
            M(a, "wooden_table_02", new Vector3(1.92f, 0, .42f), 0, .98f, 0, 0, null, new Mats.Opt { tint = new Color(.62f, .60f, .56f) }); float ty = .785f; M(a, "wooden_hammer_01", new Vector3(1.72f, ty + .012f, .30f), 65, 1); M(a, "handsaw_wood", new Vector3(1.95f, ty + .01f, .24f), 8, .9f, 0, 90); M(a, "small_oil_can_01", new Vector3(1.50f, ty, .58f), 200, .9f); M(a, "metal_toolbox", new Vector3(1.74f, .10f, .46f), 12, .92f); M(a, "wooden_bucket_02", new Vector3(2.22f, .02f, .44f), 0, .62f);
            for (int i = 0; i < 6; i++) { float a0 = a.R(-.02f, .02f); a.Plank(i % 3 == 0 ? Mats.WoodPale : i % 3 == 1 ? Mats.DeckWarm : Mats.Deck, new Vector3(1.42f + (i % 3) * .19f + a0, .035f + (i / 3) * .042f, 3.38f + a0), Quaternion.Euler(0, 90 + a.R(-3, 3), 0), new Vector3(.17f, .036f, 1.15f + a.R(-.15f, .1f)), .005f); }
            a.Coil(Mats.RopeGrey, new Vector3(1.55f, .10f, 3.38f), .17f, 5, .012f, 2);
            // ── 房間外牆：魚叉、鉤繩、救生衣、帆布、儲物箱 ────────────────
            Harpoon(a, new Vector3(-.445f, .30f, -.27f)); Grapple(a, new Vector3(-1.62f, .012f, -2.95f)); M(a, "life_jacket", new Vector3(1.55f, .98f, -.055f), 0, .62f, 6); M(a, "machete", new Vector3(-.47f, 1.40f, -.86f), 90, .9f, 90, 0);
            M(a, "wooden_crate_02", new Vector3(1.75f, 0, -3.32f), 6, .82f); M(a, "wooden_crate_01", new Vector3(1.60f, .37f, -3.30f), -14, .78f); TarpBundle(a, new Vector3(2.12f, .37f, -3.33f)); M(a, "metal_jerrycan", new Vector3(2.55f, 0, -3.30f), 70, .95f); M(a, "plastic_jerrycan", new Vector3(2.62f, 0, -2.86f), 15, .95f); M(a, "wicker_basket_01", new Vector3(1.10f, 0, -2.92f), 30);
            // 船槳綁在右舷
            foreach (float dy in new[] { 0f, .055f }) Oar(a, new Vector3(2.93f, .155f + dy, -2.55f + dy * 3), new Vector3(2.90f, .175f + dy, .72f + dy * 2)); foreach (float z in new[] { -1.7f, -.2f }) a.Lashing(rope, new Vector3(2.93f, .15f, z), Vector3.forward, .085f, 6, .008f, 1.3f);
            // 漁網搭在右舷護欄
            Railing(a); NetDrape(a);
            // ── 船尾吊床 ────────────────────────────────────────
            Hammock(a);
            // 屋頂平台：坐墊、羅盤小箱、低欄
            Pillow(a, new Vector3(1.05f, 2.42f, -1.15f), 10, Mats.Tarp, .62f, .09f, .58f); M(a, "wooden_crate_01", new Vector3(1.86f, 2.39f, -1.35f), 80, .62f); M(a, "vintage_binocular", new Vector3(1.84f, 2.61f, -1.34f), 30); foreach (float x in new[] { CX0 - .1f, 1.1f, CX1 + .1f }) a.Log(Mats.Log, Mats.WoodPale, new Vector3(x, 2.18f, CZ0 - .16f), new Vector3(x, 2.80f, CZ0 - .17f), .026f, .022f, 9); a.Rope(rope, new Vector3(CX0 - .1f, 2.74f, CZ0 - .165f), new Vector3(1.1f, 2.75f, CZ0 - .165f), .05f, .011f); a.Rope(rope, new Vector3(1.1f, 2.75f, CZ0 - .165f), new Vector3(CX1 + .1f, 2.74f, CZ0 - .165f), .06f, .011f);
            // 浮桶
            for (int i = 0; i < 4; i++) foreach (float s in new[] { -1f, 1f }) { string id = (i + (s > 0 ? 1 : 0)) % 2 == 0 ? "Barrel_01" : "barrel_03"; a.Push(new Vector3(s * 2.86f, -.52f, -2.95f + i * 1.95f), Quaternion.Euler(90, a.R(-4, 4), 0)); M(a, id, new Vector3(0, -.44f, 0), a.R(0, 360), .86f); a.Pop(); foreach (float q in new[] { -.24f, .24f }) a.Lashing(rope, new Vector3(s * 2.86f, -.50f, -2.95f + i * 1.95f + q), Vector3.forward, .285f, 2, .012f); }

            // ══ 室內 ══
            b.exposed = 0; Bed(b); M(b, "small_wooden_table_01", new Vector3(.72f, 0, -2.26f), 180, .92f); float tt = .495f;
            b.Sheet(Mats.Chart, (u, v) => new Vector3(.98f - u * .50f, tt + .006f + .010f * Mathf.Pow(Mathf.Abs(u - .5f) * 2, 6) + .003f * Mathf.Sin(v * 9), -2.41f + v * .33f), 24, 10, -.999f, .999f, .0015f, .02f); M(b, "seadogs_compass", new Vector3(.52f, tt + .01f, -2.18f), 200, 1); M(b, "brass_pot_01", new Vector3(.36f, tt, -2.36f), 0, .42f); M(b, "binder_notebook", new Vector3(1.05f, tt + .008f, -2.14f), 160, .72f, 0, 0, n => !n.Contains("closed"));
            Shelf(b); M(b, "standing_picture_frame_01", new Vector3(-.21f, 1.525f, -2.40f), 60, .75f); M(b, "book_encyclopedia_set_01", new Vector3(-.25f, 1.215f, -2.20f), -90, .78f); M(b, "jug_01", new Vector3(-.23f, .905f, -2.42f), 40, .8f); M(b, "modified_thermos", new Vector3(-.23f, .905f, -2.16f), 0, .75f); M(b, "wicker_basket_02", new Vector3(-.21f, .535f, -2.24f), 95, .8f); M(b, "lambis_shell", new Vector3(-.22f, 1.525f, -2.14f), 25, 1.1f); M(b, "metal_toolbox", new Vector3(-.21f, .16f, -2.26f), 90, .6f);
            b.Sheet(Mats.Chart, (u, v) => new Vector3(CX1 - .034f - .004f * Mathf.Sin(u * 5), 1.62f - v * .44f, -2.10f + u * .66f), 14, 8, .999f, -.999f, .001f, .02f); for (int i = 0; i < 4; i++) M(b, "postcard_set_01", new Vector3(1.42f + i * .17f, 1.28f + (i % 2) * .13f, CZ1 - .030f), 0, .8f, 0, a.R(-5, 5), n => n.EndsWith("_0" + (i + 1)));
            M(b, "fishermans_hat", new Vector3(-.31f, 1.62f, -.62f), 90, .85f, 0, -62); M(b, "rubber_boots", new Vector3(1.24f, 0, -.26f), 170, .9f, 0, 0, n => n is "rubber_boots_l_LOD0" or "rubber_boots_r_LOD0"); Rug(b); Hook(b, new Vector3(-.345f, 1.70f, -.62f), Vector3.right); M(b, "wooden_stool_01", new Vector3(.76f, 0, -1.72f), 40, .82f);
        }

        static void Pillow(Assembly a, Vector3 c, float ry, Material m, float w, float h, float d)
        {
            a.Push(c, 0, ry, 0); for (int s = 0; s < 2; s++) { float sg = s == 0 ? 1 : -1; a.Sheet(m, (u, v) => { float x = u * 2 - 1, y = v * 2 - 1, e = Mathf.Pow(Mathf.Clamp01(1 - Mathf.Pow(Mathf.Abs(x), 4)), .5f) * Mathf.Pow(Mathf.Clamp01(1 - Mathf.Pow(Mathf.Abs(y), 4)), .5f); return new Vector3(sg * x * w / 2 * (1 - .05f * y * y), sg * h / 2 * e * (.88f + .12f * Mathf.PerlinNoise(x * 2 + 5, y * 2 + s * 9)), y * d / 2 * (1 - .05f * x * x)); }, 18, 18, w * 2.2f, d * 2.2f, .003f, .03f); } a.Pop();
        }

        static void Spyglass(Assembly a, Vector3 p)
        {
            var top = p + new Vector3(0, 1.20f, 0); for (int i = 0; i < 3; i++) { float an = i * 2.094f + .5f; a.Beam(Mats.WoodDark, p + new Vector3(Mathf.Cos(an) * .27f, 0, Mathf.Sin(an) * .27f), top + new Vector3(Mathf.Cos(an) * .03f, -.03f, Mathf.Sin(an) * .03f), .028f, .034f); }
            a.Lathe(Mats.Brass, top - Vector3.up * .05f, Quaternion.identity, new[] { new Vector2(0, 0), new Vector2(.048f, 0), new Vector2(.048f, .025f), new Vector2(.02f, .04f), new Vector2(.018f, .10f), new Vector2(0, .10f) }, 20);
            a.Lathe(Mats.Brass, top + new Vector3(0, .10f, 0), Quaternion.Euler(84, 8, 0), new[] { new Vector2(0, -.40f), new Vector2(.020f, -.40f), new Vector2(.024f, -.385f), new Vector2(.021f, -.37f), new Vector2(.021f, -.12f), new Vector2(.026f, -.12f), new Vector2(.026f, -.10f), new Vector2(.0255f, .12f), new Vector2(.031f, .12f), new Vector2(.031f, .14f) }, 24); a.Lathe(Mats.Leather, top + new Vector3(0, .10f, 0), Quaternion.Euler(84, 8, 0), new[] { new Vector2(.031f, .14f), new Vector2(.031f, .40f) }, 24, 1, 3); a.Lathe(Mats.Brass, top + new Vector3(0, .10f, 0), Quaternion.Euler(84, 8, 0), new[] { new Vector2(.031f, .40f), new Vector2(.036f, .405f), new Vector2(.036f, .44f), new Vector2(.030f, .44f), new Vector2(.029f, .425f), new Vector2(0, .42f) }, 24);
        }

        static void Anchor(Assembly a, Vector3 p)
        {
            a.Push(p + Vector3.up * .055f, 0, 28, 0); var m = Mats.Rust; a.Tube(m, new[] { new Vector3(0, 0, -.42f), new Vector3(0, 0, 0), new Vector3(0, 0, .40f) }, .028f, 12, 3); a.Tube(m, new[] { new Vector3(-.26f, .012f, -.33f), new Vector3(0, .012f, -.33f), new Vector3(.26f, .012f, -.33f) }, .018f, 10, 3); foreach (float s in new[] { -.27f, .27f }) a.Lathe(m, new Vector3(s, .012f, -.33f), Quaternion.Euler(0, 0, 90), new[] { new Vector2(0, -.03f), new Vector2(.026f, -.015f), new Vector2(.026f, .015f), new Vector2(0, .03f) }, 12);
            var arc = new List<Vector3>(); for (int i = 0; i <= 18; i++) { float t = Mathf.Lerp(-1.15f, 1.15f, i / 18f); arc.Add(new Vector3(Mathf.Sin(t) * .36f, 0, .40f - (1 - Mathf.Cos(t)) * .36f)); } a.Tube(m, arc, .027f, 10, 3, .05f, true, q => 1 - .45f * Mathf.Pow(Mathf.Abs(q * 2 - 1), 3)); foreach (float s in new[] { -1f, 1f }) a.Plank(m, new Vector3(s * .315f, .0f, .235f), Quaternion.Euler(0, s * -42, 0), new Vector3(.12f, .014f, .15f), .005f, 0); var ring = new List<Vector3>(); for (int i = 0; i <= 20; i++) { float t = i / 20f * 6.283f; ring.Add(new Vector3(Mathf.Cos(t) * .055f, Mathf.Sin(t) * .02f, -.46f + Mathf.Sin(t) * .055f)); } a.Tube(m, ring, .009f, 8, 4); a.Pop();
        }

        static void Rods(Assembly a, Vector3 p)
        {
            a.Beam(Mats.WoodDark, p + new Vector3(.02f, .0f, -.16f), p + new Vector3(.0f, .62f, -.16f), .05f, .05f); a.Beam(Mats.WoodDark, p + new Vector3(.02f, .0f, .22f), p + new Vector3(0, .62f, .22f), .05f, .05f); a.Beam(Mats.WoodDark, p + new Vector3(0, .55f, -.24f), p + new Vector3(0, .55f, .30f), .035f, .07f);
            for (int i = 0; i < 2; i++) { var o = p + new Vector3(.10f, .06f, -.05f + i * .17f); var dir = new Vector3(-.62f - i * .1f, 1.55f + i * .15f, .28f - i * .34f); var pts = new List<Vector3>(); for (int k = 0; k <= 20; k++) { float q = k / 20f; pts.Add(o + dir * q * 1.45f + new Vector3(-.34f, -.42f, .06f) * q * q * q); } a.Tube(i == 0 ? Mats.WoodPale : Mats.WoodDark, pts, .013f, 8, 1.2f, .05f, true, q => Mathf.Lerp(1.15f, .16f, q)); a.Tube(Mats.Leather, new[] { pts[1], pts[3], pts[4] }, .0175f, 10, 6);
                a.Lathe(Mats.Brass, pts[5] + new Vector3(.034f, 0, 0), Quaternion.Euler(0, 0, 90) * Quaternion.Euler(0, 0, 18), new[] { new Vector2(0, -.022f), new Vector2(.034f, -.022f), new Vector2(.034f, -.017f), new Vector2(.016f, -.015f), new Vector2(.016f, .015f), new Vector2(.034f, .017f), new Vector2(.034f, .022f), new Vector2(0, .022f) }, 18); var ln = new List<Vector3>(); for (int k = 0; k <= 10; k++) { float q = k / 10f; ln.Add(Vector3.Lerp(pts[20], pts[20] + new Vector3(-.12f, -2.35f + i * .4f, .1f), q)); } a.Tube(Mats.RopeGrey, ln, .0009f, 4, 1, 0, false); }
        }

        static void Grill(Assembly a, Vector3 p)
        {
            a.Push(p, 0, 12, 0); foreach (float x in new[] { -.24f, .24f }) foreach (float z in new[] { -.17f, .17f }) a.Beam(Mats.Iron, new Vector3(x * 1.12f, 0, z * 1.1f), new Vector3(x, .44f, z), .022f, .022f); // 半剖油桶烤架
            a.Sheet(Mats.Rust, (u, v) => { float an = Mathf.PI * (1 + v); return new Vector3(Mathf.Lerp(-.33f, .33f, u), .60f + Mathf.Sin(an) * .21f, Mathf.Cos(an) * .23f); }, 8, 20, 1.2f, 1.2f, .004f); foreach (float s in new[] { -1f, 1f }) a.Sheet(Mats.Rust, (u, v) => { float an = Mathf.PI * (1 + u); return new Vector3(s * .33f, .60f + Mathf.Sin(an) * .21f * v, Mathf.Cos(an) * .23f * v); }, 16, 4, .6f, .4f, .004f);
            for (int i = 0; i < 15; i++) a.Tube(Mats.Iron, new[] { new Vector3(-.31f + i * .0443f, .615f, -.225f), new Vector3(-.31f + i * .0443f, .612f, 0), new Vector3(-.31f + i * .0443f, .615f, .225f) }, .0035f, 6, 5); foreach (float z in new[] { -.2f, 0, .2f }) a.Tube(Mats.Iron, new[] { new Vector3(-.33f, .608f, z), new Vector3(0, .606f, z), new Vector3(.33f, .608f, z) }, .0045f, 6, 5);
            for (int i = 0; i < 34; i++) a.Plank(Mats.Coal, new Vector3(a.R(-.27f, .27f), .44f + a.R(0, .05f), a.R(-.10f, .10f)), Quaternion.Euler(a.R(0, 360), a.R(0, 360), a.R(0, 360)), new Vector3(a.R(.03f, .055f), a.R(.03f, .05f), a.R(.04f, .08f)), .010f, 0); a.Pop();
            M(a, "brass_pan_01", p + new Vector3(.03f, .0f, -.40f), 70, .9f);
        }

        static void Distiller(Assembly a, Vector3 p)
        {
            a.Push(p, 0, 90, 0); // 太陽能蒸餾器：黑色水盤、斜面玻璃、集水管
            foreach (float x in new[] { -.42f, .42f }) foreach (float z in new[] { -.24f, .24f }) a.Beam(Mats.WoodDark, new Vector3(x, 0, z), new Vector3(x, .46f, z), .045f, .045f); a.Plank(Mats.Deck, new Vector3(0, .45f, 0), Quaternion.Euler(0, 90, 0), new Vector3(.58f, .024f, .96f), .005f); void Side(float x0, float z0, float x1, float z1, float h0, float h1) { for (int i = 0; i < 2; i++) { float yy = .50f + i * .075f; if (i == 1 && h0 < .1f && h1 < .1f) continue; a.Beam(Mats.DeckWarm, new Vector3(x0, yy, z0), new Vector3(x1, yy, z1), .022f, .07f); } }
            Side(-.46f, -.28f, .46f, -.28f, .06f, .06f); Side(-.46f, .28f, .46f, .28f, .16f, .16f); a.Beam(Mats.DeckWarm, new Vector3(-.46f, .655f, .28f), new Vector3(.46f, .655f, .28f), .022f, .08f); Side(-.46f, -.28f, -.46f, .28f, .1f, .1f); Side(.46f, -.28f, .46f, .28f, .1f, .1f); a.Plank(Mats.BasinWater, new Vector3(0, .50f, 0), Quaternion.Euler(0, 90, 0), new Vector3(.52f, .012f, .88f), .002f, 0, 0);
            a.Plank(Mats.Glass, new Vector3(0, .635f, 0), Quaternion.Euler(0, 90, 0) * Quaternion.Euler(0, 0, -15.5f), new Vector3(.60f, .005f, .94f), .001f, 0, 0); var pts = new List<Vector3> { new(.46f, .53f, -.24f), new(.55f, .53f, -.24f), new(.60f, .50f, -.24f), new(.61f, .42f, -.24f), new(.61f, .30f, -.24f) }; a.Tube(Mats.Copper, pts, .011f, 10, 4); a.Pop(); M(a, "plastic_jerrycan", p + new Vector3(-.22f, 0, -.66f), 10, .82f);
        }

        static Mats.Opt Leaf => new() { tint = new Color(1.05f, 1.1f, .9f), doubleSided = true, metalMax = 0, smoothMax = .8f, cutoff = .35f };
        static void Planter(Assembly a, string id, Vector3 p, float ry, int kind)
        {
            M(a, id, p, ry); bool big = id.EndsWith("02"); float L = big ? 1.08f : .78f, D = big ? .33f : .29f, H = big ? .36f : .34f; a.Push(p, 0, ry, 0); a.Sheet(Mats.Soil, (u, v) => new Vector3((u - .5f) * L, H + .03f * Mathf.PerlinNoise(u * 7, v * 5 + kind), (v - .5f) * D), 24, 10, L * 1.6f, D * 1.6f, .004f, .03f); a.Pop();
            var q = Quaternion.Euler(0, ry, 0); string[] ids = { "nettle_plant_tall_a", "nettle_plant_tall_b", "nettle_plant_medium_a", "nettle_plant_medium_b" }; int n = big ? 12 : 8;
            for (int i = 0; i < n; i++) { float u = (i + .5f) / n - .5f; var o = q * new Vector3(u * L * .92f, H + .008f, (i % 2 - .5f) * D * .46f + a.R(-.02f, .02f)); if (kind == 2) { int q2 = i % 6 + 1; M(a, "periwinkle_plant", p + o, a.R(0, 360), a.R(.55f, .85f), 0, 0, s => s.Contains("plant_0" + q2), Leaf); if (i % 2 == 0) M(a, "weed_plant_02", p + o + q * new Vector3(.05f, 0, 0), a.R(0, 360), a.R(1.0f, 1.4f), 0, 0, s => s.Contains("_c_"), Leaf); } else { string id0 = ids[i % 4]; M(a, "nettle_plant", p + o, a.R(0, 360), i % 4 < 2 ? a.R(1.9f, 2.5f) : a.R(1.7f, 2.3f), 0, 0, s => s.StartsWith(id0), Leaf); M(a, "weed_plant_02", p + o + q * new Vector3(.04f, -.005f, -.05f), a.R(0, 360), a.R(.9f, 1.3f), 0, 0, s => s.Contains(i % 2 == 0 ? "_b_" : "_d_"), Leaf); } }
            for (int i = 0; i < 2; i++) { var o = q * new Vector3((i - .5f) * L * .8f, H, .02f); a.Tube(Mats.WoodPale, new[] { p + o, p + o + new Vector3(.01f, .3f, 0), p + o + new Vector3(.0f, .62f, .01f) }, .007f, 6, 2); }
        }

        /// 魚：頭在 -X、背在 +Y、側面朝 ±Z；貼圖由 Tools/fish_texture.py 產生
        public static void Fish(Assembly a, Vector3 p, Quaternion r, float len, Material mat = null)
        {
            a.Push(p, r); var b = a.B(mat ?? Mats.FishSkin); float g = 1 + a.R(-.07f, .07f); b.color = new Color(.86f * g, .86f * g, .86f * g, a.exposed); var X = a.x; float L = len; const int nu = 30, nv = 20; int st = b.v.Count;
            float Up(float u) => L * (.118f * Mathf.Pow(Mathf.Sin(Mathf.Pow(Mathf.Clamp01(u * .97f + .012f), .68f) * Mathf.PI), .78f) + .012f); Vector3 Pt(float u, float t) { float an = t * Mathf.PI * 2, h = Up(u) * Mathf.SmoothStep(.16f, 1, Mathf.Min(1, u / .055f)), c = Mathf.Cos(an), sn = Mathf.Sin(an); return new Vector3((u - .5f) * L * .86f, c * h * (c > 0 ? .92f : 1.05f) - (u < .2f ? (.2f - u) * .06f * L : 0), Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), .85f) * h * .50f); }
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) { float u = i / (float)nu, t = j / (float)nv; var q = Pt(u, t); var n = Vector3.Cross(Pt(Mathf.Min(1, u + .01f), t) - Pt(Mathf.Max(0, u - .01f), t), Pt(u, t + .01f) - Pt(u, t - .01f)).normalized; if (Vector3.Dot(n, new Vector3(0, q.y, q.z)) < 0) n = -n; b.Vert(X.MultiplyPoint3x4(q), X.MultiplyVector(n).normalized, new Vector2(u, 1 - t * .80f)); }
            void Tri(int x, int y, int z) { if (Vector3.Dot(Vector3.Cross(b.v[y] - b.v[x], b.v[z] - b.v[x]), b.n[x] + b.n[y] + b.n[z]) < 0) (y, z) = (z, y); b.t.Add(x); b.t.Add(y); b.t.Add(z); }
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int o = st + j * (nu + 1) + i; Tri(o, o + 1, o + nu + 2); Tri(o, o + nu + 2, o + nu + 1); }
            void Fin(Vector2 b0, Vector2 b1, Vector2 t0, Vector2 t1, float z = 0, float splay = 0) { const int k = 7; foreach (float s in new[] { -1f, 1f }) { int o = b.v.Count; for (int j = 0; j <= 2; j++) for (int i = 0; i <= k; i++) { float u = i / (float)k, w = j / 2f; var q = Vector2.Lerp(Vector2.Lerp(b0, b1, u), Vector2.Lerp(t0, t1, u), w) * L; b.Vert(X.MultiplyPoint3x4(new Vector3(q.x, q.y, z * L + splay * L * w + s * .0022f * L * (1.2f - w))), X.MultiplyVector(new Vector3(0, 0, s)).normalized, new Vector2(u * .35f + .1f, .175f - w * .165f)); } for (int j = 0; j < 2; j++) for (int i = 0; i < k; i++) { int q = o + j * (k + 1) + i; Tri(q, q + 1, q + k + 2); Tri(q, q + k + 2, q + k + 1); } } }
            Fin(new(.41f, .008f), new(.425f, .000f), new(.565f, .125f), new(.485f, .012f)); Fin(new(.41f, -.008f), new(.425f, .000f), new(.565f, -.130f), new(.485f, -.012f)); // 尾鰭
            Fin(new(-.12f, .104f), new(.02f, .108f), new(-.05f, .185f), new(.055f, .120f)); Fin(new(.12f, .088f), new(.22f, .065f), new(.17f, .125f), new(.245f, .072f)); Fin(new(.12f, -.095f), new(.22f, -.068f), new(.17f, -.135f), new(.245f, -.075f)); for (int i = 0; i < 4; i++) foreach (float s in new[] { 1f, -1f }) { float x = .26f + i * .036f, y = s * (.055f - i * .010f); Fin(new(x, y), new(x + .018f, y * .9f), new(x + .022f, y + s * .022f), new(x + .028f, y + s * .010f)); }
            foreach (float s in new[] { 1f, -1f }) Fin(new(-.215f, .012f), new(-.215f, -.022f), new(-.115f, .010f), new(-.135f, -.030f), s * .050f, s * .018f); a.Pop();
        }

        static void FishRack(Assembly a, Vector3 p)
        {
            foreach (float z in new[] { -.55f, .55f }) { a.Log(Mats.Log, Mats.WoodPale, p + new Vector3(-.26f, -.02f, z), p + new Vector3(.05f, 1.52f, z), .027f, .022f, 9); a.Log(Mats.Log, Mats.WoodPale, p + new Vector3(.26f, -.02f, z), p + new Vector3(-.05f, 1.52f, z), .027f, .022f, 9); a.Lashing(Mats.Rope, p + new Vector3(0, 1.40f, z), Vector3.forward, .042f, 5, .007f); }
            a.Log(Mats.WoodPale, Mats.WoodPale, p + new Vector3(0, 1.43f, -.70f), p + new Vector3(0, 1.43f, .70f), .019f, .017f, 9); foreach (float s in new[] { -.13f, .13f }) a.Log(Mats.WoodPale, Mats.WoodPale, p + new Vector3(s, .98f, -.64f), p + new Vector3(s, .98f, .64f), .014f, .013f, 8);
            for (int i = 0; i < 6; i++) { var h = p + new Vector3(0, 1.41f, -.46f + i * .185f + a.R(-.02f, .02f)); float L = a.R(.26f, .36f); a.Tube(Mats.Rope, new[] { h, h + Vector3.down * .05f, h + Vector3.down * .10f }, .003f, 5, 8, .05f, false); Fish(a, h + Vector3.down * (.09f + L * .47f), Quaternion.Euler(a.R(-6, 6), 90 + a.R(-25, 25), 0) * Quaternion.Euler(0, 0, 90), L); }
        }

        static void Chimney(Assembly a, Vector3 p) { a.Lathe(Mats.Iron, p, Quaternion.identity, new[] { new Vector2(.062f, 0), new Vector2(.062f, .03f), new Vector2(.052f, .032f), new Vector2(.052f, .70f), new Vector2(.056f, .705f), new Vector2(.056f, .74f), new Vector2(.052f, .745f), new Vector2(.052f, 1.36f), new Vector2(.046f, 1.36f), new Vector2(.046f, 1.2f) }, 20, 1, 2); a.Lathe(Mats.Iron, p + Vector3.up * 1.43f, Quaternion.identity, new[] { new Vector2(.105f, 0), new Vector2(.105f, .006f), new Vector2(0, .065f) }, 20); for (int i = 0; i < 3; i++) { float t = i * 2.09f; a.Tube(Mats.Iron, new[] { p + new Vector3(Mathf.Cos(t) * .05f, 1.33f, Mathf.Sin(t) * .05f), p + new Vector3(Mathf.Cos(t) * .06f, 1.38f, Mathf.Sin(t) * .06f), p + new Vector3(Mathf.Cos(t) * .08f, 1.44f, Mathf.Sin(t) * .08f) }, .004f, 5, 3); } }

        static void Harpoon(Assembly a, Vector3 p)
        {
            for (int i = 0; i < 2; i++) { var o = p + new Vector3(-.05f, i * -.10f, -.02f - i * .16f); var u = o + new Vector3(.0f, 1.55f - i * .2f, .02f); a.Log(Mats.WoodPale, Mats.WoodPale, o, u, .0155f, .0135f, 9, .02f); if (i == 0) { a.Lathe(Mats.Iron, u - Vector3.up * .08f, Quaternion.identity, new[] { new Vector2(.017f, 0), new Vector2(.015f, .10f), new Vector2(.006f, .13f), new Vector2(.005f, .25f), new Vector2(.013f, .27f), new Vector2(0, .36f) }, 12); foreach (float s in new[] { -1f, 1f }) a.Beam(Mats.Iron, u + new Vector3(0, .20f, s * .004f), u + new Vector3(0, .13f, s * .034f), .004f, .010f, 0, .001f); } else for (int k = -1; k <= 1; k++) a.Tube(Mats.Iron, new[] { u + new Vector3(0, -.02f, 0), u + new Vector3(0, .06f, k * .035f), u + new Vector3(0, .24f, k * .04f) }, .005f, 7, 4); a.Lashing(Mats.Rope, u - Vector3.up * .06f, Vector3.up, .017f, 7, .004f); } a.Coil(Mats.Rope, new Vector3(p.x - .06f, .0f, p.z - .10f), .14f, 4, .008f, 2);
        }

        static void Grapple(Assembly a, Vector3 p)
        {
            a.Coil(Mats.RopeGrey, p, .21f, 6, .012f, 2); a.Push(p + new Vector3(.36f, .055f, .05f), 78, 35, 0); a.Lathe(Mats.Iron, Vector3.zero, Quaternion.identity, new[] { new Vector2(0, -.02f), new Vector2(.013f, -.01f), new Vector2(.013f, .22f), new Vector2(0, .23f) }, 10); for (int k = 0; k < 4; k++) { var q = Quaternion.Euler(0, 90 * k + 45, 0); var pts = new List<Vector3>(); for (int i = 0; i <= 10; i++) { float t = i / 10f * 2.7f; pts.Add(q * new Vector3(.065f - Mathf.Cos(t) * .065f, .20f + .02f * Mathf.Sin(t * .5f) + Mathf.Sin(t) * .065f - i * .003f, 0)); } a.Tube(Mats.Iron, pts, .008f, 8, 4, .05f, true, u => 1 - .75f * u * u); } a.Pop(); a.Rope(Mats.RopeGrey, p + new Vector3(.20f, .03f, .02f), p + new Vector3(.37f, .06f, .05f), -.03f, .012f, 8);
        }

        static void Oar(Assembly a, Vector3 p0, Vector3 p1)
        {
            var d = (p1 - p0).normalized; a.Log(Mats.WoodPale, Mats.WoodPale, p0, p1 - d * .5f, .021f, .023f, 10, .02f); var q = Quaternion.LookRotation(d); a.Push(p1 - d * .55f, q); a.Sheet(Mats.WoodPale, (u, v) => { float w = .085f * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(v * .93f + .07f) * Mathf.PI * .62f), .8f) + .012f; return new Vector3((u - .5f) * .01f, (u * 2 - 1) * w, v * .62f); }, 6, 14, .2f, .6f, .018f, .08f); a.Pop();
        }

        static void TarpBundle(Assembly a, Vector3 p) { for (int i = 0; i < 4; i++) { float w = .40f - i * .012f, y = i * .034f; a.Sheet(Mats.Tarp, (u, v) => { float x = u * 2 - 1, z = v * 2 - 1; return p + new Vector3(x * w * .5f + .008f * Mathf.Sin(v * 7 + i), y + .03f * Mathf.Sqrt(Mathf.Clamp01(1 - Mathf.Pow(Mathf.Abs(x), 8))) + .010f * Mathf.PerlinNoise(u * 5 + i * 3, v * 5), z * .21f + .006f * Mathf.Sin(u * 9 + i)); }, 16, 12, .8f, .5f, .012f, .06f); } a.Rope(Mats.Rope, p + new Vector3(-.09f, .03f, -.22f), p + new Vector3(-.09f, .03f, .22f), -.135f, .006f); a.Rope(Mats.Rope, p + new Vector3(.10f, .03f, -.22f), p + new Vector3(.10f, .03f, .22f), -.135f, .006f); }

        static void Railing(Assembly a)
        {
            // 低矮繩欄：立柱高低不一，只留在需要的地方，不擋視線
            Vector3[] posts = { new(-3.0f, 0, 3.98f), new(-3.0f, 0, 2.3f), new(-3.0f, 0, .5f), new(-3.0f, 0, -1.75f), new(-3.0f, 0, -3.95f), new(3.0f, 0, 3.98f), new(3.0f, 0, 2.05f), new(3.0f, 0, .95f), new(3.0f, 0, -3.95f), new(3.0f, 0, -1.9f), new(1.05f, 0, 4.0f), new(-1.05f, 0, 4.0f), new(1.0f, 0, -4.0f), new(-1.15f, 0, -4.0f) }; var h = new float[posts.Length]; for (int i = 0; i < posts.Length; i++) { h[i] = a.R(.66f, .82f); a.Log(i % 3 == 0 ? Mats.Bark : Mats.Log, Mats.WoodPale, posts[i] + Vector3.down * .22f, posts[i] + new Vector3(a.R(-.02f, .02f), h[i], a.R(-.02f, .02f)), .036f, .031f, 10); a.Lashing(Mats.Rope, posts[i] + Vector3.up * (h[i] - .10f), Vector3.up, .034f, 4, .009f); }
            void L(int i, int j, float q = .1f) { foreach (float f in new[] { .86f, .45f }) a.Rope(Mats.Rope, posts[i] + Vector3.up * h[i] * f, posts[j] + Vector3.up * h[j] * f, .05f + a.R(0, .06f), .0115f); } L(0, 1); L(1, 2); L(2, 3); L(3, 4); L(5, 6); L(6, 7); L(8, 9); L(9, 7); L(0, 11); L(5, 10); L(10, 11); L(8, 12); L(12, 13); L(13, 4);
        }

        static void NetDrape(Assembly a)
        {
            a.Sheet(Mats.Net, (u, v) => { float z = Mathf.Lerp(-1.85f, .05f, u), s = (v - .42f) * 1.25f, dr = .06f * Mathf.Sin(u * 17) + .04f * Mathf.Sin(u * 31 + 1); float y = .665f - .05f * Mathf.Sin(u * Mathf.PI) - Mathf.Max(0, Mathf.Abs(s) - .03f) * .98f + .01f; return new Vector3(3.01f + Mathf.Clamp(s, -.05f, .05f) + Mathf.Sign(s) * Mathf.Min(.03f, Mathf.Abs(s)) + dr * Mathf.Clamp01(Mathf.Abs(s) * 2) * .5f, Mathf.Max(y, s < 0 ? .03f : -.5f), z + .03f * Mathf.Sin(s * 9 + u * 6)); }, 60, 26, 3.2f, 2.1f, .003f, .05f);
            for (int i = 0; i < 7; i++) a.Lathe(i % 2 == 0 ? Mats.WoodPale : Mats.RedPaint, new Vector3(3.09f + a.R(-.01f, .02f), .16f + a.R(-.05f, .05f), -1.72f + i * .27f), Quaternion.Euler(90, a.R(-30, 30), 0), new[] { new Vector2(0, -.04f), new Vector2(.024f, -.03f), new Vector2(.031f, 0), new Vector2(.024f, .03f), new Vector2(0, .04f) }, 12);
        }

        static void Hammock(Assembly a)
        {
            Vector3 A = new(-2.62f, 1.36f, -3.42f), B = new(.62f, 1.40f, -3.46f); a.Log(Mats.Log, Mats.WoodPale, new Vector3(-2.68f, -.2f, -3.42f), new Vector3(-2.72f, 1.62f, -3.43f), .062f, .052f, 12); a.Log(Mats.Log, Mats.WoodPale, new Vector3(.68f, -.2f, -3.46f), new Vector3(.72f, 1.70f, -3.47f), .060f, .052f, 12); a.Lashing(Mats.Rope, A + Vector3.left * .08f, Vector3.up, .058f, 6, .010f); a.Lashing(Mats.Rope, B + Vector3.right * .08f, Vector3.up, .057f, 6, .010f); a.Beam(Mats.WoodDark, new Vector3(-2.70f, .05f, -3.43f), new Vector3(-2.70f, .75f, -3.95f), .05f, .05f); a.Beam(Mats.WoodDark, new Vector3(.70f, .05f, -3.47f), new Vector3(.70f, .75f, -3.96f), .05f, .05f);
            Vector3 P(float q, float w) { float s = Mathf.Lerp(.15f, .85f, q); var c = Vector3.Lerp(A, B, s); float mid = Mathf.Sin(Mathf.Clamp01(q * .92f + .04f) * Mathf.PI), sag = .66f * 4 * s * (1 - s), wd = .13f + .34f * Mathf.Pow(mid, .8f), an = w * 1.25f; float pleat = .016f * Mathf.Sin(w * 17 + q * 3) * (1.25f - mid) + .010f * Mathf.Sin(q * 13 + w * 2.2f); return c + new Vector3(0, -sag + (1 - Mathf.Cos(an)) * wd * .80f + pleat, Mathf.Sin(an) * wd * .92f); }
            a.Sheet(Mats.Canvas, (u, v) => P(u, v * 2 - 1), 64, 40, 2.6f, 1.1f, .006f, .02f); foreach (float e in new[] { 0f, 1f }) for (int i = 0; i < 9; i++) { var q = P(e, i / 4f - 1); a.Tube(Mats.Rope, new[] { q, Vector3.Lerp(q, e == 0 ? A : B, .5f), e == 0 ? A : B }, .0032f, 5, 8, .05f, false); } Pillow(a, new Vector3(-1.72f, .92f, -3.43f), 90, Mats.Wool, .38f, .11f, .27f);
        }

        static void Bed(Assembly a)
        {
            float x0 = 1.72f, x1 = 2.52f, z0 = -2.50f, z1 = -.62f; foreach (float x in new[] { x0 + .03f, x1 - .03f }) foreach (float z in new[] { z0 + .04f, z1 - .04f }) a.Beam(Mats.WoodDark, new Vector3(x, 0, z), new Vector3(x, .40f, z), .06f, .06f); a.Beam(Mats.DeckWarm, new Vector3(x0, .31f, z0), new Vector3(x0, .31f, z1), .03f, .15f); a.Beam(Mats.DeckWarm, new Vector3(x1, .31f, z0), new Vector3(x1, .31f, z1), .03f, .15f); a.Beam(Mats.DeckWarm, new Vector3(x0, .31f, z1), new Vector3(x1, .31f, z1), .03f, .15f); for (int i = 0; i < 11; i++) a.Plank(Mats.WoodPale, new Vector3((x0 + x1) / 2, .345f, z0 + .1f + i * .17f), Quaternion.Euler(0, 90, 0), new Vector3(.11f, .018f, x1 - x0 - .04f), .003f);
            a.Sheet(Mats.Linen, (u, v) => { float x = u * 2 - 1, y = v * 2 - 1, e = Mathf.Pow(Mathf.Clamp01(1 - Mathf.Pow(Mathf.Abs(x), 14)), .4f) * Mathf.Pow(Mathf.Clamp01(1 - Mathf.Pow(Mathf.Abs(y), 24)), .4f); return new Vector3(Mathf.Lerp(x0 + .02f, x1 - .02f, u), .355f + .115f * e + .012f * Mathf.PerlinNoise(u * 6, v * 9), Mathf.Lerp(z0 + .03f, z1 - .03f, v)); }, 26, 40, 1.6f, 3.6f, .004f, .02f);
            a.Sheet(Mats.Wool, (u, v) => { float x = Mathf.Lerp(x0 - .10f, x1 - .01f, u), z = Mathf.Lerp(-1.86f, z1 + .02f, v), n = Mathf.PerlinNoise(u * 5 + 3, v * 6 + 1), f = Mathf.PerlinNoise(u * 11, v * 3 + 9); float rd = 1 - Mathf.Abs(Mathf.PerlinNoise(u * 3.2f + v * 2.1f + 5, v * 3.6f - u * 1.4f + 2) * 2 - 1), rd2 = 1 - Mathf.Abs(Mathf.PerlinNoise(u * 6.5f - v * 3f + 15, v * 5f + u * 4f + 8) * 2 - 1); float y = .490f + .030f * n + .038f * rd * rd * rd + .020f * rd2 * rd2 * rd2; if (x < x0 + .02f) y -= (x0 + .02f - x) * 1.9f + .02f; if (v < .16f) y += .030f * Mathf.Sin(Mathf.Clamp01(1 - v / .16f) * 2.4f); return new Vector3(Mathf.Max(x, x0 - .035f - .02f * f), y, z + .02f * n); }, 40, 50, 2.2f, 3.2f, .010f, .03f); M(a, "throw_pillows_01", new Vector3(2.14f, .465f, -2.24f), 95, .78f, -14, 0, n => n.EndsWith("01"));
        }

        static void Shelf(Assembly a) { foreach (float z in new[] { -2.52f, -1.98f }) a.Beam(Mats.WoodDark, new Vector3(-.13f, 0, z), new Vector3(-.13f, 1.86f, z), .035f, .035f); foreach (float y in new[] { .15f, .52f, .89f, 1.20f, 1.51f }) { a.Plank(Mats.DeckWarm, new Vector3(-.165f, y, -2.25f), Quaternion.identity, new Vector3(.12f, .020f, .60f), .003f); a.Plank(Mats.Deck, new Vector3(-.285f, y, -2.25f), Quaternion.identity, new Vector3(.115f, .020f, .60f), .003f); a.Tube(Mats.Rope, new[] { new Vector3(-.108f, y + .07f, -2.53f), new Vector3(-.106f, y + .062f, -2.25f), new Vector3(-.108f, y + .07f, -1.97f) }, .004f, 6, 8); } }

        static void Rug(Assembly a) => a.Sheet(Mats.WoolBlue, (u, v) => new Vector3(Mathf.Lerp(.30f, 1.42f, u) + .012f * Mathf.Sin(v * 8), .008f + .008f * Mathf.PerlinNoise(u * 6, v * 5) + (u > .96f ? .006f : 0), Mathf.Lerp(-1.62f, -.72f, v) + .01f * Mathf.Sin(u * 7)), 28, 22, 1.6f, 1.3f, .009f, .02f);
        static void Hook(Assembly a, Vector3 p, Vector3 dir) { var pts = new List<Vector3>(); for (int i = 0; i <= 8; i++) { float t = i / 8f * 3.6f; pts.Add(p + dir * (.045f * (1 - Mathf.Cos(t)) * .5f + .01f) + Vector3.down * .03f * Mathf.Sin(t)); } a.Tube(Mats.Iron, pts, .004f, 6, 4); }
    }
}
