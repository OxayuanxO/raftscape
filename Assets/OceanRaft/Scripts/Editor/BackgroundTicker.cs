using System.Threading;
using UnityEditor;
using UnityEditorInternal;

namespace OceanRaft.EditorTools
{
    /// 自動截圖時即使編輯器視窗沒有焦點也持續推進影格。只在 CaptureDirector 執行期間啟用。
    [InitializeOnLoad]
    public static class BackgroundTicker
    {
        static Timer _timer; static SynchronizationContext _ctx; static int _pending;

        static BackgroundTicker()
        {
            EditorApplication.playModeStateChanged -= OnState; EditorApplication.playModeStateChanged += OnState; EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }

        static void OnState(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode && CaptureDirector.Active) { _ctx = SynchronizationContext.Current; _pending = 0; _timer?.Dispose(); _timer = new Timer(_ => { if (Interlocked.Exchange(ref _pending, 1) == 0) _ctx.Post(static _ => _pending = 0, null); }, null, 200, 4); }
            else if (s == PlayModeStateChange.ExitingPlayMode) { _timer?.Dispose(); _timer = null; EditorApplication.isPaused = false; }
        }

        static bool _inStep;
        static void Tick()
        {
            if (_timer == null || _inStep || !EditorApplication.isPlaying || InternalEditorUtility.isApplicationActive) return;
            _inStep = true; try { EditorApplication.Step(); } finally { _inStep = false; }
        }
    }
}
