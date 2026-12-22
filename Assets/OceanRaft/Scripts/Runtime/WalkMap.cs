using UnityEngine;

namespace OceanRaft
{
    /// 可行走範圍的距離圖（木筏本地 XZ）。由編輯器把實際網格投影而成，玩家的圓形身體只跟距離比較，不用物理引擎，木筏搖晃時不會抖動或滑動。
    public class WalkMap : ScriptableObject
    {
        public Vector2 min; public float cell = .05f; public int nx, nz; public byte[] dist; // 每格到最近障礙的距離，單位 1/100 m，上限 2.55
        public float floorY0, floorY1; public float floorZ0, floorZ1;                          // 地面高度沿 z 線性變化（屋頂有坡度）

        public float Floor(float z) => Mathf.Lerp(floorY0, floorY1, Mathf.InverseLerp(floorZ0, floorZ1, z));

        float D(int x, int z) => x < 0 || z < 0 || x >= nx || z >= nz ? 0 : dist[z * nx + x] * .01f;

        public float Distance(Vector2 p)
        {
            float fx = (p.x - min.x) / cell - .5f, fz = (p.y - min.y) / cell - .5f; int x = Mathf.FloorToInt(fx), z = Mathf.FloorToInt(fz); fx -= x; fz -= z;
            return Mathf.Lerp(Mathf.Lerp(D(x, z), D(x + 1, z), fx), Mathf.Lerp(D(x, z + 1), D(x + 1, z + 1), fx), fz);
        }

        public Vector2 Gradient(Vector2 p)
        {
            float h = cell; var g = new Vector2(Distance(p + new Vector2(h, 0)) - Distance(p - new Vector2(h, 0)), Distance(p + new Vector2(0, h)) - Distance(p - new Vector2(0, h)));
            return g.sqrMagnitude < 1e-8f ? Vector2.zero : g.normalized;
        }

        /// 把圓形身體推出障礙
        public Vector2 Resolve(Vector2 p, float r)
        {
            for (int i = 0; i < 6; i++) { float d = Distance(p); if (d >= r) break; var g = Gradient(p); if (g == Vector2.zero) break; p += g * Mathf.Min(r - d + .001f, .06f); }
            return p;
        }

        /// 離 p 最近、放得下身體的位置
        public Vector2 Nearest(Vector2 p, float r)
        {
            if (Distance(p) >= r) return p; var best = p; float bd = 1e9f;
            for (int z = 0; z < nz; z++) for (int x = 0; x < nx; x++) { if (D(x, z) < r + .01f) continue; var q = min + new Vector2((x + .5f) * cell, (z + .5f) * cell); float d = (q - p).sqrMagnitude; if (d < bd) { bd = d; best = q; } }
            return best;
        }
    }
}
