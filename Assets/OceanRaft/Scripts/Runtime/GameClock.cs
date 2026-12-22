using UnityEngine;

namespace OceanRaft
{
    /// 遊戲時間。預設 24 分鐘一天，日出與日落時段走得較慢。
    [DefaultExecutionOrder(-200)]
    public class GameClock : MonoBehaviour
    {
        public static GameClock I { get; private set; }

        [Range(0, 24)] public float hour = 16.6f;
        public int day;
        public float dayMinutes = 24f;
        public bool paused;
        public float speed = 1f;

        float _k = 1f, _targetHour = -1f, _blend, _fromHour;

        void Awake()
        {
            I = this;
            // 各時段的相對速度積分後正規化，確保整天仍是 dayMinutes 分鐘
            double sum = 0; const int N = 2400;
            for (int i = 0; i < N; i++) sum += (24.0 / N) / Rate(24f * i / N);
            _k = (float)(sum / 60.0); // 每「dayMinutes 分鐘」對應一天
        }

        static float Window(float h, float a, float b, float soft) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a - soft, a + soft, h)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(b - soft, b + soft, h)));

        static float Rate(float h) => 1f - 0.58f * Mathf.Max(Window(h, 5.1f, 7.0f, .35f), Window(h, 16.6f, 19.0f, .35f));

        public float HoursPerSecond => Rate(hour) * _k / dayMinutes;

        void Update()
        {
            float dt = Time.deltaTime;
            if (_targetHour >= 0)
            {
                // 睡眠時快速推進時間
                _blend += dt / 3f;
                float span = Mathf.Repeat(_targetHour - _fromHour, 24f);
                SetHourRaw(_fromHour + span * Mathf.SmoothStep(0, 1, _blend));
                if (_blend >= 1) { _targetHour = -1; }
                return;
            }
            if (!paused) SetHourRaw(hour + HoursPerSecond * speed * dt);
        }

        void SetHourRaw(float h)
        {
            float n = Mathf.Repeat(h, 24f);
            if (n + 12f < hour) day++;
            hour = n;
        }

        public void SetHour(float h) { _targetHour = -1; hour = Mathf.Repeat(h, 24f); }
        public void SleepUntil(float h) { _fromHour = hour; _targetHour = Mathf.Repeat(h, 24f); _blend = 0; }
        public bool Sleeping => _targetHour >= 0;
        public string Label => $"{(int)hour:00}:{(int)(hour * 60) % 60:00}";
    }
}
