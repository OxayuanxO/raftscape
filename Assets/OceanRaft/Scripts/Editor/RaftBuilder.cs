using System.Collections.Generic;
using UnityEngine;

namespace OceanRaft.EditorTools
{
    /// 木筏船體：原木、橫樑、甲板、浮桶與綁繩。座標為木筏本地空間，甲板頂面 y = 0，船頭 +Z。
    public static partial class RaftBuilder
    {
        public static void Build(Transform raft)
        {
            ArtBuilder.Build(); var a = new Assembly(20261222); Hull(a); MeshStore.Emit(a, raft, "Hull");
            var c = new Assembly(411); var ins = new Assembly(412) { exposed = 0 }; Cabin(c, ins); Ladder(c); MeshStore.Emit(c, raft, "Cabin");
            var p = new Assembly(77); Props(p, ins); MeshStore.Emit(p, raft, "Props"); MeshStore.Emit(ins, raft, "Interior"); Fixtures(raft);
        }

        static void Hull(Assembly a)
        {
            // 甲板下的深色底板：縫隙看下去是暗的，不會透出背景
            a.Plank(Mats.WoodDark, new Vector3(0, -.075f, 0), Quaternion.identity, new Vector3(6.02f, .03f, 8.0f), .004f, 0, 0);
            float[] beams = { -3.62f, -2.05f, -.45f, 1.1f, 2.55f, 3.66f };
            // 縱向原木
            for (int i = 0; i < 10; i++)
            {
                float x = -2.78f + i * .618f + a.R(-.02f, .02f), r = a.R(.175f, .225f);
                a.Log(Mats.Log, Mats.WoodPale, new Vector3(x, -.315f, -3.98f - a.R(0, .22f)), new Vector3(x + a.R(-.02f, .02f), -.315f, 3.98f + a.R(0, .26f)), r, r * a.R(.82f, .97f));
            }
            // 橫樑與綁繩
            foreach (var z in beams)
            {
                a.Log(Mats.Log, Mats.WoodPale, new Vector3(-3.10f - a.R(0, .10f), -.095f, z), new Vector3(3.10f + a.R(0, .10f), -.095f, z + a.R(-.02f, .02f)), .072f, .064f, 12);
                for (int i = 0; i < 10; i++) if (i is 0 or 9 || a.R(0, 1) > .4f) a.Lashing(Mats.Rope, new Vector3(-2.78f + i * .618f, -.20f, z), Vector3.right + Vector3.forward * a.R(-.3f, .3f), .17f, 4, .011f, .8f);
            }
            // 甲板：寬窄長短不一的木板，接縫落在橫樑上
            float px = -2.97f; int row = 0;
            while (px < 2.9f)
            {
                float w = Mathf.Min(a.R(.135f, .235f), 2.99f - px); if (w < .07f) break; float z0 = -3.97f + a.R(-.03f, .03f);
                var cuts = new List<float> { z0 }; int start = a.rng.Next(1, 3); for (int c = start; c < beams.Length - 1; c += a.rng.Next(2, 4)) cuts.Add(beams[c] + a.R(-.015f, .015f)); cuts.Add(3.97f + a.R(-.05f, .06f));
                for (int c = 0; c < cuts.Count - 1; c++)
                {
                    float za = cuts[c] + .003f, zb = cuts[c + 1] - .003f, th = a.R(.030f, .040f); double k = a.rng.NextDouble(); var m = k < .60 ? Mats.Deck : k < .84 ? Mats.DeckWarm : k < .93 ? Mats.WoodPale : Mats.WoodDark;
                    a.Plank(m, new Vector3(px + w / 2, -th / 2 + a.R(-.004f, .002f), (za + zb) / 2), Quaternion.Euler(a.R(-.06f, .06f), a.R(-.12f, .12f), a.R(-.7f, .7f)), new Vector3(w - a.R(.006f, .014f), th, zb - za), .005f, .003f, .22f);
                    // 釘頭
                    for (int e = 0; e < 2; e++) for (int s = -1; s <= 1; s += 2) a.Lathe(Mats.Iron, new Vector3(px + w / 2 + s * w * .28f, .0005f, e == 0 ? za + .035f : zb - .035f), Quaternion.identity, new[] { new Vector2(.0065f, 0), new Vector2(.0055f, .0022f), new Vector2(0, .003f) }, 8);
                }
                px += w; row++;
            }
            // 外框與護舷木
            foreach (float s in new[] { -1f, 1f })
            {
                a.Log(Mats.Log, Mats.WoodPale, new Vector3(s * 3.04f, .055f, -4.05f), new Vector3(s * 3.03f, .05f, .2f), .066f, .060f, 12); a.Log(Mats.Bark, Mats.WoodPale, new Vector3(s * 3.04f, .05f, .12f), new Vector3(s * 3.05f, .055f, 4.1f), .062f, .068f, 12);
                foreach (var z in beams) a.Lashing(Mats.Rope, new Vector3(s * 3.04f, .0f, z), Vector3.forward, .098f, 5, .011f, 1.15f);
            }
            a.Log(Mats.Log, Mats.WoodPale, new Vector3(-3.15f, .06f, 4.02f), new Vector3(3.15f, .055f, 4.04f), .066f, .06f, 12); a.Log(Mats.Log, Mats.WoodPale, new Vector3(-3.15f, .055f, -4.03f), new Vector3(3.15f, .06f, -4.02f), .062f, .068f, 12);
            // 封邊板：擋住板端與護舷木下方的水平縫，否則會從甲板縫看穿到船外的天空
            foreach (float s in new[] { -1f, 1f })
            {
                a.Plank(Mats.WoodDark, new Vector3(0, -.062f, s * 4.005f), Quaternion.LookRotation(Vector3.right, Vector3.forward * s), new Vector3(.125f, .026f, 6.08f), .004f, .001f, 0);
                a.Plank(Mats.WoodDark, new Vector3(s * 3.022f, -.062f, 0), Quaternion.LookRotation(Vector3.forward, Vector3.right * s), new Vector3(.125f, .022f, 8.0f), .004f, .001f, 0);
            }
        }
    }
}
