using Kocp.Combat;
using UnityEditor;
using UnityEngine;

namespace Kocp.EditorTools
{
    [InitializeOnLoad]
    public static class CombatTraceMenu
    {
        static CombatTraceMenu()
        {
            EditorApplication.playModeStateChanged += state =>
            { if (state == PlayModeStateChange.ExitingPlayMode) CombatTrace.Stop("play_mode_exit"); };
            AssemblyReloadEvents.beforeAssemblyReload += () => CombatTrace.Stop("assembly_reload");
        }
        [MenuItem("Tools/KOCP/Combat Trace/Start New Recording")]
        static void Start() { if (Application.isPlaying) CombatTrace.Start(); else Debug.Log("[CombatTrace] Recording starts automatically in Play mode."); }
        [MenuItem("Tools/KOCP/Combat Trace/Stop Recording")]
        static void Stop() => CombatTrace.Stop("manual");
        [MenuItem("Tools/KOCP/Combat Trace/Open Log Folder")]
        static void Open()
        {
            CombatTrace.Flush();
            System.IO.Directory.CreateDirectory(CombatTrace.DirectoryPath);
            EditorUtility.RevealInFinder(CombatTrace.FilePath ?? CombatTrace.DirectoryPath);
        }
    }
}
