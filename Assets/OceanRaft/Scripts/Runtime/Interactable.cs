using System.Collections.Generic;
using UnityEngine;

namespace OceanRaft
{
    public enum ActKind { Door, Window, Fire, Seat, Bed, Hammock, Telescope, Chest, Sail, Fishing, Grill, WaterBarrel, Planter, LadderUp, LadderDown, RoofSeat }
    public enum Zone { Any, Deck, Cabin, Roof }

    /// 可互動物件的資料與開合動畫。行為由 PlayerController 統一處理。
    public class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new();
        public ActKind kind; public string label = ""; public Zone zone; public Vector3 center; public float radius = .22f, reach = 2.1f;
        public Transform part; public Vector3 closedEuler, openEuler; public bool on; public float speed = 1.4f; // 可動部件
        public Vector3 viewPos; public Vector2 viewAngles;  // 坐、躺、觀看時的鏡頭（木筏本地）
        public FireSource fire; public ClothSheet cloth; public Renderer[] glow;
        public float Amount { get; private set; }
        public float state; // 依用途：水量、成熟度、熟度
        float _vel;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        void Start() { Amount = on ? 1 : 0; Pose(); }

        public Vector3 WorldCenter => transform.TransformPoint(center);

        void Update()
        {
            if (part == null) return; float tgt = on ? 1 : 0; if (Mathf.Abs(tgt - Amount) < 1e-4f && Mathf.Abs(_vel) < 1e-4f) return;
            Amount = Mathf.SmoothDamp(Amount, tgt, ref _vel, .55f / speed); Pose();
        }
        void Pose() { if (part != null) part.localRotation = Quaternion.Euler(Vector3.LerpUnclamped(closedEuler, openEuler, Amount)); }
    }
}
