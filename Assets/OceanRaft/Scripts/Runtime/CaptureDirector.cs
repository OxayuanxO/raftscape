using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft
{
    /// 自動截圖與效能量測。exe: OceanRaft.exe -orPlan plan.json -orOut 資料夾；Editor: 讀取 Temp/or_plan.json。
    public class CaptureDirector : MonoBehaviour
    {
        [Serializable] public class Step
        {
            public string name; public float hour = -1; public string weather = ""; public float moonDays = -1; public float[] pos; public float[] rot;
            public bool world; public float fov = 0; public float wait = 1.5f; public string aa = ""; public string quality = ""; public int fire = -1; public float speed = 0; public float bench = 0; public bool noShot; public float indoor = -1; public string cmd = ""; public float record = 0; public float shotEvery = 0;
        }
        [Serializable] public class Plan { public List<Step> steps = new(); public int width = 1920, height = 1080; public bool quit = true; public bool png; }

        public static bool Active { get; private set; }
        public static event Action<string> Command;
        public static readonly List<string> Report = new();
        public Camera cam;
        Plan _plan; string _out;

        void Awake()
        {
            Active = false; Report.Clear(); string file = null; var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) { if (a[i] == "-orPlan") file = a[i + 1]; if (a[i] == "-orOut") _out = a[i + 1]; }
#if UNITY_EDITOR
            string ed = "Temp/or_plan.json"; if (file == null && File.Exists(ed)) { file = ed; _out = "Temp/or_shots"; }
#endif
            if (file == null || !File.Exists(file)) return;
            _plan = JsonUtility.FromJson<Plan>(File.ReadAllText(file)); _out ??= "Shots"; Directory.CreateDirectory(_out); Active = true;
        }

        void Start() { if (Active) StartCoroutine(Run()); }
#if UNITY_EDITOR
        // 背景截圖時編輯器以逐格方式推進並標記為暫停，HDRP 會因此凍結水面時間；這裡手動補上（僅編輯器截圖用，實際遊玩與 exe 不需要）。
        object _sim; System.Reflection.FieldInfo _simTime;
        void LateUpdate()
        {
            if (!Active || !UnityEditor.EditorApplication.isPaused || RaftBuoyancy.I == null) return;
            const System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            if (_sim == null) { _sim = typeof(WaterSurface).GetField("simulation", bf)?.GetValue(RaftBuoyancy.I.water); if (_sim == null) return; _simTime = _sim.GetType().GetField("simulationTime", bf); }
            _simTime?.SetValue(_sim, (float)_simTime.GetValue(_sim) + Time.deltaTime);
        }
#endif

        /// 連續記錄畫面亮度（48x27 格），用來檢查整天有沒有跳變、閃爍或全黑
        IEnumerator Record(Step s)
        {
            var big = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var small = new RenderTexture(48, 27, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var mid = new RenderTexture(384, 216, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true };
            var csv = new System.Text.StringBuilder("time,hour,ev,lum,maxCell,dMean,dCell,ms\n"); float t0 = Time.realtimeSinceStartup, next = 0, shot = 0; float[] prev = null; int n = 0; var tex = new Texture2D(48, 27, TextureFormat.RGB24, false); float worst = 0;
            while (Time.realtimeSinceStartup - t0 < s.record)
            {
                yield return new WaitForEndOfFrame(); float t = Time.realtimeSinceStartup - t0; worst = Mathf.Max(worst, Time.unscaledDeltaTime); if (t < next) continue; next = t + .1f; ScreenCapture.CaptureScreenshotIntoRenderTexture(big); Graphics.Blit(big, mid); Graphics.Blit(mid, small); var o = RenderTexture.active; RenderTexture.active = small; tex.ReadPixels(new Rect(0, 0, 48, 27), 0, 0); RenderTexture.active = o;
                var px = tex.GetPixels32(); var cur = new float[px.Length]; float sum = 0, mx = 0, dm = 0, dc = 0; for (int i = 0; i < px.Length; i++) { float l = (px[i].r * .2126f + px[i].g * .7152f + px[i].b * .0722f) / 255f; cur[i] = l; sum += l; mx = Mathf.Max(mx, l); if (prev != null) { float d = l - prev[i]; dm += d; dc = Mathf.Max(dc, Mathf.Abs(d)); } }
                csv.Append(t.ToString("0.00")).Append(',').Append(GameClock.I.hour.ToString("0.000")).Append(',').Append(SkyDriver.I.EV.ToString("0.00")).Append(',').Append((sum / px.Length).ToString("0.0000")).Append(',').Append(mx.ToString("0.000")).Append(',').Append((dm / px.Length).ToString("0.0000")).Append(',').Append(dc.ToString("0.000")).Append(',').Append((worst * 1000).ToString("0")).Append('\n'); worst = 0; prev = cur;
                if (s.shotEvery > 0 && t >= shot) { shot += s.shotEvery; var im = new Texture2D(big.width, big.height, TextureFormat.RGB24, false); var up = RenderTexture.GetTemporary(big.descriptor); Graphics.Blit(big, up, new Vector2(1, -1), new Vector2(0, 1)); var ac = RenderTexture.active; RenderTexture.active = up; im.ReadPixels(new Rect(0, 0, big.width, big.height), 0, 0); RenderTexture.active = ac; RenderTexture.ReleaseTemporary(up); /* 同一格擷取兩次螢幕，第二次會是黑的，所以重用 big */ File.WriteAllBytes(Path.Combine(_out, s.name + "_" + (n++).ToString("00") + ".jpg"), im.EncodeToJPG(85)); Destroy(im); }
            }
            File.WriteAllText(Path.Combine(_out, s.name + ".csv"), csv.ToString()); Destroy(tex); big.Release(); small.Release(); mid.Release();
        }

        IEnumerator Run()
        {
            Application.runInBackground = true; Cursor.lockState = CursorLockMode.None; QualitySettings.vSyncCount = 0;
            bool player = !Application.isEditor; RenderTexture rt = null;
            if (player) Screen.SetResolution(_plan.width, _plan.height, FullScreenMode.Windowed); else { rt = new RenderTexture(_plan.width, _plan.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); cam.targetTexture = rt; }
            if (WeatherSystem.I) WeatherSystem.I.autoWeather = false; if (GameClock.I) GameClock.I.paused = true;
            while (!Boot.Done) yield return null; yield return new WaitForSeconds(2.5f);
            foreach (var s in _plan.steps)
            {
                if (s.quality != "") { Command?.Invoke("quality " + s.quality); yield return null; }
                if (s.hour >= 0) GameClock.I.SetHour(s.hour); if (s.moonDays >= 0) SkyDriver.I.moonPhaseDays = s.moonDays - (GameClock.I.day + GameClock.I.hour / 24f) * .5f;
                if (s.weather != "") WeatherSystem.I.Set((WeatherKind)Enum.Parse(typeof(WeatherKind), s.weather), 0);
                if (s.fov > 0) cam.fieldOfView = s.fov; if (s.indoor >= 0) SkyDriver.I.indoor = s.indoor; GameClock.I.paused = s.speed <= 0; if (s.speed > 0) GameClock.I.speed = s.speed;
                 if (s.cmd == "strike") SkyFx.I.Strike(1500, 20); else if (s.cmd == "strikeFar") SkyFx.I.Strike(4200, -12); else if (s.cmd.StartsWith("curtain ")) WeatherSystem.I.DebugCurtain(float.Parse(s.cmd.Substring(8), System.Globalization.CultureInfo.InvariantCulture)); else if (s.cmd != "") foreach (var one in s.cmd.Split(';')) Command?.Invoke(one.Trim());
                if (s.aa != "") cam.GetComponent<HDAdditionalCameraData>().antialiasing = s.aa == "TAA" ? HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing : HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                if (s.pos != null && s.pos.Length == 3 && !PlayerController.Driven)
                {
                    var tr = cam.transform; tr.SetParent(s.world ? null : RaftBuoyancy.I.transform, false); tr.localPosition = new Vector3(s.pos[0], s.pos[1], s.pos[2]);
                    if (s.rot != null && s.rot.Length >= 2) tr.localRotation = Quaternion.Euler(s.rot[0], s.rot[1], s.rot.Length > 2 ? s.rot[2] : 0);
                }
                SkyDriver.I.Apply(s.speed <= 0 && (s.hour >= 0 || s.weather != "" || s.pos != null)); if (s.fire >= 0) FireSource.SetAll(s.fire > 0); else if (s.hour >= 0) FireSource.SyncAll(); float t0 = Time.time; while (Time.time - t0 < s.wait) yield return null;
                if (s.bench > 0)
                {
                    var f = new List<float>(); float b0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - b0 < s.bench) { yield return null; f.Add(Time.unscaledDeltaTime); }
                    f.Sort(); float sum = 0; foreach (var q in f) sum += q; int k = Mathf.Max(1, f.Count / 100); float w = 0; for (int i = 0; i < k; i++) w += f[f.Count - 1 - i];
                    Report.Add($"{{\"name\":\"{s.name}\",\"quality\":\"{QualitySettings.names[QualitySettings.GetQualityLevel()]}\",\"res\":\"{Screen.width}x{Screen.height}\",\"avgFps\":{f.Count / sum:F1},\"low1Fps\":{k / w:F1},\"frames\":{f.Count}}}");
                }
                if (s.record > 0) yield return Record(s);
                if (s.noShot) continue;
                if (player) yield return new WaitForEndOfFrame(); else yield return null; Texture2D tex;
                if (player) tex = ScreenCapture.CaptureScreenshotAsTexture();
                else { var o = RenderTexture.active; RenderTexture.active = rt; tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = o; }
                File.WriteAllBytes(Path.Combine(_out, s.name + (_plan.png ? ".png" : ".jpg")), _plan.png ? tex.EncodeToPNG() : tex.EncodeToJPG(90)); Destroy(tex);
            }
            Report.Add($"{{\"name\":\"timing\",\"time\":{Time.time:F2},\"frames\":{Time.frameCount},\"minClearance\":{RaftBuoyancy.I.MinClearance:0.000},\"rides\":{RaftBuoyancy.I.Rides}}}");
            File.WriteAllText(Path.Combine(_out, "report.json"), "[" + string.Join(",\n", Report) + "]"); if (rt) cam.targetTexture = null;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            if (_plan.quit) Application.Quit();
#endif
        }
    }
}
