using System;
using UnityEngine;

namespace OceanRaft
{
    public enum WeatherKind { Clear, Cloudy, Windy, Rain, Storm, AfterRain }

    /// 一組天氣參數；所有數值都能線性混合。
    [Serializable]
    public struct WeatherState
    {
        public float cloudDensity, cloudShape, cloudErosion, cloudBottom, cloudRange; // 體積雲
        public float wind;        // 風速 km/h
        public float swell, chop; // 長湧與中浪振幅倍率
        public float ripples;     // 漣漪風速
        public float foam;        // 白沫量 0..1
        public float fogDistance; // 能見度 (m)
        public float rain;        // 雨量 0..1
        public float gloom;       // 天色陰沉程度 0..1

        public static WeatherState Lerp(in WeatherState a, in WeatherState b, float t)
        {
            float L(float x, float y) => x + (y - x) * t;
            return new WeatherState
            {
                cloudDensity = L(a.cloudDensity, b.cloudDensity), cloudShape = L(a.cloudShape, b.cloudShape),
                cloudErosion = L(a.cloudErosion, b.cloudErosion), cloudBottom = L(a.cloudBottom, b.cloudBottom),
                cloudRange = L(a.cloudRange, b.cloudRange), wind = L(a.wind, b.wind), swell = L(a.swell, b.swell),
                chop = L(a.chop, b.chop), ripples = L(a.ripples, b.ripples), foam = L(a.foam, b.foam),
                fogDistance = Mathf.Exp(L(Mathf.Log(a.fogDistance), Mathf.Log(b.fogDistance))),
                rain = L(a.rain, b.rain), gloom = L(a.gloom, b.gloom)
            };
        }
    }

    [DefaultExecutionOrder(-190)]
    public class WeatherSystem : MonoBehaviour
    {
        public static WeatherSystem I { get; private set; }

        public WeatherKind current = WeatherKind.Clear;
        public bool autoWeather = true;
        public WeatherState state;

        /// 雨幕接近程度：0 還在遠方，1 已到木筏
        public float curtain { get; private set; }
        /// 木筏上實際的雨量（雨幕抵達後才開始）
        public float localRain { get; private set; }
        /// 表面潮濕度，雨停後慢慢乾
        public float wetness { get; private set; }
        /// 平滑後的陣風強度 0..1
        public float gust { get; private set; }
        public float rainbow { get; private set; }

        WeatherState _from, _to;
        float _t = 1f, _duration = 90f, _hold, _windClock;
        System.Random _rng;

        public static readonly string[] Names = { "晴朗", "多雲", "大風", "大雨", "暴風雨", "雨後放晴" };

        public static WeatherState Preset(WeatherKind k) => k switch
        {
            WeatherKind.Clear => new WeatherState { cloudDensity = .30f, cloudShape = .945f, cloudErosion = .85f, cloudBottom = 1300, cloudRange = 1700, wind = 16, swell = .55f, chop = .55f, ripples = 8.5f, foam = .10f, fogDistance = 14000, rain = 0, gloom = 0 },
            WeatherKind.Cloudy => new WeatherState { cloudDensity = .34f, cloudShape = .875f, cloudErosion = .78f, cloudBottom = 1100, cloudRange = 2200, wind = 24, swell = .75f, chop = .75f, ripples = 9.5f, foam = .22f, fogDistance = 10000, rain = 0, gloom = .12f },
            WeatherKind.Windy => new WeatherState { cloudDensity = .33f, cloudShape = .86f, cloudErosion = .85f, cloudBottom = 1000, cloudRange = 2200, wind = 48, swell = 1.15f, chop = 1.25f, ripples = 13f, foam = .52f, fogDistance = 7000, rain = 0, gloom = .22f },
            WeatherKind.Rain => new WeatherState { cloudDensity = .32f, cloudShape = .52f, cloudErosion = .55f, cloudBottom = 700, cloudRange = 2600, wind = 34, swell = .9f, chop = 1.0f, ripples = 11f, foam = .36f, fogDistance = 1500, rain = .75f, gloom = .62f },
            WeatherKind.Storm => new WeatherState { cloudDensity = .42f, cloudShape = .50f, cloudErosion = .60f, cloudBottom = 600, cloudRange = 4200, wind = 72, swell = 1.7f, chop = 1.6f, ripples = 15f, foam = .56f, fogDistance = 1000, rain = 1f, gloom = .9f },
            _ => new WeatherState { cloudDensity = .32f, cloudShape = .895f, cloudErosion = .82f, cloudBottom = 1100, cloudRange = 2400, wind = 18, swell = .7f, chop = .6f, ripples = 8.5f, foam = .16f, fogDistance = 9000, rain = 0, gloom = .05f },
        };

        void Awake()
        {
            I = this;
            _rng = new System.Random();
            state = _from = _to = Preset(current);
            _hold = 200;
        }

        /// 切換天氣。海象以 60–120 秒慢慢過渡。
        public void Set(WeatherKind k, float seconds = -1)
        {
            if (seconds < 0) seconds = Mathf.Lerp(60, 120, (float)_rng.NextDouble());
            _frozen = -1; _from = state; _to = Preset(k); current = k; _t = 0; _duration = Mathf.Max(seconds, .001f);
            _hold = seconds + Mathf.Lerp(120, 300, (float)_rng.NextDouble());
            if (seconds < .01f) { state = _to; _t = 1; curtain = localRain = state.rain > .05f ? 1 : 0; localRain *= state.rain; wetness = state.rain > .05f ? 1 : 0; rainbow = k == WeatherKind.AfterRain ? 1 : 0; }
        }

        /// 測試用：指定雨幕推進程度，雨尚未落到木筏
        public void DebugCurtain(float c) { _frozen = c; localRain = 0; wetness = 0; }
        float _frozen = -1;

        void Update()
        {
            float dt = Time.deltaTime;
            if (_t < 1)
            {
                _t = Mathf.Min(1, _t + dt / _duration);
                state = WeatherState.Lerp(_from, _to, Mathf.SmoothStep(0, 1, _t));
            }
            else if (autoWeather && (_hold -= dt) <= 0) Set(PickNext());

            // 雨幕先在遠方出現，再推進到木筏
            bool raining = _to.rain > .05f && state.rain > .12f;
            curtain = Mathf.MoveTowards(curtain, raining ? 1 : 0, dt / (raining ? 32f : 20f));
            if (_frozen >= 0) { curtain = _frozen; localRain = 0; if (_t >= 1 && !raining) _frozen = -1; return; }
            localRain = Smooth.To(localRain, curtain >= .98f ? state.rain : 0, raining ? 5f : 7f, dt);
            wetness = localRain > wetness ? Smooth.To(wetness, Mathf.Clamp01(localRain * 1.5f), 14f, dt)
                                          : Mathf.MoveTowards(wetness, 0, dt / 260f);
            rainbow = Smooth.To(rainbow, current == WeatherKind.AfterRain && localRain < .15f ? 1 : 0, 14f, dt);

            _windClock += dt * (.10f + state.wind * .0035f);
            float g = Smooth.Noise(_windClock, 31.7f) * .5f + .5f;
            gust = Smooth.To(gust, Mathf.Clamp01(g), .8f, dt);
        }

        WeatherKind PickNext()
        {
            double r = _rng.NextDouble();
            switch (current)
            {
                case WeatherKind.Rain: return r < .22 ? WeatherKind.Storm : WeatherKind.AfterRain;
                case WeatherKind.Storm: return r < .4 ? WeatherKind.Rain : WeatherKind.AfterRain;
                case WeatherKind.Windy: return r < .3 ? WeatherKind.Rain : WeatherKind.Cloudy;
                case WeatherKind.Cloudy: return r < .62 ? WeatherKind.Clear : r < .82 ? WeatherKind.Windy : WeatherKind.Rain;
                default: return r < .62 ? WeatherKind.Cloudy : r < .93 ? WeatherKind.Clear : WeatherKind.Windy;
            }
        }

        /// 即時風速（含陣風），m/s
        public float Transition => _t;
        public float WindMps => state.wind / 3.6f * (.72f + .56f * gust);
    }
}
