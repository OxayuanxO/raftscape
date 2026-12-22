using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace OceanRaft.EditorTools
{
    /// 程式化星空（含銀河）與月面貼圖。
    public static class SkyBuilder
    {
        const string Dir = ProjectSetup.Root + "/Generated/Sky";

        static float Hash(int x, int y, int z, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177; h ^= h >> 16; return (h & 0xffffff) / 16777215f; } }
        static float Noise(Vector3 p, int s)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z); float a = p.x - x, b = p.y - y, c = p.z - z;
            a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b); c = c * c * (3 - 2 * c); float L(float q, float r, float t) => q + (r - q) * t;
            return L(L(L(Hash(x, y, z, s), Hash(x + 1, y, z, s), a), L(Hash(x, y + 1, z, s), Hash(x + 1, y + 1, z, s), a), b),
                     L(L(Hash(x, y, z + 1, s), Hash(x + 1, y, z + 1, s), a), L(Hash(x, y + 1, z + 1, s), Hash(x + 1, y + 1, z + 1, s), a), b), c);
        }
        static float Fbm(Vector3 p, int o, int s) { float r = 0, a = .5f, t = 0; for (int i = 0; i < o; i++) { r += a * Noise(p, s + i); t += a; p *= 2.07f; a *= .55f; } return r / t; }

        static Vector3 FaceDir(int f, float u, float v) => (f switch
        {
            0 => new Vector3(1, -v, -u), 1 => new Vector3(-1, -v, u), 2 => new Vector3(u, 1, v),
            3 => new Vector3(u, -1, -v), 4 => new Vector3(u, -v, 1), _ => new Vector3(-u, -v, -1)
        }).normalized;

        public static Cubemap Stars(bool force = false)
        {
            string path = Dir + "/Stars.asset"; ProjectSetup.EnsureFolder(Dir);
            var old = AssetDatabase.LoadAssetAtPath<Cubemap>(path); if (old != null && !force) return old;
            const int S = 2048; const int G = 256; // 銀河用低解析計算再內插
            var pole = new Vector3(.42f, .55f, .72f).normalized; var core = Vector3.Cross(pole, new Vector3(.1f, 1, .2f)).normalized;
            var px = new Color[6][]; for (int f = 0; f < 6; f++) px[f] = new Color[S * S];
            for (int f = 0; f < 6; f++)
            {
                var low = new Vector3[(G + 1) * (G + 1)]; int ff = f;
                Parallel.For(0, G + 1, y => { for (int x = 0; x <= G; x++) {
                    var d = FaceDir(ff, x / (float)G * 2 - 1, y / (float)G * 2 - 1); float lat = Vector3.Dot(d, pole), cen = Vector3.Dot(d, core) * .5f + .5f;
                    float warp = (Fbm(d * 2.3f, 4, 5) - .5f) * .22f, w = Mathf.Lerp(.10f, .24f, cen * cen); float band = Mathf.Exp(-(lat + warp) * (lat + warp) / (w * w));
                    float cl = Mathf.Pow(Fbm(d * 5.5f, 6, 11), 1.6f) * 2.1f; float dust = Mathf.SmoothStep(.40f, .66f, Fbm(d * 7.5f + Vector3.one * 9, 6, 23)) * Mathf.Exp(-(lat + warp * .6f) * (lat + warp * .6f) / (.055f * .055f + .05f * .05f * cen));
                    float b = band * cl * Mathf.Lerp(.35f, 1.15f, cen * cen) * (1 - .86f * dust); var warm = Vector3.Lerp(new Vector3(.72f, .82f, 1.05f), new Vector3(1.05f, .86f, .68f), Mathf.Clamp01(cen * cen * 1.1f * band));
                    low[y * (G + 1) + x] = warm * b * .060f; } });
                Parallel.For(0, S, y => { for (int x = 0; x < S; x++) {
                    float gx = (x + .5f) / S * G, gy = (y + .5f) / S * G; int ix = (int)gx, iy = (int)gy; float a = gx - ix, b = gy - iy; int o = iy * (G + 1) + ix;
                    var q = Vector3.Lerp(Vector3.Lerp(low[o], low[o + 1], a), Vector3.Lerp(low[o + G + 1], low[o + G + 2], a), b); px[ff][y * S + x] = new Color(q.x * 1.5f + .0018f, q.y * 1.5f + .0032f, q.z * 1.5f + .0064f, 1); /* 夜天光 */ } });
            }
            var rng = new System.Random(77); double Rn() => rng.NextDouble();
            void Splat(Vector3 d, Color c, float rad)
            {
                float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z); int f; float u, v;
                if (ax >= ay && ax >= az) { f = d.x > 0 ? 0 : 1; u = (d.x > 0 ? -d.z : d.z) / ax; v = -d.y / ax; }
                else if (ay >= az) { f = d.y > 0 ? 2 : 3; u = d.x / ay; v = (d.y > 0 ? d.z : -d.z) / ay; }
                else { f = d.z > 0 ? 4 : 5; u = (d.z > 0 ? d.x : -d.x) / az; v = -d.y / az; }
                float cx = (u * .5f + .5f) * S - .5f, cy = (v * .5f + .5f) * S - .5f; int r = Mathf.CeilToInt(rad * 2.6f);
                for (int y = Mathf.Max(0, (int)cy - r); y <= Mathf.Min(S - 1, (int)cy + r + 1); y++) for (int x = Mathf.Max(0, (int)cx - r); x <= Mathf.Min(S - 1, (int)cx + r + 1); x++)
                    { float q = ((x - cx) * (x - cx) + (y - cy) * (y - cy)) / (rad * rad); if (q < 6.5f) px[f][y * S + x] += c * Mathf.Exp(-q * 1.3f); }
            }
            for (int i = 0; i < 52000; i++)
            {
                double z = Rn() * 2 - 1, an = Rn() * System.Math.PI * 2, r = System.Math.Sqrt(1 - z * z); var d = new Vector3((float)(r * System.Math.Cos(an)), (float)z, (float)(r * System.Math.Sin(an)));
                float lat = Mathf.Abs(Vector3.Dot(d, pole)); if (Rn() > .30 + .70 * System.Math.Exp(-lat * lat / .07)) continue;
                float b = Mathf.Min(1.6f, .011f * (float)System.Math.Pow(1 - Rn() * .9985, -.62)); // 冪次分佈：暗星多、亮星極少
                float bv = (float)Rn(); var col = bv < .22f ? new Color(.68f, .80f, 1.1f) : bv < .7f ? new Color(.95f, .97f, 1f) : bv < .9f ? new Color(1.05f, .92f, .72f) : new Color(1.12f, .74f, .48f);
                Splat(d, col * b * 6.0f, Mathf.Lerp(.60f, 1.05f, Mathf.InverseLerp(.02f, .9f, b)));
            }
            var cube = new Cubemap(S, TextureFormat.RGBAHalf, true) { name = "Stars", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            for (int f = 0; f < 6; f++) cube.SetPixels(px[f], (CubemapFace)f, 0);
            cube.Apply(true, false); EditorUtility.CompressCubemapTexture(cube, TextureFormat.BC6H, TextureCompressionQuality.Fast);
            if (old != null) { EditorUtility.CopySerialized(cube, old); return old; }
            AssetDatabase.CreateAsset(cube, path); return cube;
        }

        public static Texture2D Moon(bool force = false)
        {
            string path = Dir + "/Moon.asset"; ProjectSetup.EnsureFolder(Dir); var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path); if (old != null && !force) return old;
            const int S = 1024; var px = new Color[S * S]; var rng = new System.Random(5); var cr = new Vector4[260];
            for (int i = 0; i < cr.Length; i++) { float a = (float)rng.NextDouble() * 6.283f, r = Mathf.Sqrt((float)rng.NextDouble()) * .97f, s = Mathf.Lerp(.006f, .06f, Mathf.Pow((float)rng.NextDouble(), 3.5f)); cr[i] = new Vector4(Mathf.Cos(a) * r, Mathf.Sin(a) * r, s, (float)rng.NextDouble()); }
            Parallel.For(0, S, y => { for (int x = 0; x < S; x++) {
                float u = (x + .5f) / S * 2 - 1, v = (y + .5f) / S * 2 - 1, r2 = u * u + v * v; var p = new Vector3(u, v, Mathf.Sqrt(Mathf.Max(0, 1 - r2)));
                float maria = Mathf.SmoothStep(.45f, .60f, Fbm(p * 1.7f + new Vector3(3.1f, .7f, 1.9f), 5, 3)), hl = Fbm(p * 9, 5, 9); float g = Mathf.Lerp(.92f, .50f, maria) * (.84f + .30f * hl);
                foreach (var c in cr) { float d = Mathf.Sqrt((u - c.x) * (u - c.x) + (v - c.y) * (v - c.y)) / c.z; if (d < 1.0f) g *= Mathf.Lerp(.86f, 1f, d * d); else if (d < 1.35f) g *= 1 + .16f * (1.35f - d) / .35f; if (c.w > .95f && d < 9) g += .05f * Mathf.Exp(-d * .5f) * (.5f + hl); }
                px[y * S + x] = new Color(g, g * .985f, g * .955f, 1); } });
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true, false) { name = "Moon", wrapMode = TextureWrapMode.Clamp }; t.SetPixels(px); t.Apply(true); EditorUtility.CompressTexture(t, TextureFormat.BC7, TextureCompressionQuality.Normal);
            if (old != null) { EditorUtility.CopySerialized(t, old); return old; }
            AssetDatabase.CreateAsset(t, path); return t;
        }
    }
}
