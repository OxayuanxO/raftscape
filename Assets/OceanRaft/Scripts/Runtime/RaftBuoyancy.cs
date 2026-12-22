using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft
{
    /// 在木筏底部取樣多個水面高度，擬合平面得到起伏與傾斜，再以彈簧阻尼呈現重量感。
    [DefaultExecutionOrder(-100)]
    public class RaftBuoyancy : MonoBehaviour
    {
        public static RaftBuoyancy I { get; private set; }
        public WaterSurface water;
        public Vector2 halfSize = new Vector2(2.7f, 3.7f);
        static readonly Vector2 edgeSize = new Vector2(2.98f, 3.98f); // 甲板外緣，吃水過深的檢查範圍
        const float reserve = .34f, floor = .07f; // 低於 reserve 開始額外浮起；floor 是甲板與海面的最小間距
        [Tooltip("平靜時甲板高出水面的高度")] public float freeboard = .46f;
        public float heaveFrequency = .44f, tiltFrequency = .38f; // Hz
        public float heaveDamping = .62f, tiltDamping = .55f;

        public const int NX = 5, NZ = 7; // 35 個取樣點，最外圈落在甲板邊緣
        readonly WaterSearchResult[] _res = new WaterSearchResult[NX * NZ];
        readonly float[] _h = new float[NX * NZ];
        float _y, _vy; Vector2 _tilt, _vt; // tilt: x = 繞 X 的俯仰, y = 繞 Z 的橫搖 (rad)
        bool _init;

        public float SampleHeight(int i) => _h[i];
        static WaterSearchResult _q;
        /// 任意位置的海面高度（釣魚浮標、鳥類俯衝用）
        public static float WaterHeight(Vector3 p)
        {
            if (I == null || I.water == null) return 0; var prm = new WaterSearchParameters { startPositionWS = new float3(p.x, 0, p.z), targetPositionWS = new float3(p.x, 0, p.z), error = .02f, maxIterations = 6, includeDeformation = false, excludeSimulation = false, outputNormal = false };
            return I.water.ProjectPointOnWaterSurface(prm, out _q) ? _q.projectedPositionWS.y : 0;
        }
        public bool Ready { get; private set; }
        public Vector3 AngularVelocity => new Vector3(_vt.x, 0, _vt.y);
        public float HeaveVelocity => _vy;
        /// 執行以來，取樣點上「甲板面 − 水面」的最小值（公尺）；大於 0 代表海水從未高過甲板
        public float MinClearance { get; private set; } = 9;

        /// 最後一道保險啟動的格數
        public int Rides { get; private set; }
        readonly Vector2[] _pt = new Vector2[NX * NZ];

        void Awake()
        {
            I = this; float[] fx = { -edgeSize.x, -halfSize.x * .52f, 0, halfSize.x * .52f, edgeSize.x }, fz = { -edgeSize.y, -halfSize.y * .68f, -halfSize.y * .34f, 0, halfSize.y * .34f, halfSize.y * .68f, edgeSize.y };
            for (int iz = 0; iz < NZ; iz++) for (int ix = 0; ix < NX; ix++) _pt[iz * NX + ix] = new Vector2(fx[ix], fz[iz]);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 1 / 20f);
            float sum = 0, sx = 0, sz = 0, sxx = 0, szz = 0; int ok = 0;
            for (int iz = 0; iz < NZ; iz++)
                for (int ix = 0; ix < NX; ix++)
                {
                    int i = iz * NX + ix;
                    float px = _pt[i].x, pz = _pt[i].y;
                    var prm = new WaterSearchParameters
                    {
                        startPositionWS = _res[i].candidateLocationWS,
                        targetPositionWS = new float3(px, 0, pz),
                        error = .01f, maxIterations = 8, includeDeformation = false, excludeSimulation = false, outputNormal = false
                    };
                    // 切換畫質的瞬間海面資料可能無效，超出合理範圍就沿用上一格
                    if (water.ProjectPointOnWaterSurface(prm, out _res[i]) && Mathf.Abs(_res[i].projectedPositionWS.y) < 9f) { float y = _res[i].projectedPositionWS.y; _h[i] = _init ? Mathf.MoveTowards(_h[i], y, 9f * dt) : y; ok++; }
                    else _res[i].candidateLocationWS = new float3(px, 0, pz);
                    sum += _h[i]; sx += _h[i] * px; sz += _h[i] * pz; sxx += px * px; szz += pz * pz;
                }
            Ready = ok == NX * NZ;
            float mean = sum / (NX * NZ), slopeX = sx / sxx, slopeZ = sz / szz;
            var tiltTarget = new Vector2(-Mathf.Atan(slopeZ), Mathf.Atan(slopeX)) * .9f;

            if (!_init) { if (!Ready) return; _y = mean; _tilt = tiltTarget; _init = true; }

            // 半隱式彈簧阻尼，拆成小步長保持穩定
            // 甲板越接近水面浮力越大，而且各點分開計算：被浪頂起的那一角先抬起來，大浪不會漫過甲板
            const int sub = 4; float d = dt / sub, wh = 2 * Mathf.PI * heaveFrequency, wt = 2 * Mathf.PI * tiltFrequency;
            for (int k = 0; k < sub; k++)
            {
                float lift = 0; var twist = Vector2.zero; float snx = Mathf.Sin(_tilt.x), snz = Mathf.Sin(_tilt.y);
                for (int i = 0; i < _h.Length; i++) { var q = _pt[i]; float sunk = reserve - (_y + freeboard + q.x * snz - q.y * snx - _h[i]); if (sunk <= 0) continue; float f = Mathf.Min(sunk, .6f) * sunk; lift += f; twist.x -= f * q.y; twist.y += f * q.x; }
                _vy += (wh * wh * (mean - _y) - 2 * heaveDamping * wh * _vy + lift * 26f) * d; _y += _vy * d;
                _vt += (wt * wt * (tiltTarget - _tilt) - 2 * tiltDamping * wt * _vt + twist * 1.6f) * d; _tilt += _vt * d;
            }
            // 最後一道保險：海面仍追上甲板時，木筏直接騎在浪上。間距隨時間連續變化，所以不會跳動
            { float low = 9, snx = Mathf.Sin(_tilt.x), snz = Mathf.Sin(_tilt.y); for (int i = 0; i < _h.Length; i++) low = Mathf.Min(low, _y + freeboard + _pt[i].x * snz - _pt[i].y * snx - _h[i]); if (low < floor) { float up = floor - low; _y += up; if (dt > 0) _vy = Mathf.Max(_vy, Mathf.Min(up / dt, 1.5f)); Rides++; } }
            float t = Time.time;
            float yaw = Smooth.Noise(t * .021f, 4.2f) * 1.6f; // 緩慢的船頭擺動
            var drift = new Vector3(Smooth.Noise(t * .05f, 9.1f), 0, Smooth.Noise(t * .043f, 2.6f)) * .07f;
            transform.SetPositionAndRotation(new Vector3(drift.x, _y + freeboard, drift.z),
                Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(_tilt.x * Mathf.Rad2Deg, 0, _tilt.y * Mathf.Rad2Deg));
            if (Time.timeSinceLevelLoad > 6)
                for (int iz = 0; iz < NZ; iz++)
                    for (int ix = 0; ix < NX; ix++)
                    {
                        float px = _pt[iz * NX + ix].x, pz = _pt[iz * NX + ix].y;
                        MinClearance = Mathf.Min(MinClearance, transform.TransformPoint(px, 0, pz).y - _h[iz * NX + ix]);
                    }
        }
    }
}
