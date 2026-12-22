using UnityEngine;

namespace OceanRaft
{
    /// 單調三次插值曲線（24 小時循環），不會過衝，避免曝光忽亮忽暗。
    public class DayCurve
    {
        readonly float[] _x, _y, _m;

        public DayCurve(params float[] xy) : this(0f, xy) { }
        /// 一天結束時數值增加 24 的曲線（時鐘對太陽時）。不加這段，跨過午夜時太陽會倒退掃過整個白天
        public static DayCurve Clock(params float[] xy) => new DayCurve(24f, xy);

        DayCurve(float perDay, float[] xy)
        {
            int n = xy.Length / 2;
            _x = new float[n + 2]; _y = new float[n + 2]; _m = new float[n + 2];
            for (int i = 0; i < n; i++) { _x[i + 1] = xy[2 * i]; _y[i + 1] = xy[2 * i + 1]; }
            _x[0] = _x[n] - 24; _y[0] = _y[n] - perDay; _x[n + 1] = _x[1] + 24; _y[n + 1] = _y[1] + perDay;
            for (int i = 1; i <= n; i++)
            {
                float d0 = (_y[i] - _y[i - 1]) / (_x[i] - _x[i - 1]), d1 = (_y[i + 1] - _y[i]) / (_x[i + 1] - _x[i]);
                _m[i] = d0 * d1 <= 0 ? 0 : 2 * d0 * d1 / (d0 + d1);
            }
            _m[0] = _m[n]; _m[n + 1] = _m[1];
        }

        public float At(float h)
        {
            h = Mathf.Repeat(h, 24f);
            if (h < _x[0]) h += 24; else if (h > _x[^1]) h -= 24;
            int i = 0;
            while (i < _x.Length - 2 && h > _x[i + 1]) i++;
            float w = _x[i + 1] - _x[i], t = Mathf.Clamp01((h - _x[i]) / w), t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * _y[i] + (t3 - 2 * t2 + t) * w * _m[i] + (-2 * t3 + 3 * t2) * _y[i + 1] + (t3 - t2) * w * _m[i + 1];
        }
    }

    public static class Smooth
    {
        /// 與影格率無關的指數平滑
        public static float To(float a, float b, float tau, float dt) => Mathf.Lerp(b, a, Mathf.Exp(-dt / Mathf.Max(tau, 1e-4f)));

        /// 多層平滑雜訊，-1..1，用於火焰與漂流等不規律變化
        public static float Noise(float t, float seed)
        {
            float a = Mathf.PerlinNoise(t, seed) + .5f * Mathf.PerlinNoise(t * 2.17f + 13.1f, seed + 7.7f) + .25f * Mathf.PerlinNoise(t * 4.63f + 3.7f, seed + 19.3f);
            return Mathf.Clamp(a / 1.75f * 2f - 1f, -1, 1) * 1.4f;
        }
    }
}
