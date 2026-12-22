using System.Collections;
using UnityEngine;

namespace OceanRaft
{
    /// 啟動流程：載入畫面後方實際繪製白天、夜晚、暴風雨、室內與鳥類，把所有 Shader 與管線狀態先建好，避免遊玩中卡頓。
    [DefaultExecutionOrder(200)]
    public class Boot : MonoBehaviour
    {
        public static bool Done { get; private set; }
        public Camera cam; public float startHour = 16.75f;
        void Awake() => Done = false;

        struct Stop { public string text; public float hour; public WeatherKind w; public bool fire; public Vector3 pos; public Vector2 look; public float indoor; public bool all; }

        IEnumerator Start()
        {
            var ui = GameUI.I; var clock = GameClock.I; var w = WeatherSystem.I; bool cap = CaptureDirector.Active; ui.Loading(.02f, "正在準備海面"); yield return null; yield return null;
            if (Application.isEditor && cap) { ui.LoadingDone(); Done = true; yield break; }
            var stops = new[]
            {
                new Stop { text = "正在準備海面與天空", hour = 10, w = WeatherKind.Clear, pos = new(-.4f, 1.6f, 1.8f), look = new(0, 5) },
                new Stop { text = "正在編織木筏", hour = 13, w = WeatherKind.Cloudy, pos = new(-1.9f, 1.6f, 3.2f), look = new(155, 12), all = true },
                new Stop { text = "正在點亮燈籠", hour = 22, w = WeatherKind.Clear, fire = true, pos = new(-.4f, 1.6f, 3.0f), look = new(170, 8), all = true },
                new Stop { text = "正在點亮燈籠", hour = 22, w = WeatherKind.Clear, fire = true, pos = new(1.4f, 1.6f, -.6f), look = new(200, 10), indoor = 1 },
                new Stop { text = "正在召喚風雨", hour = 15, w = WeatherKind.Storm, fire = true, pos = new(-.4f, 1.6f, 1.8f), look = new(-40, 0), all = true },
                new Stop { text = "正在召喚風雨", hour = 23, w = WeatherKind.Storm, fire = true, pos = new(-.4f, 1.6f, 1.8f), look = new(180, 0), all = true },
                new Stop { text = "正在等太陽", hour = 17.8f, w = WeatherKind.AfterRain, fire = true, pos = new(-.4f, 1.6f, 2.8f), look = new(0, -4), all = true },
            };
            bool pz = clock.paused; clock.paused = true; var tr = cam.transform; var raft = RaftBuoyancy.I.transform; float d0 = Time.realtimeSinceStartup; PlayerController.Hold = true;
            for (int i = 0; i < stops.Length; i++)
            {
                var s = stops[i]; ui.Loading((i + .2f) / stops.Length, s.text); clock.SetHour(s.hour); w.Set(s.w, 0); SkyDriver.I.indoor = s.indoor; SkyDriver.I.Apply(true); FireSource.SetAll(s.fire); BirdSystem.I?.Preview(s.all); if (s.w == WeatherKind.Storm) SkyFx.I.Strike(2200, 0);
                for (int f = 0; f < 9; f++) { tr.position = raft.TransformPoint(s.pos); tr.rotation = Quaternion.Euler(s.look.y + (f % 3 - 1) * 14, s.look.x + (f - 4) * 22, 0); yield return null; }
            }
            BirdSystem.I?.Preview(false); w.Set(WeatherKind.Clear, 0); SkyDriver.I.indoor = 0; clock.SetHour(startHour); clock.paused = cap ? true : pz; SkyDriver.I.Apply(true); FireSource.SyncAll(); PlayerController.Hold = false; ui.Loading(1, "");
            for (int f = 0; f < 45; f++) yield return null; Debug.Log("[OceanRaft] 預熱 " + (Time.realtimeSinceStartup - d0).ToString("0.0") + " 秒"); System.GC.Collect(); yield return null; Done = true; ui.LoadingDone();
        }
    }
}
