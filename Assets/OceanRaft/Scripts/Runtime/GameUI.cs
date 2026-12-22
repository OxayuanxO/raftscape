using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace OceanRaft
{
    /// 全部介面（繁體中文）。平時不顯示任何東西，只有看向可互動物件時出現小提示。
    public partial class GameUI : MonoBehaviour
    {
        public static GameUI I { get; private set; }
        public Font font, fontBold;

        static readonly Color Ink = new(.95f, .93f, .88f), Mute = new(.95f, .93f, .88f, .58f), Amber = new(1f, .73f, .40f), Panel = new(.035f, .045f, .055f, .86f), Line = new(1, 1, 1, .10f), Fill = new(1, 1, 1, .07f);
        Canvas _canvas; RectTransform _root; CanvasGroup _hint, _toast, _fade, _load; Text _hintText, _hintKey, _toastText, _loadText; Image _loadBar; RectTransform _time, _set, _sleep, _scope; float _toastT, _hintA; Image _dot;
        Sprite _round, _soft, _disc; readonly List<Action> _sync = new(); bool _mute;

        public bool PanelOpen => _time.gameObject.activeSelf || _set.gameObject.activeSelf || _sleep.gameObject.activeSelf;
        public bool Blocking => PanelOpen || !Boot.Done || Sleeping;
        public bool Sleeping { get; private set; }

        void Awake() { I = this; Build(); }

        // ── 基本元件 ─────────────────────────────────────────────
        static Sprite MakeRound(int size, float r, bool soft)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; var px = new Color32[size * size]; float h = size / 2f;
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { float dx = Mathf.Max(0, Mathf.Abs(x + .5f - h) - (h - r)), dy = Mathf.Max(0, Mathf.Abs(y + .5f - h) - (h - r)), d = Mathf.Sqrt(dx * dx + dy * dy); float a = soft ? Mathf.Pow(Mathf.Clamp01(1 - d / r), 1.6f) : Mathf.Clamp01(r - d + .5f); px[y * size + x] = new Color(1, 1, 1, a); }
            t.SetPixels32(px); t.Apply(false, true); float b = Mathf.Min(r + 1, h - .5f); return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static RectTransform Rect(string n, Transform p, Vector2 aMin, Vector2 aMax, Vector2 piv, Vector2 pos, Vector2 size)
        {
            var g = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(p, false); r.anchorMin = aMin; r.anchorMax = aMax; r.pivot = piv; r.anchoredPosition = pos; r.sizeDelta = size; return r;
        }
        static RectTransform TL(string n, Transform p, float x, float y, float w, float h) => Rect(n, p, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));

        Image Img(RectTransform r, Color c, Sprite s = null) { var i = r.gameObject.AddComponent<Image>(); i.color = c; i.sprite = s; if (s != null && s.border != Vector4.zero) i.type = Image.Type.Sliced; i.raycastTarget = false; return i; }
        Text Txt(RectTransform r, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleLeft, bool bold = false)
        {
            var t = r.gameObject.AddComponent<Text>(); t.font = bold ? fontBold : font; t.fontSize = size; t.color = c; t.alignment = a; t.text = s; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }

        (Button b, Text t, Image i) Btn(Transform p, float x, float y, float w, float h, string s, Action click, int size = 19)
        {
            var r = TL("按鈕 " + s, p, x, y, w, h); var i = Img(r, Fill, _round); i.raycastTarget = true; var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = i; var c = b.colors; c.normalColor = Color.white; c.highlightedColor = new Color(2.6f, 2.6f, 2.6f, 1.6f); c.pressedColor = new Color(3.4f, 3.4f, 3.4f, 2f); c.selectedColor = Color.white; c.colorMultiplier = 1; c.fadeDuration = .08f; b.colors = c; var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            var tr = Rect("字", r, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); var t = Txt(tr, s, size, Ink, TextAnchor.MiddleCenter); b.onClick.AddListener(() => { GameAudio.I?.Ui(); click(); Sync(); }); return (b, t, i);
        }

        /// 一排互斥選項，目前選到的以琥珀色標示
        void Choice(Transform p, float x, float y, float w, float h, float gap, int cols, string[] names, Func<int> get, Action<int> set, int size = 18)
        {
            float bw = (w - gap * (cols - 1)) / cols;
            for (int k = 0; k < names.Length; k++) { int i = k; var (b, t, im) = Btn(p, x + (k % cols) * (bw + gap), y + (k / cols) * (h + gap), bw, h, names[k], () => set(i), size); _sync.Add(() => { bool on = get() == i; im.color = on ? new Color(Amber.r, Amber.g, Amber.b, .24f) : Fill; t.color = on ? Amber : Ink; }); }
        }

        Slider Sld(Transform p, float x, float y, float w, float min, float max, Func<float> get, Action<float> set, Texture2D strip = null)
        {
            var r = TL("滑桿", p, x, y, w, 30); var s = r.gameObject.AddComponent<Slider>(); var hit = Img(r, new Color(0, 0, 0, 0)); hit.raycastTarget = true; float th = strip ? 10 : 4;
            var tr = Rect("軌", r, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(0, th)); if (strip) { var ri = tr.gameObject.AddComponent<RawImage>(); ri.texture = strip; ri.raycastTarget = false; } else Img(tr, new Color(1, 1, 1, .16f), _round);
            if (!strip) { var fa = Rect("填", r, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(0, th)); var f = Rect("值", fa, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); Img(f, Amber, _round); s.fillRect = f; }
            var ha = Rect("柄區", r, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, new Vector2(-14, 0)); var hr = Rect("柄", ha, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, new Vector2(16, -14)); var hi = Img(hr, Ink, _disc); hi.type = Image.Type.Simple; hi.preserveAspect = true; hi.raycastTarget = true; s.handleRect = hr; s.targetGraphic = hi; s.minValue = min; s.maxValue = max; var nav = s.navigation; nav.mode = Navigation.Mode.None; s.navigation = nav;
            s.SetValueWithoutNotify(get()); s.onValueChanged.AddListener(v => { if (_mute) return; set(v); Sync(); }); _sync.Add(() => s.SetValueWithoutNotify(get())); return s;
        }

        void Row(Transform p, float x, float y, float w, string name, float min, float max, Func<float> get, Action<float> set, Func<float, string> fmt)
        {
            Txt(TL("名", p, x, y, 200, 30), name, 18, Ink); var v = Txt(TL("數", p, x + w - 80, y, 80, 30), "", 17, Mute, TextAnchor.MiddleRight); Sld(p, x + 150, y, w - 150 - 92, min, max, get, set); _sync.Add(() => v.text = fmt(get()));
        }

        void RowChoice(Transform p, float x, float y, float w, string name, string[] n, Func<int> get, Action<int> set) { Txt(TL("名", p, x, y, 200, 36), name, 18, Ink); Choice(p, x + 150, y, w - 150, 36, 6, n.Length, n, get, set, 17); }
        void Head(Transform p, float x, float y, string s) { Txt(TL("標", p, x, y, 300, 26), s, 15, Amber, TextAnchor.MiddleLeft, true); }
        void Rule(Transform p, float x, float y, float w) => Img(TL("線", p, x, y, w, 1), Line);
        void Sync() { _mute = true; foreach (var a in _sync) a(); _mute = false; }

        // ── 建立 ────────────────────────────────────────────────
        void Build()
        {
            _round = MakeRound(48, 12, false); _soft = MakeRound(128, 63, true); _disc = MakeRound(64, 31, false);
            var cg = new GameObject("Canvas"); cg.transform.SetParent(transform, false); _canvas = cg.AddComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 10; var cs = cg.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 1; cg.AddComponent<GraphicRaycaster>(); _root = (RectTransform)cg.transform;
            var eg = new GameObject("EventSystem"); eg.transform.SetParent(transform, false); eg.AddComponent<EventSystem>().sendNavigationEvents = false; eg.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            var C = new Vector2(.5f, .5f);
            // 望遠鏡遮罩
            _scope = Rect("望遠鏡", _root, C, C, C, Vector2.zero, new Vector2(4200, 2200)); { var ri = _scope.gameObject.AddComponent<RawImage>(); ri.texture = ScopeTex(); ri.raycastTarget = false; } _scope.gameObject.SetActive(false);
            // 準心與互動提示
            var h = Rect("提示", _root, C, C, C, new Vector2(0, -96), new Vector2(600, 60)); _hint = h.gameObject.AddComponent<CanvasGroup>(); _hint.alpha = 0; Img(Rect("影", h, C, C, C, Vector2.zero, new Vector2(520, 110)), new Color(0, 0, 0, .42f), _soft).type = Image.Type.Simple;
            var kr = Rect("鍵", h, C, C, C, Vector2.zero, new Vector2(34, 34)); Img(kr, new Color(1, 1, 1, .16f), _round); _hintKey = Txt(Rect("E", kr, Vector2.zero, Vector2.one, C, Vector2.zero, Vector2.zero), "E", 19, Ink, TextAnchor.MiddleCenter, true); _hintText = Txt(Rect("字", h, C, C, new Vector2(0, .5f), Vector2.zero, new Vector2(500, 40)), "", 22, Ink);
            _dot = Img(Rect("點", _root, C, C, C, Vector2.zero, new Vector2(6, 6)), new Color(1, 1, 1, 0), _disc); _dot.type = Image.Type.Simple;
            // 短訊息
            var to = Rect("訊息", _root, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 96), new Vector2(900, 60)); _toast = to.gameObject.AddComponent<CanvasGroup>(); _toast.alpha = 0; Img(Rect("影", to, C, C, C, Vector2.zero, new Vector2(900, 130)), new Color(0, 0, 0, .5f), _soft).type = Image.Type.Simple; _toastText = Txt(Rect("字", to, Vector2.zero, Vector2.one, C, Vector2.zero, Vector2.zero), "", 22, Ink, TextAnchor.MiddleCenter);
            BuildTime(); BuildSettings(); BuildSleep(); BuildPhoto();
            var f = Rect("黑幕", _root, Vector2.zero, Vector2.one, C, Vector2.zero, Vector2.zero); Img(f, Color.black); _fade = f.gameObject.AddComponent<CanvasGroup>(); _fade.alpha = 0; _fade.blocksRaycasts = false;
            BuildLoading(); GameSettings.Changed += Sync; Sync();
        }
        void OnDestroy() => GameSettings.Changed -= Sync;

        static Texture2D ScopeTex()
        {
            const int W = 512, H = 268; var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; var px = new Color32[W * H]; // 4200x2200 → 中央圓半徑約 490
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { float dx = (x + .5f - W / 2f) / W * 4200, dy = (y + .5f - H / 2f) / H * 2200, d = Mathf.Sqrt(dx * dx + dy * dy); float a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(440, 515, d)) + .35f * Mathf.InverseLerp(300, 470, d); px[y * W + x] = new Color(.004f, .004f, .006f, Mathf.Clamp01(a)); }
            t.SetPixels32(px); t.Apply(false, true); return t;
        }

        static Texture2D DayStrip()
        {
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(.05f, .07f, .16f), 0), new GradientColorKey(new Color(.06f, .09f, .20f), 4.6f / 24), new GradientColorKey(new Color(.95f, .58f, .36f), 6.1f / 24), new GradientColorKey(new Color(.45f, .68f, .88f), 8.2f / 24), new GradientColorKey(new Color(.42f, .67f, .92f), 15.5f / 24), new GradientColorKey(new Color(1f, .55f, .24f), 17.8f / 24), new GradientColorKey(new Color(.30f, .22f, .42f), 18.9f / 24), new GradientColorKey(new Color(.05f, .07f, .16f), 20.2f / 24) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            var t = new Texture2D(240, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; for (int i = 0; i < 240; i++) t.SetPixel(i, 0, g.Evaluate((i + .5f) / 240)); t.Apply(false, true); return t;
        }

        public static string Period(float h) => h < 4.75f ? "深夜" : h < 5.75f ? "破曉" : h < 6.75f ? "日出" : h < 11 ? "上午" : h < 14 ? "正午" : h < 16.5f ? "下午" : h < 18.25f ? "日落" : h < 19.25f ? "暮光" : "夜晚";

        void JumpTo(float h) { var c = GameClock.I; float d = Mathf.Abs(Mathf.DeltaAngle(c.hour * 15, h * 15)) / 15; c.SetHour(h); if (d > .3f) { SkyDriver.I.Apply(true); FireSource.SyncAll(); } }

        void BuildTime()
        {
            _time = TL("時間與天氣", _root, 48, 0, 500, 700); _time.anchorMin = _time.anchorMax = new Vector2(0, .5f); _time.pivot = new Vector2(0, .5f); _time.anchoredPosition = new Vector2(48, 0); Img(_time, Panel, _round).raycastTarget = true; var p = _time; const float X = 32, W = 436; float y = 26;
            var clock = Txt(TL("時刻", p, X, y, 200, 62), "", 54, Ink, TextAnchor.MiddleLeft, true); var per = Txt(TL("時段", p, X + 172, y + 14, 260, 40), "", 22, Amber); y += 76;
            Sld(p, X, y, W, 0, 23.99f, () => GameClock.I ? GameClock.I.hour : 12, v => { GameClock.I.SetHour(v); SkyDriver.I.Apply(true); FireSource.SyncAll(); }, DayStrip()); y += 40;
            float[] hs = { 5.3f, 6.05f, 9, 12.3f, 17.6f, 18.65f, 23.5f }; string[] hn = { "破曉", "日出", "上午", "正午", "日落", "暮光", "深夜" }; for (int i = 0; i < 7; i++) { int k = i; Btn(p, X + i * (W + 6) / 7, y, (W - 36) / 7, 34, hn[i], () => JumpTo(hs[k]), 16); } y += 46;
            Choice(p, X, y, W, 36, 6, 4, new[] { "暫停", "正常", "10 倍", "60 倍" }, () => { var c = GameClock.I; return c == null ? 1 : c.paused ? 0 : c.speed < 5 ? 1 : c.speed < 30 ? 2 : 3; }, i => { var c = GameClock.I; c.paused = i == 0; if (i > 0) c.speed = i == 1 ? 1 : i == 2 ? 10 : 60; }, 17); y += 56;
            Rule(p, X, y, W); y += 18; Head(p, X, y, "天氣"); var st = Txt(TL("狀態", p, X + 120, y, W - 120, 26), "", 15, Mute, TextAnchor.MiddleRight); y += 36;
            Choice(p, X, y, W, 44, 6, 3, WeatherSystem.Names, () => WeatherSystem.I ? (int)WeatherSystem.I.current : 0, i => WeatherSystem.I.Set((WeatherKind)i), 19); y += 106;
            RowChoice(p, X, y, W, "自動變化", new[] { "開", "關" }, () => GameSettings.AutoWeather ? 0 : 1, i => GameSettings.AutoWeather = i == 0); y += 56;
            Rule(p, X, y, W); y += 18; Head(p, X, y, "月相"); var mt = Txt(TL("月", p, X + 120, y, W - 120, 26), "", 15, Mute, TextAnchor.MiddleRight); y += 32;
            Sld(p, X, y, W, 0, 29.4f, () => SkyDriver.I ? Mathf.Repeat(SkyDriver.I.moonPhaseDays + Days(), 29.5f) : 0, v => { SkyDriver.I.moonPhaseDays = v - Days(); SkyDriver.I.Apply(true); }); y += 44;
            Txt(TL("說明", p, X, y, W, 24), "風與浪會用一到兩分鐘慢慢改變　　Tab 關閉", 15, Mute);
            p.sizeDelta = new Vector2(500, y + 48); p.gameObject.SetActive(false);
            _sync.Add(() => { if (!GameClock.I || !SkyDriver.I) return; clock.text = GameClock.I.Label; per.text = Period(GameClock.I.hour); float m = Mathf.Repeat(SkyDriver.I.moonPhaseDays + Days(), 29.5f); mt.text = m < 1.8f || m > 27.7f ? "滿月" : m < 6.4f ? "虧凸月" : m < 8.4f ? "下弦月" : m < 13 ? "殘月" : m < 16.5f ? "新月" : m < 21.1f ? "眉月" : m < 23.1f ? "上弦月" : "盈凸月"; var w = WeatherSystem.I; st.text = w.Transition < 1 ? $"過渡中 {Mathf.RoundToInt(w.Transition * 100)}%" : "風速 " + (w.WindMps).ToString("0") + " 公尺／秒"; });
        }
        static float Days() => GameClock.I ? (GameClock.I.day + GameClock.I.hour / 24f) * .5f : 0;

        void BuildSettings()
        {
            var C = new Vector2(.5f, .5f); _set = Rect("設定", _root, C, C, C, Vector2.zero, new Vector2(1120, 700)); Img(_set, Panel, _round).raycastTarget = true; var p = _set; Txt(TL("題", p, 40, 28, 300, 46), "設定", 34, Ink, TextAnchor.MiddleLeft, true); string pc(float v) => Mathf.RoundToInt(v * 100) + "%"; string[] oo = { "開", "關" };
            float x = 40, w = 496, y = 96; Head(p, x, y, "畫面"); y += 34;
            RowChoice(p, x, y, w, "畫質", new[] { "低", "中", "高", "極致" }, () => QualityManager.Tier, i => QualityManager.Set(i)); y += 48;
            RowChoice(p, x, y, w, "反鋸齒", new[] { "SMAA 清晰", "TAA 柔和" }, () => GameSettings.Taa ? 1 : 0, i => GameSettings.Taa = i == 1); y += 48;
            RowChoice(p, x, y, w, "垂直同步", oo, () => GameSettings.VSync ? 0 : 1, i => GameSettings.VSync = i == 0); y += 48;
            RowChoice(p, x, y, w, "顯示模式", new[] { "全螢幕", "視窗" }, () => GameSettings.Fullscreen ? 0 : 1, i => GameSettings.Fullscreen = i == 0); y += 52;
            Row(p, x, y, w, "視野", 45, 95, () => GameSettings.Fov, v => GameSettings.Fov = v, v => Mathf.RoundToInt(v) + "°"); y += 42;
            Row(p, x, y, w, "亮度", -1.5f, 1.5f, () => GameSettings.Brightness, v => GameSettings.Brightness = v, v => v.ToString("+0.0;-0.0;0.0")); y += 52;
            Head(p, x, y, "舒適度"); y += 34; Row(p, x, y, w, "搖晃強度", 0, 1, () => GameSettings.Sway, v => GameSettings.Sway = v, pc); y += 42;
            RowChoice(p, x, y, w, "閃電閃光", oo, () => GameSettings.Flash ? 0 : 1, i => GameSettings.Flash = i == 0); float y1 = y + 50;
            x = 584; y = 96; Head(p, x, y, "操作"); y += 34; Row(p, x, y, w, "滑鼠靈敏度", .2f, 3, () => GameSettings.MouseSpeed, v => GameSettings.MouseSpeed = v, v => v.ToString("0.0")); y += 42;
            RowChoice(p, x, y, w, "上下反轉", oo, () => GameSettings.InvertY ? 0 : 1, i => GameSettings.InvertY = i == 0); y += 52; Head(p, x, y, "聲音"); y += 34;
            Row(p, x, y, w, "主音量", 0, 1, () => GameSettings.Master, v => GameSettings.Master = v, pc); y += 40; Row(p, x, y, w, "海浪與木筏", 0, 1, () => GameSettings.Sea, v => GameSettings.Sea = v, pc); y += 40; Row(p, x, y, w, "風雨雷", 0, 1, () => GameSettings.Weather, v => GameSettings.Weather = v, pc); y += 40; Row(p, x, y, w, "鳥、火與動作", 0, 1, () => GameSettings.Life, v => GameSettings.Life = v, pc); y += 52;
            Head(p, x, y, "一天的長度"); y += 34; Row(p, x, y, w, "現實時間", 6, 96, () => GameSettings.DayMinutes, v => GameSettings.DayMinutes = Mathf.Round(v / 6) * 6, v => Mathf.RoundToInt(v) + " 分"); y += 50;
            float yb = Mathf.Max(y, y1) + 8; Rule(p, 40, yb, 1040); yb += 18; Txt(TL("鍵", p, 40, yb, 700, 24), "WASD 移動　Shift 快走　C 蹲下　E 互動　F 燈籠　Tab 時間與天氣　P 攝影", 16, Mute); yb += 36;
            Btn(p, 40, yb, 220, 48, "繼續", () => Close(), 20); Btn(p, 860, yb, 220, 48, "離開遊戲", () => { GameSettings.Save(); Application.Quit(); }, 20); p.sizeDelta = new Vector2(1120, yb + 80); p.gameObject.SetActive(false);
        }

        void BuildSleep()
        {
            _sleep = Rect("睡眠", _root, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 120), new Vector2(700, 150)); Img(_sleep, Panel, _round).raycastTarget = true; Txt(TL("題", _sleep, 0, 18, 700, 36), "要睡到什麼時候？", 22, Ink, TextAnchor.MiddleCenter);
            string[] n = { "日出", "日落", "深夜", "先躺著就好" }; float[] h = { 5.72f, 17.35f, 23.6f, -1 }; for (int i = 0; i < 4; i++) { int k = i; Btn(_sleep, 32 + i * 161, 72, 153, 48, n[i], () => { CloseSleep(); if (h[k] >= 0) StartCoroutine(Sleep(h[k])); }, 19); } _sleep.gameObject.SetActive(false);
        }

        public void StartSleep(float h) => StartCoroutine(Sleep(h));
        System.Collections.IEnumerator Sleep(float hour)
        {
            Sleeping = true; for (float t = 0; t < 1.6f; t += Time.deltaTime) { _fade.alpha = Mathf.SmoothStep(0, 1, t / 1.6f); yield return null; } _fade.alpha = 1; var c = GameClock.I; bool pz = c.paused; c.SleepUntil(hour); while (c.Sleeping) yield return null; c.paused = pz; SkyDriver.I.Apply(true); FireSource.SyncAll(); yield return new WaitForSeconds(.8f);
            for (float t = 0; t < 3f; t += Time.deltaTime) { _fade.alpha = 1 - Mathf.SmoothStep(0, 1, t / 3f); yield return null; } _fade.alpha = 0; Sleeping = false;
        }

        void BuildLoading()
        {
            var C = new Vector2(.5f, .5f); var f = Rect("載入", _root, Vector2.zero, Vector2.one, C, Vector2.zero, Vector2.zero); Img(f, new Color(.012f, .016f, .022f)); _load = f.gameObject.AddComponent<CanvasGroup>(); Txt(Rect("名", f, C, C, C, new Vector2(0, 130), new Vector2(900, 110)), "汪洋木筏", 84, Ink, TextAnchor.MiddleCenter, true);
            Txt(Rect("鍵1", f, C, C, C, new Vector2(0, 10), new Vector2(1200, 36)), "WASD 移動　　滑鼠 轉頭　　Shift 快走　　C 蹲下　　E 互動　　F 手提燈籠", 21, Mute, TextAnchor.MiddleCenter); Txt(Rect("鍵2", f, C, C, C, new Vector2(0, -32), new Vector2(1200, 36)), "Tab 時間與天氣　　P 攝影模式　　Esc 設定", 21, Mute, TextAnchor.MiddleCenter);
            var bg = Rect("條", f, C, C, C, new Vector2(0, -170), new Vector2(520, 3)); Img(bg, new Color(1, 1, 1, .14f)); var b = Rect("值", bg, Vector2.zero, new Vector2(0, 1), new Vector2(0, .5f), Vector2.zero, Vector2.zero); _loadBar = Img(b, Amber); _loadText = Txt(Rect("態", f, C, C, C, new Vector2(0, -204), new Vector2(900, 30)), "", 17, Mute, TextAnchor.MiddleCenter);
        }
        public void Loading(float q, string s) { ((RectTransform)_loadBar.transform).anchorMax = new Vector2(Mathf.Clamp01(q), 1); _loadText.text = s; }
        public void LoadingDone() => StartCoroutine(FadeLoad());
        System.Collections.IEnumerator FadeLoad() { for (float t = 0; t < 2.2f; t += Time.unscaledDeltaTime) { _load.alpha = 1 - Mathf.SmoothStep(0, 1, t / 2.2f); yield return null; } _load.gameObject.SetActive(false); }

        // ── 執行 ────────────────────────────────────────────────
        public void Toast(string s) { _toastText.text = s; _toastT = 3.6f; }
        public void OpenSleep() { _sleep.gameObject.SetActive(true); }
        public void CloseSleep() { if (_sleep) _sleep.gameObject.SetActive(false); }
        public void Close() { _time.gameObject.SetActive(false); _set.gameObject.SetActive(false); GameSettings.Save(); }
        public void ToggleTime() { bool on = !_time.gameObject.activeSelf; Close(); _time.gameObject.SetActive(on); Sync(); }
        public void ToggleSettings() { bool on = !_set.gameObject.activeSelf; Close(); _set.gameObject.SetActive(on); Sync(); }
        float _syncT;

        void Update()
        {
            var kb = Keyboard.current; var pl = PlayerController.I; bool photo = PhotoMode.I != null && PhotoMode.I.On, live = Boot.Done && !Sleeping && pl != null && pl.Active;
            if (live && kb != null && !PlayerController.Driven)
            {
                if (kb.escapeKey.wasPressedThisFrame) { if (photo) PhotoMode.I.Exit(); else if (_sleep.gameObject.activeSelf) CloseSleep(); else if (_time.gameObject.activeSelf) Close(); else ToggleSettings(); }
                if (!photo && kb.tabKey.wasPressedThisFrame && !_set.gameObject.activeSelf) ToggleTime(); if (kb.pKey.wasPressedThisFrame && !PanelOpen) { if (photo) PhotoMode.I.Exit(); else PhotoMode.I.Enter(); }
            }
            if (!CaptureDirector.Active) { bool ui = PanelOpen || photo && PhotoMode.I.CursorFree; Cursor.lockState = ui || !Application.isFocused ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = ui; }
            var tgt = live && !PanelOpen && !photo ? pl.Target : null; if (tgt != null) { string s = Activities.I ? Activities.I.Prompt(tgt) : tgt.label; if (_hintText.text != s) { _hintText.text = s; float w = _hintText.preferredWidth; ((RectTransform)_hintKey.transform.parent).anchoredPosition = new Vector2(-w / 2 - 14, 0); ((RectTransform)_hintText.transform).anchoredPosition = new Vector2(-w / 2 + 14, 0); } }
            _hintA = Mathf.MoveTowards(_hintA, tgt != null ? 1 : 0, Time.unscaledDeltaTime * 7); _hint.alpha = _hintA; _dot.color = new Color(1, 1, 1, _hintA * .8f);
            _toastT -= Time.unscaledDeltaTime; _toast.alpha = Mathf.MoveTowards(_toast.alpha, _toastT > 0 && !photo ? 1 : 0, Time.unscaledDeltaTime * 3);
            bool sc = live && pl.mode == PlayerController.Mode.Telescope; if (_scope.gameObject.activeSelf != sc) { _scope.gameObject.SetActive(sc); if (sc) Toast("滾輪調整倍率　E 離開"); }
            if ((_syncT -= Time.unscaledDeltaTime) < 0) { _syncT = .2f; if (_time.gameObject.activeSelf) Sync(); PhotoSync(); }
        }
        public CanvasGroup Fade => _fade; public Canvas RootCanvas => _canvas;
    }
}
