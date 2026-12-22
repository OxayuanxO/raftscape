using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft
{
    /// 攝影模式：隱藏介面、自由鏡頭、視野、景深、曝光，存成 PNG。
    [DefaultExecutionOrder(120)]
    public class PhotoMode : MonoBehaviour
    {
        public static PhotoMode I { get; private set; }
        public Camera cam; public Volume volume;
        public bool On { get; private set; }
        public bool CursorFree { get; private set; } = true;
        public bool HideUi { get; private set; }
        public float fov = 50, roll, exposure, focus = 6, blur = .5f; public bool dof, frozen;
        public string LastFile { get; private set; } = "";
        DepthOfField _dof; float _yaw, _pitch; Vector3 _pos, _vel; bool _busy, _leave; float _timeScale = 1;

        void Awake() { I = this; volume.profile.TryGet(out _dof); }

        public void Enter()
        {
            if (On || PlayerController.I == null || PlayerController.I.mode == PlayerController.Mode.Move) return; On = true; CursorFree = true; HideUi = false; PlayerController.I.EnterPhoto(); _pos = cam.transform.position; var e = cam.transform.eulerAngles; _yaw = e.y; _pitch = Mathf.DeltaAngle(0, e.x); roll = 0; fov = GameSettings.Fov; _leave = false; exposure = 0; dof = false; frozen = false; _vel = Vector3.zero;
        }
        public void Exit() { if (!On) return; if (_busy) { _leave = true; return; } On = false; SetFrozen(false); dof = false; ApplyDof(); if (SkyDriver.I) SkyDriver.I.exposureOffset = -GameSettings.Brightness; PlayerController.I.ExitPhoto(); }
        public void SetFrozen(bool f) { frozen = f; Time.timeScale = f ? 0 : 1; }

        void ApplyDof()
        {
            if (_dof == null) return; _dof.focusMode.Override(dof ? DepthOfFieldMode.Manual : DepthOfFieldMode.Off); if (!dof) return; float near = Mathf.Lerp(.75f, .12f, blur), far = Mathf.Lerp(14f, .7f, blur);
            _dof.nearFocusStart.Override(0); _dof.nearFocusEnd.Override(focus * (1 - near * .28f) * .96f); _dof.farFocusStart.Override(focus * 1.10f); _dof.farFocusEnd.Override(focus * (1.10f + far)); _dof.nearMaxBlur = Mathf.Lerp(2, 7, blur); _dof.farMaxBlur = Mathf.Lerp(4, 14, blur);
        }

        void LateUpdate()
        {
            if (!On) return; float dt = Mathf.Min(Time.unscaledDeltaTime, .1f); var kb = Keyboard.current; var ms = Mouse.current; Vector3 mv = Vector3.zero;
            if (kb != null && !PlayerController.Driven)
            {
                if (kb.hKey.wasPressedThisFrame) { HideUi = !HideUi; CursorFree = !HideUi; } if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || HideUi && ms.leftButton.wasPressedThisFrame) Shoot();
                mv = new Vector3((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), (kb.eKey.isPressed ? 1 : 0) - (kb.qKey.isPressed ? 1 : 0), (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0)) * (kb.leftShiftKey.isPressed ? 6f : 1.8f);
                bool look = !CursorFree || ms.rightButton.isPressed; if (look) { var d = ms.delta.ReadValue() * (.075f * GameSettings.MouseSpeed * fov / 62f); _yaw += d.x; _pitch = Mathf.Clamp(_pitch + (GameSettings.InvertY ? d.y : -d.y), -89, 89); }
                if (!CursorFree) fov = Mathf.Clamp(fov - ms.scroll.ReadValue().y * 1.5f, 12, 100);
            }
            var rot = Quaternion.Euler(_pitch, _yaw, 0); _vel = Vector3.Lerp(_vel, rot * new Vector3(mv.x, 0, mv.z) + Vector3.up * mv.y, 1 - Mathf.Exp(-dt * 7)); _pos += _vel * dt;
            // 留在木筏附近，並保持在水面以上
            var flat = new Vector2(_pos.x, _pos.z); if (flat.magnitude > 45) { flat = flat.normalized * 45; _pos.x = flat.x; _pos.z = flat.y; } _pos.y = Mathf.Clamp(_pos.y, RaftBuoyancy.WaterHeight(_pos) + .22f, 32);
            cam.transform.SetPositionAndRotation(_pos, rot * Quaternion.Euler(0, 0, roll)); cam.fieldOfView = fov; if (SkyDriver.I) { SkyDriver.I.exposureOffset = -GameSettings.Brightness - exposure; var l = RaftBuoyancy.I.transform.InverseTransformPoint(_pos); SkyDriver.I.indoor = Mathf.MoveTowards(SkyDriver.I.indoor, PlayerController.InCabin(l) ? 1 : 0, dt / .8f); }
            ApplyDof();
        }

        public void Pose(Vector3 p, float yaw, float pitch) { _pos = p; _yaw = yaw; _pitch = pitch; }
        public void Shoot(string file = null) { if (On && !_busy) StartCoroutine(Save(file)); }

        IEnumerator Save(string file)
        {
            _busy = true; GameUI.I.RootCanvas.enabled = false; yield return null; yield return new WaitForEndOfFrame(); string msg;
            try
            {
                var tex = ScreenCapture.CaptureScreenshotAsTexture(); if (file == null) { string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "OceanRaft"); Directory.CreateDirectory(dir); file = Path.Combine(dir, "OceanRaft_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_ff") + ".png"); }
                File.WriteAllBytes(file, tex.EncodeToPNG()); Destroy(tex); LastFile = file; msg = "已儲存 " + file;
            }
            catch (Exception e) { msg = "無法儲存照片：" + e.Message; }
            GameUI.I.RootCanvas.enabled = true; GameAudio.I?.Play("shutter", cam.transform.position, .5f); GameUI.I.PhotoMessage(msg); _busy = false; if (_leave) Exit();
        }
    }

    public partial class GameUI
    {
        RectTransform _photo; UnityEngine.UI.Text _photoMsg; float _photoMsgT;
        void BuildPhoto()
        {
            _photo = Rect("攝影", _root, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 32), new Vector2(1240, 190)); Img(_photo, Panel, _round).raycastTarget = true; var p = _photo; PhotoMode P() => PhotoMode.I; string[] oo = { "開", "關" };
            Row(p, 32, 20, 560, "視野", 12, 100, () => P() ? P().fov : 50, v => P().fov = v, v => Mathf.RoundToInt(v) + "°"); Row(p, 32, 58, 560, "曝光", -3, 3, () => P() ? P().exposure : 0, v => P().exposure = v, v => v.ToString("+0.0;-0.0;0.0")); Row(p, 32, 96, 560, "傾斜", -45, 45, () => P() ? P().roll : 0, v => P().roll = Mathf.Abs(v) < 1.2f ? 0 : v, v => Mathf.RoundToInt(v) + "°");
            Txt(TL("名", p, 648, 20, 200, 30), "景深", 18, Ink); Choice(p, 798, 18, 170, 34, 6, 2, oo, () => P() && P().dof ? 0 : 1, i => P().dof = i == 0, 17); Txt(TL("名", p, 998, 20, 200, 30), "凍結", 18, Ink); Choice(p, 1058, 18, 150, 34, 6, 2, oo, () => P() && P().frozen ? 0 : 1, i => P().SetFrozen(i == 0), 17);
            Row(p, 648, 58, 560, "對焦距離", -.7f, 2.3f, () => P() ? Mathf.Log10(P().focus) : 1, v => P().focus = Mathf.Pow(10, v), v => { float m = Mathf.Pow(10, v); return m < 10 ? m.ToString("0.0") + " 公尺" : Mathf.RoundToInt(m) + " 公尺"; }); Row(p, 648, 96, 560, "模糊程度", 0, 1, () => P() ? P().blur : .5f, v => P().blur = v, v => Mathf.RoundToInt(v * 100) + "%");
            Rule(p, 32, 136, 1176); Txt(TL("說明", p, 32, 146, 900, 28), "WASD 與 Q E 移動　按住右鍵轉動　Shift 加速　Enter 拍照　H 隱藏介面　P 離開", 16, Mute); Btn(p, 1058, 144, 150, 34, "拍照存檔", () => P().Shoot(), 17); _photo.gameObject.SetActive(false);
            var m = Rect("照片訊息", _root, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -40), new Vector2(1200, 40)); _photoMsg = Txt(m, "", 18, new Color(1, 1, 1, 0), TextAnchor.MiddleCenter);
        }
        public void PhotoMessage(string s) { _photoMsg.text = s; _photoMsgT = 4; }
        void PhotoSync() { bool on = PhotoMode.I != null && PhotoMode.I.On && !PhotoMode.I.HideUi; if (_photo.gameObject.activeSelf != on) { _photo.gameObject.SetActive(on); if (on) Sync(); } _photoMsgT -= .2f; _photoMsg.color = new Color(1, 1, 1, _photoMsgT > 0 && !(PhotoMode.I && PhotoMode.I.HideUi) ? .85f : 0); if (on) Sync(); }
    }
}
