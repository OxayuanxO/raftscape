using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanRaft.EditorTools
{
    /// 小房間（約 3 x 2.5 m）：立柱、木板牆（留有縫隙）、門、兩扇外推窗、可站立的屋頂與門前鐵皮雨遮。
    public static partial class RaftBuilder
    {
        public const float CX0 = -.40f, CX1 = 2.60f, CZ0 = -2.60f, CZ1 = -.10f; // 房間外緣
        const float RoofFront = 2.34f, RoofBack = 2.20f;
        static readonly Rect DoorHole = new(.12f, 0, .84f, 1.92f);          // 前牆 x, y
        static readonly Rect WinPort = new(-1.86f, .98f, .86f, .66f);       // 左牆 z, y
        static readonly Rect WinStern = new(.42f, .98f, .90f, .66f);        // 後牆 x, y

        static float RoofY(float z) => Mathf.Lerp(RoofBack, RoofFront, Mathf.InverseLerp(CZ0, CZ1, z));

        /// 沿牆鋪直立木板。at(s,y,o) 把牆面座標轉成 3D（o = 朝外偏移）。
        static void PlankWall(Assembly a, float s0, float s1, Func<float, float> top, Func<float, float, float, Vector3> at, Quaternion face, Rect? hole, bool batten)
        {
            float s = s0;
            while (s < s1 - .02f)
            {
                float w = Mathf.Min(a.R(.115f, .19f), s1 - s); if (s1 - s - w < .05f) w = s1 - s; float mid = s + w / 2, t = top(mid) - .02f, gap = a.R(.0025f, .0095f); double k = a.rng.NextDouble();
                var m = k < .5 ? Mats.Deck : k < .78 ? Mats.DeckWarm : k < .9 ? Mats.WoodPale : Mats.WoodDark;
                void Piece(float y0, float y1, float ss, float ww) { if (y1 - y0 < .04f || ww < .02f) return; a.Plank(m, at(ss, (y0 + y1) / 2, a.R(-.002f, .003f)), face * Quaternion.Euler(-90 + a.R(-.15f, .15f), a.R(-.35f, .35f), 0), new Vector3(ww - gap, .021f, y1 - y0), .0035f, .003f, .20f); }
                if (hole is { } h && s + w > h.xMin + .005f && s < h.xMax - .005f)
                {
                    float l = Mathf.Max(0, h.xMin - s), r = Mathf.Max(0, s + w - h.xMax); if (l > .02f) Piece(.01f, t, s + l / 2, l); if (r > .02f) Piece(.01f, t, s + w - r / 2, r);
                    float is0 = s + l, iw = w - l - r; Piece(.01f, h.yMin, is0 + iw / 2, iw); Piece(h.yMax, t, is0 + iw / 2, iw);
                }
                else Piece(.01f, t, mid, w);
                s += w;
            }
        }

        static void Cabin(Assembly a, Assembly inside)
        {
            // 牆板同時看得到內外兩面：外側受雨，內側仍以 exposed 標記為半濕
            a.exposed = .55f; var W = Mats.WoodDark; const float P = .085f;
            foreach (float x in new[] { CX0 + .045f, CX1 - .045f }) foreach (float z in new[] { CZ0 + .045f, CZ1 - .045f }) a.Beam(W, new Vector3(x, -.02f, z), new Vector3(x, RoofY(z) - .02f, z), P, P);
            // 橫撐（內側）
            foreach (float y in new[] { .10f, .86f, 1.72f })
            {
                a.Beam(W, new Vector3(CX1 - .05f, y, CZ0 + .09f), new Vector3(CX1 - .05f, y, CZ1 - .09f), .045f, .06f);
                a.Beam(W, new Vector3(CX0 + .05f, y, CZ0 + .09f), new Vector3(CX0 + .05f, y, CZ1 - .09f), .045f, .06f);
                a.Beam(W, new Vector3(CX0 + .09f, y, CZ0 + .05f), new Vector3(CX1 - .09f, y, CZ0 + .05f), .045f, .06f);
                a.Beam(W, new Vector3(DoorHole.xMax + .05f, y, CZ1 - .05f), new Vector3(CX1 - .09f, y, CZ1 - .05f), .045f, .06f); a.Beam(W, new Vector3(CX0 + .09f, y, CZ1 - .05f), new Vector3(DoorHole.xMin - .05f, y, CZ1 - .05f), .045f, .06f);
            }
            PlankWall(a, CZ0, CZ1, z => RoofY(z), (s, y, o) => new Vector3(CX0 - .012f - o, y, s), Quaternion.Euler(0, -90, 0), WinPort, true);
            PlankWall(a, CZ0, CZ1, z => RoofY(z), (s, y, o) => new Vector3(CX1 + .012f + o, y, s), Quaternion.Euler(0, 90, 0), null, true);
            PlankWall(a, CX0, CX1, _ => RoofBack, (s, y, o) => new Vector3(s, y, CZ0 - .012f - o), Quaternion.Euler(0, 180, 0), WinStern, true);
            PlankWall(a, CX0, CX1, _ => RoofFront, (s, y, o) => new Vector3(s, y, CZ1 + .012f + o), Quaternion.identity, DoorHole, true);
            // 門框、窗框、門檻
            void Frame(Rect r, Func<float, float, Vector3> f, float w, bool sill) { a.Beam(W, f(r.xMin - w / 2, r.yMin), f(r.xMin - w / 2, r.yMax + w), w, .055f); a.Beam(W, f(r.xMax + w / 2, r.yMin), f(r.xMax + w / 2, r.yMax + w), w, .055f); a.Beam(W, f(r.xMin - w * 1.6f, r.yMax + w / 2), f(r.xMax + w * 1.6f, r.yMax + w / 2), .058f, w); if (sill) a.Beam(W, f(r.xMin - w * 1.8f, r.yMin - .02f), f(r.xMax + w * 1.8f, r.yMin - .02f), .10f, .035f); }
            Frame(DoorHole, (s, y) => new Vector3(s, y, CZ1 + .012f), .055f, false); Frame(WinPort, (s, y) => new Vector3(CX0 - .012f, y, s), .05f, true); Frame(WinStern, (s, y) => new Vector3(s, y, CZ0 - .012f), .05f, true);
            a.Plank(W, new Vector3(DoorHole.center.x, .008f, CZ1), Quaternion.Euler(0, 90, 0), new Vector3(.12f, .024f, DoorHole.width), .006f);

            // 屋頂：椽、雙層木板，可站立
            a.exposed = 1;
            for (int i = 0; i < 6; i++) { float x = Mathf.Lerp(CX0 + .05f, CX1 - .05f, i / 5f); a.Beam(W, new Vector3(x, RoofY(CZ0 - .22f) - .005f, CZ0 - .22f), new Vector3(x, RoofY(CZ1 + .12f) - .005f, CZ1 + .12f), .05f, .085f); }
            float rz = CZ0 - .25f; while (rz < CZ1 + .14f)
            {
                float w = a.R(.14f, .21f); double k = a.rng.NextDouble(); var m = k < .55 ? Mats.Deck : k < .85 ? Mats.WoodPale : Mats.DeckWarm; float c = a.R(.6f, 1.6f), y = RoofY(rz + w / 2) + .055f; var q = Quaternion.Euler(0, 90, 0) * Quaternion.Euler(0, a.R(-.15f, .15f), 3.2f);
                a.Plank(m, new Vector3((CX0 - .2f + c) / 2, y, rz + w / 2), q, new Vector3(w - .006f, .026f, c - (CX0 - .2f) - .005f), .004f, .003f, .22f); a.Plank(m, new Vector3((c + CX1 + .2f) / 2, y + a.R(-.002f, .002f), rz + w / 2), q, new Vector3(w - .006f, .026f, CX1 + .2f - c - .005f), .004f, .003f, .22f); rz += w;
            }
            // 屋頂底面防水帆布（從室內看得到）
            inside.Sheet(Mats.Canvas, (u, v) => { float x = Mathf.Lerp(CX0 + .02f, CX1 - .02f, u), z = Mathf.Lerp(CZ0 + .02f, CZ1 - .02f, v); return new Vector3(x, RoofY(z) + .036f - .010f * Mathf.Abs(Mathf.Sin(u * 5 * Mathf.PI)) , z); }, 30, 6, 3f, 2.5f, .003f);

            // 門前雨遮：波浪鐵皮
            a.Log(Mats.Log, Mats.WoodPale, new Vector3(CX0 + .04f, -.02f, 1.10f), new Vector3(CX0 + .04f, 2.06f, 1.10f), .046f, .040f, 12); a.Log(Mats.Log, Mats.WoodPale, new Vector3(CX1 - .06f, -.02f, 1.10f), new Vector3(CX1 - .06f, 2.06f, 1.10f), .046f, .040f, 12);
            a.Log(Mats.Log, Mats.WoodPale, new Vector3(CX0 - .16f, 2.07f, 1.10f), new Vector3(CX1 + .16f, 2.07f, 1.10f), .040f, .036f, 12);
            foreach (float x in new[] { CX0 + .04f, CX1 - .06f }) a.Lashing(Mats.Rope, new Vector3(x, 2.05f, 1.10f), new Vector3(.4f, 1, 0), .05f, 6, .009f);
            for (int i = 0; i < 4; i++) { float x = Mathf.Lerp(CX0 + .08f, CX1 - .08f, i / 3f); a.Beam(W, new Vector3(x, RoofFront - .07f, CZ1 + .02f), new Vector3(x, 2.095f, 1.20f), .042f, .05f); }
            for (int i = 0; i < 4; i++)
            {
                float x0 = CX0 - .17f + i * .80f, lift = i % 2 * .008f, sk = a.R(-.012f, .012f); float len = a.R(1.42f, 1.50f);
                a.Sheet(Mats.Tin, (u, v) => { float x = x0 + u * .87f + sk * v, z = CZ1 - .02f + v * len; return new Vector3(x, Mathf.Lerp(RoofFront - .025f, 2.125f, v * len / 1.3f) + lift + .010f * Mathf.Sin(u * .87f / .076f * 2 * Mathf.PI) + .004f * Mathf.Sin(v * 5 + i), z); }, 96, 8, .87f / .076f / 24f * .98f, .9f, .0015f, .12f);
            }
            // 雨水槽：剖半的管子，導向收集桶
            a.Sheet(Mats.Rust, (u, v) => { float an = Mathf.PI * (1 + u); return new Vector3(Mathf.Lerp(CX1 + .2f, CX0 - .24f, v), 2.075f - v * .05f + Mathf.Sin(an) * .05f, 1.44f + Mathf.Cos(an) * .05f); }, 12, 20, .2f, 3f, .003f);
        }

        /// 門與窗板：獨立物件，原點在鉸鏈上
        public static GameObject DoorLeaf(Transform parent)
        {
            var a = new Assembly(71) { exposed = .8f }; float w = DoorHole.width - .02f, h = DoorHole.height - .03f, x = .01f;
            while (x < w - .02f) { float pw = Mathf.Min(a.R(.12f, .18f), w + .01f - x); if (w - x - pw < .05f) pw = w + .01f - x; a.Plank(a.R(0, 1) < .5f ? Mats.DeckWarm : Mats.Deck, new Vector3(x + pw / 2, h / 2 + .02f, 0), Quaternion.Euler(-90, 0, 0), new Vector3(pw - .005f, .022f, h), .0035f, .002f, .2f); x += pw; }
            foreach (float y in new[] { .28f, 1.55f }) a.Plank(Mats.WoodDark, new Vector3(w / 2 + .01f, y, -.024f), Quaternion.Euler(0, 90, 0), new Vector3(.026f, .10f, w - .05f), .005f); a.Beam(Mats.WoodDark, new Vector3(.08f, .34f, -.024f), new Vector3(w - .07f, 1.49f, -.024f), .085f, .024f, 0);
            foreach (float y in new[] { .28f, 1.55f }) { a.Plank(Mats.Iron, new Vector3(.13f, y, .016f), Quaternion.Euler(0, 90, 0), new Vector3(.006f, .035f, .26f), .002f, 0); a.Lathe(Mats.Iron, new Vector3(0, y - .03f, .016f), Quaternion.identity, new[] { new Vector2(0, 0), new Vector2(.010f, 0), new Vector2(.010f, .06f), new Vector2(0, .06f) }, 10); }
            foreach (float s in new[] { -1f, 1f }) { var p = new List<Vector3>(); for (int i = 0; i <= 10; i++) { float t = i / 10f * Mathf.PI; p.Add(new Vector3(w - .06f, .98f + Mathf.Cos(t) * .065f, s * (.012f + Mathf.Sin(t) * .042f))); } a.Tube(Mats.Iron, p, .0065f, 8, 4); }
            var go = new GameObject("Door"); go.transform.SetParent(parent, false); go.transform.localPosition = new Vector3(DoorHole.xMin + .005f, 0, CZ1 + .014f); MeshStore.Emit(a, go.transform, "Door"); return go;
        }

        /// 上緣鉸鏈的外推窗板；side 0 左牆 1 後牆
        public static GameObject Shutter(Transform parent, int side)
        {
            var r = side == 0 ? WinPort : WinStern; var a = new Assembly(80 + side) { exposed = .8f }; float w = r.width - .015f, h = r.height - .01f, x = -w / 2;
            while (x < w / 2 - .02f) { float pw = Mathf.Min(a.R(.11f, .17f), w / 2 - x); if (w / 2 - x - pw < .05f) pw = w / 2 - x; a.Plank(a.R(0, 1) < .6f ? Mats.Deck : Mats.DeckWarm, new Vector3(x + pw / 2, -h / 2, 0), Quaternion.Euler(-90, 0, 0), new Vector3(pw - .004f, .018f, h), .003f, .002f, .2f); x += pw; }
            foreach (float y in new[] { -.12f, -h + .12f }) a.Plank(Mats.WoodDark, new Vector3(0, y, -.02f), Quaternion.Euler(0, 90, 0), new Vector3(.02f, .06f, w - .06f), .004f); foreach (float s in new[] { -1f, 1f }) a.Plank(Mats.Iron, new Vector3(s * w * .3f, -.07f, .012f), Quaternion.Euler(90, 0, 0), new Vector3(.03f, .005f, .15f), .0015f, 0);
            var go = new GameObject(side == 0 ? "Window Port" : "Window Stern"); go.transform.SetParent(parent, false);
            go.transform.localPosition = side == 0 ? new Vector3(CX0 - .03f, r.yMax + .005f, r.center.x) : new Vector3(r.center.x, r.yMax + .005f, CZ0 - .03f); go.transform.localRotation = Quaternion.Euler(0, side == 0 ? -90 : 180, 0);
            var leaf = new GameObject("Leaf"); leaf.transform.SetParent(go.transform, false); MeshStore.Emit(a, leaf.transform, "Shutter"); return leaf;
        }

        /// 爬上屋頂的梯子（房間左側牆外）
        static void Ladder(Assembly a)
        {
            Vector3 b0 = new(-1.04f, 0, -.58f), t0 = new(-.60f, 3.02f, -.58f);
            foreach (float s in new[] { -.21f, .21f }) a.Log(Mats.Log, Mats.WoodPale, b0 + Vector3.forward * s, t0 + Vector3.forward * s * .92f, .032f, .027f, 10);
            for (int i = 0; i < 9; i++) { float q = (.28f + i * .31f) / 3.02f; var c = Vector3.Lerp(b0, t0, q); a.Log(Mats.DeckWarm, Mats.WoodPale, c + new Vector3(0, 0, -.27f), c + new Vector3(0, a.R(-.01f, .01f), .27f), .019f, .017f, 8); foreach (float s in new[] { -.205f, .205f }) a.Lashing(Mats.Rope, c + Vector3.forward * s, new Vector3(.3f, 1, .5f), .034f, 4, .006f); }
        }
    }
}
