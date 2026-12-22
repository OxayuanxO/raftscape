using System.IO;
using UnityEditor;
using UnityEngine;

namespace OceanRaft.EditorTools
{
    /// 程式化產生的平面貼圖：海圖、魚皮。
    public static class ArtBuilder
    {
        const string Dir = ProjectSetup.Root + "/Generated/Art";
        static float N(float x, float y) => Mathf.PerlinNoise(x + 100, y + 100);
        static float F(float x, float y) => N(x, y) * .5f + N(x * 2.1f, y * 2.1f) * .27f + N(x * 4.3f, y * 4.3f) * .15f + N(x * 8.7f, y * 8.7f) * .08f;

        static void Save(string name, Texture2D t, bool srgb = true)
        {
            string p = $"{Dir}/{name}.png"; File.WriteAllBytes(p, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(p);
            var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.sRGBTexture = srgb; ti.anisoLevel = 8; ti.mipmapEnabled = true; ti.streamingMipmaps = true; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
        }

        public static void Build(bool force = false)
        {
            ProjectSetup.EnsureFolder(Dir); if (force || !File.Exists(Dir + "/SeaChart_BC.png")) Chart(); if (force || !File.Exists(Dir + "/Fish_BC.png")) Fish(); if (force || !File.Exists(Dir + "/Embers_BC.png")) Embers();
        }

        static void Chart()
        {
            const int W = 1536, H = 1024; var t = new Texture2D(W, H, TextureFormat.RGB24, false); var px = new Color[W * H]; Color paper = new(.80f, .70f, .52f), ink = new(.20f, .13f, .08f), land = new(.70f, .58f, .36f), sea = new(.72f, .70f, .58f);
            float Land(float u, float v) { float a = F(u * 3.1f + 2.2f, v * 2.4f + 5.1f), b = F(u * 9 + 7, v * 7 + 1); float edge = Mathf.Abs(u - .52f) * .42f + Mathf.Abs(v - .5f) * .2f; return a * .8f + b * .2f + edge * .55f; }
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W, v = y / (float)H, l = Land(u, v), stain = F(u * 5, v * 4), fib = N(u * 260, v * 180); bool isLand = l > .62f; var c = Color.Lerp(paper, isLand ? land : sea, .55f);
                    float coast = Mathf.Abs(l - .62f); if (coast < .0035f) c = Color.Lerp(ink, c, .15f); if (!isLand) for (int k = 1; k < 5; k++) if (Mathf.Abs(l - (.62f - k * .014f)) < .0009f) c = Color.Lerp(c, ink, .42f - k * .07f);
                    if (x % 192 < 2 || y % 192 < 2) c = Color.Lerp(c, ink, .28f);
                    float bx = Mathf.Min(x, W - 1 - x), by = Mathf.Min(y, H - 1 - y), bd = Mathf.Min(bx, by); if (bd is > 26 and < 30 || bd is > 44 and < 46) c = ink; if (bd is >= 30 and <= 44 && ((bx < by ? y : x) / 48) % 2 == 0) c = Color.Lerp(c, ink, .8f);
                    // 羅盤玫瑰
                    float dx = (x - 1210) / 118f, dy = (y - 262) / 118f, r = Mathf.Sqrt(dx * dx + dy * dy); if (r < 1.12f) { float an = Mathf.Atan2(dy, dx), s = Mathf.Abs(Mathf.Repeat(an / (Mathf.PI / 4) + .5f, 1) - .5f) * 2; float len = Mathf.RoundToInt(an / (Mathf.PI / 4)) % 2 == 0 ? 1f : .62f; if (s < (1 - r / len) * .55f) c = Mathf.Repeat(an / (Mathf.PI / 4) + .5f, 1) > .5f ? ink : Color.Lerp(paper, ink, .25f); if (Mathf.Abs(r - .70f) < .012f || Mathf.Abs(r - 1.08f) < .01f) c = ink; }
                    // 航線
                    float px0 = (u - .12f) / .62f; if (px0 is > 0 and < 1) { float rv = .30f + .34f * px0 + .06f * Mathf.Sin(px0 * 7); if (Mathf.Abs(v - rv) < .0022f && Mathf.Repeat(px0 * 34, 1) < .6f) c = new Color(.52f, .13f, .08f); }
                    c *= .90f + .16f * stain + .05f * fib; if (stain > .60f) c = Color.Lerp(c, new Color(.50f, .36f, .20f), (stain - .60f) * 1.6f); float ed = Mathf.Clamp01(1 - bd / 90f); c = Color.Lerp(c, new Color(.42f, .30f, .17f), ed * ed * .5f); px[y * W + x] = c;
                }
            t.SetPixels(px); Save("SeaChart_BC", t);
        }

        static void Embers()
        {
            const int W = 256; var t = new Texture2D(W, W, TextureFormat.RGB24, false); var px = new Color[W * W];
            for (int y = 0; y < W; y++) for (int x = 0; x < W; x++) { float u = x / (float)W, v = y / (float)W, d1 = 9, d2 = 9; int gx = (int)(u * 7), gy = (int)(v * 7); for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { float cx = gx + i + .2f + .6f * N(gx + i + .37f, gy + j + .71f), cy = gy + j + .2f + .6f * N(gx + i + 9.3f, gy + j + 4.1f), d = Mathf.Sqrt((u * 7 - cx) * (u * 7 - cx) + (v * 7 - cy) * (v * 7 - cy)); if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d; } float gap = 1 - Mathf.SmoothStep(0, .42f, d2 - d1), g = Mathf.Clamp01(gap * .9f + .16f * F(u * 9, v * 9) + (F(u * 3, v * 3) - .45f) * .9f) * Mathf.Lerp(1.15f, .45f, v); px[y * W + x] = new Color(g, g * g * .85f, g * g * g * .6f); }
            t.SetPixels(px); Save("Embers_BC", t);
        }

        static void Fish()
        {
            const int W = 512, H = 256; var t = new Texture2D(W, H, TextureFormat.RGB24, false); var px = new Color[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W, v = y / (float)H, back = Mathf.Abs(v - .5f) * 2; // v=0.5 為腹部，0/1 為背
                    var c = Color.Lerp(new Color(.62f, .58f, .50f), new Color(.17f, .19f, .19f), Mathf.SmoothStep(.35f, .85f, back)); float sc = Mathf.Abs(Mathf.Sin(u * 150 + (y / 7 % 2) * 1.57f)) * Mathf.Abs(Mathf.Sin(v * 115)); c *= .82f + .26f * sc; c = Color.Lerp(c, new Color(.40f, .26f, .15f), .38f * F(u * 6, v * 5)); // 風乾的褐色
                    float bar = Mathf.SmoothStep(.55f, .75f, N(u * 16, v * 1.5f)) * Mathf.SmoothStep(.4f, .7f, back); c *= 1 - .4f * bar; px[y * W + x] = c;
                }
            t.SetPixels(px); Save("Fish_BC", t);
        }
    }
}
