using UnityEngine;

namespace OceanRaft
{
    /// 燈籠以真實單擺模擬：掛點隨木筏移動，加上風力，光源與影子一起擺動。
    [DefaultExecutionOrder(-70)]
    public class LanternSwing : MonoBehaviour
    {
        public float length = .32f, maxAngle = 50f, windArea = 1f, damping = .55f;
        Vector3 _p, _v; bool _init; float _twist, _tv; Quaternion _rest;

        void Awake() => _rest = transform.localRotation;

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f); if (dt <= 0) return; var hook = transform.position; var par = transform.parent; Vector3 up = par ? par.up : Vector3.up;
            if (!_init || (_p - hook).sqrMagnitude > 4) { _init = true; _p = hook + Vector3.down * length; _v = Vector3.zero; }
            var w = WeatherSystem.I; float wind = w ? w.WindMps : 0; float t = Time.time; float s = transform.position.x * 3.1f;
            var gusty = SkyDriver.WindDir * (wind * wind * .0125f * (.6f + .8f * (Smooth.Noise(t * .9f, s) * .5f + .5f))) + Vector3.Cross(Vector3.up, SkyDriver.WindDir) * (wind * .16f * Smooth.Noise(t * 1.3f, s + 5));
            const int sub = 4; float d = dt / sub;
            for (int i = 0; i < sub; i++)
            {
                _v += (Vector3.down * 9.81f + gusty * windArea) * d; _v *= Mathf.Exp(-damping * d); var np = _p + _v * d; var dir = np - hook; float ang = Vector3.Angle(-up, dir);
                if (ang > maxAngle) dir = Vector3.Slerp(-up, dir.normalized, maxAngle / ang); np = hook + dir.normalized * length; _v = (np - _p) / d; _p = np;
            }
            var axis = (hook - _p).normalized; var baseRot = (par ? par.rotation : Quaternion.identity) * _rest; _tv += (-_twist * 6f - _tv * .8f + Smooth.Noise(t * .7f, s + 9) * wind * 1.6f) * dt; _twist += _tv * dt;
            transform.rotation = Quaternion.AngleAxis(_twist, axis) * Quaternion.FromToRotation(baseRot * Vector3.up, axis) * baseRot;
        }
    }
}
