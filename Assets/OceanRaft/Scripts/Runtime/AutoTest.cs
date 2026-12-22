using System.Collections;
using System.Globalization;
using UnityEngine;

namespace OceanRaft
{
    /// 自動測試指令：由 CaptureDirector 的測試計畫呼叫，走真正的玩家、互動與介面程式。
    public class AutoTest : MonoBehaviour
    {
        void OnEnable() => CaptureDirector.Command += Do;
        void OnDisable() => CaptureDirector.Command -= Do;
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        float _jit, _pen; Vector3 _prevLocal, _prevD; bool _track; int _n; Vector2 _dir; float _maxStep;

        void Do(string c)
        {
            var a = c.Split(' '); var p = PlayerController.I; var ui = GameUI.I;
            switch (a[0])
            {
                case "player": PlayerController.Driven = true; p.Teleport(new Vector2(F(a[1]), F(a[2])), F(a[3]), F(a[4])); break;
                case "roof": PlayerController.Driven = true; p.Teleport(new Vector2(F(a[1]), F(a[2])), F(a[3]), F(a[4]), true); break;
                case "look": p.Look(F(a[1]), F(a[2])); break;
                case "walk": p.AutoMove = new Vector2(F(a[1]), F(a[2])); p.AutoRun = a.Length > 3; break;
                case "free": PlayerController.Driven = false; break;
                case "use": { int k = a.Length > 2 ? int.Parse(a[2]) : 0; foreach (var x in Interactable.All) if (x.kind.ToString() == a[1] && k-- == 0) { p.Use(x); break; } break; }
                case "aim": { int k = a.Length > 2 ? int.Parse(a[2]) : 0; foreach (var x in Interactable.All) if (x.kind.ToString() == a[1] && k-- == 0) { var d = Quaternion.Inverse(p.raft.rotation) * (x.WorldCenter - (p.raft.TransformPoint(p.Local) + Vector3.up * 1.64f)); p.Look(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); break; } break; }
                case "e": p.PressE(); break;
                case "lamp": p.ToggleLamp(); break;
                case "zoom": p.SetZoom(F(a[1])); break;
                case "time": ui.ToggleTime(); break;
                case "settings": ui.ToggleSettings(); break;
                case "closeui": ui.Close(); ui.CloseSleep(); break;
                case "sleep": ui.StartSleep(F(a[1])); break;
                case "photo": PhotoMode.I.Enter(); break;
                case "photopose": PhotoMode.I.Pose(p.raft.TransformPoint(new Vector3(F(a[1]), F(a[2]), F(a[3]))), F(a[4]), F(a[5])); break;
                case "photodof": PhotoMode.I.dof = true; PhotoMode.I.focus = F(a[1]); PhotoMode.I.blur = F(a[2]); break;
                case "photoshot": PhotoMode.I.Shoot(a[1]); break;
                case "photoexit": PhotoMode.I.Exit(); break;
                case "fish": Activities.I.DebugFish(int.Parse(a[1])); break;
                case "track": _track = true; _n = 0; _jit = _pen = _maxStep = 0; break;
                case "trackend": _track = false; CaptureDirector.Report.Add($"{{\"name\":\"walk\",\"frames\":{_n},\"jitter\":{_jit / Mathf.Max(1, _n):0.00000},\"maxStep\":{_maxStep:0.0000},\"minGap\":{_pen:0.000}}}"); break;
                case "audio": CaptureDirector.Report.Add("{\"name\":\"audio\",\"mix\":\"" + GameAudio.I.Report() + "\"}"); break;
                case "weather": WeatherSystem.I.Set((WeatherKind)System.Enum.Parse(typeof(WeatherKind), a[1]), F(a[2])); break;
                case "fires": { string r = ""; foreach (var x in FireSource.All) r += x.label + (x.sheltered ? "(遮)" : "") + "=" + (x.Lit ? "亮" : "滅") + " "; var ws = WeatherSystem.I; CaptureDirector.Report.Add($"{{\"name\":\"fires\",\"rain\":{ws.localRain:0.00},\"curtain\":{ws.curtain:0.00},\"wet\":{ws.wetness:0.00},\"bow\":{ws.rainbow:0.00},\"list\":\"{r}\"}}"); break; }
                case "mark": CaptureDirector.Report.Add($"{{\"name\":\"mark\",\"what\":\"{a[1]}\",\"t\":{Time.time:0.00},\"vram\":{UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576}}}"); break;
                // 重新註冊其中一盞，讓它排到天體光清單的最後面
                case "swap": { var m = (a[1] == "sun" ? SkyDriver.I.sun : SkyDriver.I.moon).gameObject; m.SetActive(false); m.SetActive(true); break; }
                case "flick": StartCoroutine(Flick(a[1], F(a[2]))); break;
                case "cap": QualitySettings.vSyncCount = a[1] == "v" ? 1 : 0; Application.targetFrameRate = a[1] == "v" ? -1 : int.Parse(a[1]); break;
                case "skychain": StartCoroutine(SkyChain(F(a[1]))); break;
                case "skyprobe": StartCoroutine(SkyProbe(F(a[1]))); break;
                case "count": CaptureDirector.Report.Add($"{{\"name\":\"count\",\"birds\":{BirdSystem.I.Count},\"shadowFires\":{FireShadows.Active},\"fish\":{Activities.I.fish}}}"); break;
                case "tour": _tour = StartCoroutine(Tour()); break;
                case "tourend": if (_tour != null) StopCoroutine(_tour); _tour = null; p.AutoMove = Vector2.zero; break;
            }
        }

        /// 沿甲板走一圈，量測本地座標每格的抖動與是否穿過障礙
        /// 非同步讀回天空反射貼圖（不打亂 GPU 時序），記錄每次更新的亮度，並各存一張偏亮與偏暗的樣本
        IEnumerator SkyProbe(float sec)
        {
            float t0 = Time.time; float last = -1, lo = 1e9f, hi = -1; int bad = 0, n = 0; string dir = "."; var ar = System.Environment.GetCommandLineArgs(); for (int i = 0; i < ar.Length - 1; i++) if (ar[i] == "-orOut") dir = ar[i + 1];
            var log = new System.Text.StringBuilder("time,frame,sum\n"); var cpu = new System.Text.StringBuilder(SkyState(true) + "\n");
            while (Time.time - t0 < sec)
            {
                yield return new WaitForEndOfFrame(); cpu.Append(SkyState(false)).Append('\n'); var t = Shader.GetGlobalTexture("_SkyTexture"); if (t == null) continue; float tm = Time.time; int fr = Time.frameCount, w = t.width >> 2;
                UnityEngine.Rendering.AsyncGPUReadback.Request(t, 2, 0, w, 0, w, 0, 6, TextureFormat.RGBAHalf, r =>
                {
                    if (r.hasError) return; float sum = 0; var px = new Color[w * w * 6]; for (int k = 0; k < 6; k++) { var d = r.GetData<Unity.Mathematics.half4>(k); for (int i = 0; i < d.Length; i++) { sum += d[i].y; px[k * w * w + i] = new Color(Mathf.Pow(d[i].x * 2, .45f), Mathf.Pow(d[i].y * 2, .45f), Mathf.Pow(d[i].z * 2, .45f)); } }
                    sum /= w * w * 6; if (Mathf.Abs(sum - last) < 1e-7f) return; last = sum; n++; log.Append($"{tm:0.00},{fr},{sum:0.00000}\n"); bool save = false; string nm = ""; if (sum < lo * .9f) { lo = sum; save = true; nm = "sky_lo"; } if (sum > hi * 1.1f && lo < 1e8f && n > 1) { hi = sum; if (!save) { save = true; nm = "sky_hi"; } }
                    if (save) { var bb = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(dir, nm + ".bin"))); for (int k = 0; k < 6; k++) { var d = r.GetData<Unity.Mathematics.half4>(k); for (int i = 0; i < d.Length; i++) { bb.Write((float)d[i].x); bb.Write((float)d[i].y); bb.Write((float)d[i].z); bb.Write((float)d[i].w); } } bb.Dispose(); var tx = new Texture2D(w, w * 6, TextureFormat.RGB24, false); tx.SetPixels(px); System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, nm + ".png"), tx.EncodeToPNG()); Destroy(tx); }
                });
            }
            yield return new WaitForSeconds(.3f); System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "sky.log"), log.ToString()); System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "skycpu.csv"), cpu.ToString()); Debug.Log("[SkyProbe] updates " + n);
        }
        /// 同一格同時讀回天空反射鏈上的每一站，用來找出哪一站拿到舊資料
        IEnumerator SkyChain(float sec)
        {
            const System.Reflection.BindingFlags B = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            object G(object o, string n) { if (o == null) return null; for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, B); if (f != null) return f.GetValue(o); var p = t.GetProperty(n, B); if (p != null) return p.GetValue(o); } return null; }
            string dir = "."; var ar = System.Environment.GetCommandLineArgs(); for (int i = 0; i < ar.Length - 1; i++) if (ar[i] == "-orOut") dir = ar[i + 1];
            var rows = new System.Collections.Generic.SortedDictionary<int, string[]>(); float t0 = Time.time; const int C = 7;
            void Tex(int fr, int col, Texture t, int mip, int depth) { if (t == null) return; int w = Mathf.Max(1, t.width >> mip), h = Mathf.Max(1, t.height >> mip); UnityEngine.Rendering.AsyncGPUReadback.Request(t, mip, 0, w, 0, h, 0, depth, TextureFormat.RGBAHalf, r => { if (r.hasError) { rows[fr][col] = "err"; return; } double q = 0; int n = 0; for (int k = 0; k < r.layerCount; k++) { var d = r.GetData<Unity.Mathematics.half4>(k); for (int i = 0; i < d.Length; i++) { q += d[i].y; n++; } } rows[fr][col] = (q / n).ToString("0.00000"); }); }
            while (Time.time - t0 < sec)
            {
                yield return new WaitForEndOfFrame(); int fr = Time.frameCount; var row = new string[C]; rows[fr] = row;
                var hd = UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(Camera.main); object lit = G(hd, "lightingSky"), rd = G(lit, "skyRenderer"), sm = G(UnityEngine.Rendering.RenderPipelineManager.currentPipeline, "skyManager"), pd = G(rd, "m_PrecomputedData");
                object arr = G(sm, "m_CachedSkyContexts"); object rc = null; try { rc = G(arr.GetType().GetProperty("Item", B).GetMethod.Invoke(arr, new object[] { (int)G(lit, "cachedSkyRenderingContextId") }), "renderingContext"); } catch (System.Exception e) { row[6] = e.GetType().Name; }
                var st = Shader.GetGlobalTexture("_SkyTexture"); row[0] = st ? st.GetHashCode().ToString() : "-"; Tex(fr, 1, st, 2, 6);
                var cube = (G(rc, "skyboxCubemapRT") as UnityEngine.Rendering.RTHandle)?.rt; Tex(fr, 2, cube, 2, 6); var lut = (G(pd, "m_SkyViewLut") as UnityEngine.Rendering.RTHandle)?.rt; Tex(fr, 3, lut, 0, 1); row[4] = lut ? lut.GetHashCode().ToString() : "-";
                if (G(rd, "m_CelestialBodyBuffer") is GraphicsBuffer gb) UnityEngine.Rendering.AsyncGPUReadback.Request(gb, r => { var d = r.GetData<float>(); rows[fr][5] = d[0].ToString("0.0") + "/" + d[1].ToString("0.0") + "/" + d[2].ToString("0.0"); });
            }
            yield return new WaitForSeconds(.4f); var sb = new System.Text.StringBuilder("frame,tex,sky,cube,lut,lutid,body,err\n"); foreach (var k in rows) sb.Append(k.Key).Append(',').Append(string.Join(",", k.Value)).Append('\n'); System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "chain.csv"), sb.ToString());
        }

        /// 讀 HDRP 內部每格實際使用的天空狀態，只供測試計畫使用
        static string SkyState(bool head)
        {
            if (head) return "frame,camframe,same,ctx,ctxhash,renderer,count,bodies,c0,f0,c1,f1,exposure,lights,pre,lastfn,sunI,sunEn,ev";
            const System.Reflection.BindingFlags B = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            object G(object o, string n) { if (o == null) return null; for (var t = o as System.Type ?? o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, B); if (f != null) return f.GetValue(o is System.Type ? null : o); var p = t.GetProperty(n, B); if (p != null) return p.GetValue(o is System.Type ? null : o); } return "?"; }
            var hd = UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(Camera.main); object vis = G(hd, "visualSky"), lit = G(hd, "lightingSky"), rd = G(lit, "skyRenderer"), sm = G(UnityEngine.Rendering.RenderPipelineManager.currentPipeline, "skyManager"); int id = (int)G(lit, "cachedSkyRenderingContextId");
            object arr = G(sm, "m_CachedSkyContexts"); object ch = "?"; try { var it = arr.GetType().GetProperty("Item", B).GetMethod.Invoke(arr, new object[] { id }); ch = G(it, "hash"); } catch (System.Exception) { }
            var data = G(rd, "m_CelestialBodyData") as System.Array; string cb = ""; for (int i = 0; i < 2; i++) { var d = data?.GetValue(i); cb += G(d, "color") is Vector3 v ? v.y.ToString("0.000") + "," : "?,"; cb += G(d, "forward") is Vector3 w ? w.y.ToString("0.0000") + "," : "?,"; }
            object pd = G(rd, "m_PrecomputedData"); var sun = SkyDriver.I.sun;
            return $"{Time.frameCount},{G(rd, "m_DataFrameUpdate")},{(ReferenceEquals(vis, lit) ? 1 : 0)},{id},{ch},{rd?.GetHashCode()},{G(rd, "m_CelestialLightCount")},{G(rd, "m_CelestialBodyCount")},{cb}{G(rd, "m_CelestialLightExposure")},{G(pd, "m_LastLightsHash")},{G(rd, "m_LastPrecomputationParamHash")},{pd?.GetHashCode()},{sun.intensity:0.000},{sun.enabled},{SkyDriver.I.EV:0.00}";
        }

        /// 逐格記錄畫面縮圖到 GPU 圖集，結束才一次讀回，不會讓 GPU 停頓；用來抓單一畫格的閃爍
        IEnumerator Flick(string name, float sec)
        {
            const int W = 16, H = 8, N = 128; var big = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var mid = new RenderTexture(256, 128, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = false };
            var atlas = new RenderTexture(W * N, H * N, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); big.Create(); mid.Create(); atlas.Create(); var dt = new System.Collections.Generic.List<float>(); float t0 = Time.realtimeSinceStartup; int n = 0, f0 = Time.frameCount, air = 0, airN = -1;
            while (Time.realtimeSinceStartup - t0 < sec && n < N * N)
            {
                yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshotIntoRenderTexture(big); Graphics.Blit(big, mid); mid.GenerateMips(); Graphics.CopyTexture(mid, 0, 4, 0, 0, W, H, atlas, 0, 0, n % N * W, n / N * H); n++; dt.Add(Time.unscaledDeltaTime); int ah = SkyDriver.I.AirHash; if (ah != air) { airN++; air = ah; }
            }
            var tex = new Texture2D(W * N, H * N, TextureFormat.RGBA32, false); var o = RenderTexture.active; RenderTexture.active = atlas; tex.ReadPixels(new Rect(0, 0, W * N, H * N), 0, 0); RenderTexture.active = o; var px = tex.GetPixels32(); var sum = new float[n]; var rows = new float[n, H];
            for (int k = 0; k < n; k++) for (int y = 0; y < H; y++) { float l = 0; int gy = k / N * H + y; for (int x = 0; x < W; x++) { var c = px[gy * W * N + k % N * W + x]; l += (c.r * .2126f + c.g * .7152f + c.b * .0722f) / 255f; } rows[k, y] = l / W; sum[k] += l / W / H; }
            int hop = 0; float worst = 0; for (int k = 1; k < n; k++) { float d = Mathf.Abs(sum[k] - sum[k - 1]) / Mathf.Max(.02f, sum[k - 1]); worst = Mathf.Max(worst, d); if (d > .06f) hop++; }
            var so = (float[])sum.Clone(); System.Array.Sort(so); float med = so[n / 2]; int dark = 0; foreach (var v in sum) if (v < med * .93f) dark++;
            var sb = new System.Text.StringBuilder("k,dt,mean,r0,r1,r2,r3,r4,r5,r6,r7\n"); for (int k = 0; k < n; k++) { sb.Append(f0 + k).Append(',').Append((dt[k] * 1000).ToString("0.0")).Append(',').Append(sum[k].ToString("0.0000")); for (int y = 0; y < H; y++) sb.Append(',').Append(rows[k, y].ToString("0.000")); sb.Append('\n'); }
            string dir = "."; var ar = System.Environment.GetCommandLineArgs(); for (int i = 0; i < ar.Length - 1; i++) if (ar[i] == "-orOut") dir = ar[i + 1]; System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "flick_" + name + ".csv"), sb.ToString());
            CaptureDirector.Report.Add($"{{\"name\":\"flick\",\"at\":\"{name}\",\"frames\":{n},\"fps\":{n / (Time.realtimeSinceStartup - t0):0.0},\"median\":{med:0.0000},\"dark\":{dark},\"hops\":{hop},\"worst\":{worst:0.000},\"airChanges\":{airN}}}"); Destroy(tex); big.Release(); mid.Release(); atlas.Release();
        }
        Coroutine _tour;
        IEnumerator Tour()
        {
            var p = PlayerController.I; Vector2[] pts = { new(-.6f, 2.2f), new(1.0f, 2.2f), new(1.0f, 1.5f), new(.55f, .6f), new(.55f, -.9f), new(1.2f, -1.5f), new(.55f, -.9f), new(.55f, .7f), new(-.3f, .7f), new(-.9f, .3f), new(-1.2f, -1.4f), new(-1.2f, -2.3f), new(-1.2f, -1.4f), new(-.9f, .3f), new(.55f, .7f), new(1.0f, 1.5f), new(1.0f, 2.2f), new(-.6f, 2.2f), new(-1.9f, 2.2f), new(-.6f, 2.4f) };
            foreach (var q in pts) { float t = 0; while (t < 6) { t += Time.deltaTime; var d = q - new Vector2(p.Local.x, p.Local.z); if (d.magnitude < .22f) break; float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; p.Look(Mathf.LerpAngle(p.Yaw, yaw, 1 - Mathf.Exp(-Time.deltaTime * 6)), 6); float r = (yaw - p.Yaw) * Mathf.Deg2Rad; p.AutoMove = new Vector2(Mathf.Sin(r), Mathf.Cos(r)); yield return null; } if (t >= 6) CaptureDirector.Report.Add($"{{\"name\":\"tour_stuck\",\"at\":\"{q}\",\"pos\":\"{p.Local}\"}}"); }
            p.AutoMove = Vector2.zero; CaptureDirector.Report.Add("{\"name\":\"tour_done\"}");
        }

        void LateUpdate()
        {
            if (!_track || PlayerController.I == null) return; var p = PlayerController.I; var l = p.Local; var d = l - _prevLocal; if (_n > 1) { _jit += (d - _prevD).magnitude; _maxStep = Mathf.Max(_maxStep, d.magnitude); } _prevD = d; _prevLocal = l; float g = (p.OnRoof ? p.roof : p.deck).Distance(new Vector2(l.x, l.z)); _pen = _n == 0 ? g : Mathf.Min(_pen, g); _n++;
        }
    }
}
