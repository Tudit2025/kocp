using UnityEngine;

namespace Kocp.Combat
{
    public sealed class CombatTraceRecorder : MonoBehaviour
    {
        float nextFlush;
        void Update()
        {
            if (Time.unscaledTime < nextFlush) return;
            nextFlush = Time.unscaledTime + 1;
            CombatTrace.Flush();
        }
        void OnApplicationPause(bool paused) { if (paused) CombatTrace.Flush(); }
        void OnApplicationQuit() => CombatTrace.Stop("quit");
        void OnDestroy() => CombatTrace.Stop("recorder_destroyed");
    }
}
