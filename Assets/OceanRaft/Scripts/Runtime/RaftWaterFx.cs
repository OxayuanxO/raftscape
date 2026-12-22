using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft
{
    /// 驅動木筏邊緣泡沫，以及提供給木板材質的全域潮濕參數。
    [DefaultExecutionOrder(-90)]
    public class RaftWaterFx : MonoBehaviour
    {
        public WaterDecal decal; public Texture3D skyVis; public Vector3 skyMin, skySize = Vector3.one;
        MaterialPropertyBlock _mpb; float _slap, _phase; Vector2 _side;
        static readonly int Slap = Shader.PropertyToID("_Slap"), Side = Shader.PropertyToID("_Side"), Phase = Shader.PropertyToID("_Phase");
        static readonly int Wet = Shader.PropertyToID("_RaftWet"), W2L = Shader.PropertyToID("_RaftWorldToLocal"), SkyT = Shader.PropertyToID("_RaftSkyVis"), SkyM = Shader.PropertyToID("_RaftSkyMin"), SkyI = Shader.PropertyToID("_RaftSkyInv");
        float _open = 1;

        void Awake() => _mpb = new MaterialPropertyBlock();
        void Start() { decal.enabled = false; decal.enabled = true; } // 重新註冊：快速進入播放模式時 HDRP 會清掉清單

        void LateUpdate()
        {
            var b = RaftBuoyancy.I; var w = WeatherSystem.I; if (b == null || w == null) return; float dt = Time.deltaTime;
            float motion = Mathf.Abs(b.HeaveVelocity) * 1.4f + b.AngularVelocity.magnitude * 4f;
            _slap = Smooth.To(_slap, Mathf.Clamp(.16f + motion + w.state.foam * .45f, 0, 1.4f), .35f, dt); _phase += dt * (.6f + motion);
            var dir = new Vector2(-SkyDriver.WindDir.x, -SkyDriver.WindDir.z) + new Vector2(-b.AngularVelocity.z, b.AngularVelocity.x) * 6f; // 迎風面與下沉側較多
            _side = Vector2.Lerp(dir.normalized, _side, Mathf.Exp(-dt * 1.5f));
            _mpb.SetFloat(Slap, _slap); _mpb.SetFloat(Phase, _phase); _mpb.SetVector(Side, _side); decal.SetPropertyBlock(_mpb);
            Shader.SetGlobalVector(Wet, new Vector4(w.wetness, w.localRain, Time.time, 1f));
            Shader.SetGlobalMatrix(W2L, transform.worldToLocalMatrix);
            // 門窗關上時，室內能照到的天光跟著變少，只剩木板縫隙
            float o = .10f; foreach (var a in Interactable.All) if (a.on) { if (a.kind == ActKind.Door) o += .44f; else if (a.kind == ActKind.Window) o += .23f; } _open = Mathf.MoveTowards(_open, o, dt * .9f);
            if (skyVis) { Shader.SetGlobalTexture(SkyT, skyVis); Shader.SetGlobalVector(SkyM, new Vector4(skyMin.x, skyMin.y, skyMin.z, 1)); Shader.SetGlobalVector(SkyI, new Vector4(1 / skySize.x, 1 / skySize.y, 1 / skySize.z, _open)); }
        }
    }
}
