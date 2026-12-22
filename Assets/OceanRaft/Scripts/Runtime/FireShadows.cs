using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace OceanRaft
{
    /// 同時投射陰影的火光最多 4 盞。手提燈籠點亮時，由離玩家最遠的一支火把讓出名額。
    public class FireShadows : MonoBehaviour
    {
        public const int Max = 4; public Camera cam; readonly List<FireSource> _c = new(); float _t; public static int Active { get; private set; }
        void Update()
        {
            if ((_t -= Time.unscaledDeltaTime) > 0) return; _t = .35f; _c.Clear(); foreach (var f in FireSource.All) if (f.castShadow && f.Amount > .01f) _c.Add(f); var p = cam.transform.position;
            _c.Sort((a, b) => Key(a, p).CompareTo(Key(b, p))); for (int i = 0; i < _c.Count; i++) { bool off = i >= Max; if (_c[i].ShadowOff == off) continue; _c[i].ShadowOff = off; _c[i].lamp.GetComponent<HDAdditionalLightData>().EnableShadows(!off); } Active = Mathf.Min(Max, _c.Count);
        }
        static float Key(FireSource f, Vector3 p) => f.kind == FireKind.Hand ? -10 : Vector3.Distance(f.lamp.transform.position, p) - (f.ShadowOff ? 0 : 1.2f) + (f.kind == FireKind.Torch ? 2 : 0);
    }
}
