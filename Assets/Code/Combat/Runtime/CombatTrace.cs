using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Kocp.Health;
using UnityEngine;

namespace Kocp.Combat
{
    [Serializable]
    public class CombatTraceEvent
    {
        public int schema = 1, frame, pellet = -1;
        public long sequence, shot;
        public string session, kind;
        public double time, realtime;
    }

    [Serializable]
    public sealed class TraceVitals
    {
        public float health, maxHealth, armor, maxArmor, temporaryArmor, pendingDamage;
        public int armorGrade;
        public float regenerationWait, deferralRemaining, burning, bleeding, poison, concussion, revealed;
        public TraceVitals(HealthSnapshot s)
        {
            health = s.Health; maxHealth = s.MaximumHealth; armor = s.Armor; maxArmor = s.MaximumArmor;
            temporaryArmor = s.TemporaryArmor; pendingDamage = s.PendingDamage; armorGrade = s.ArmorGrade;
            regenerationWait = s.RegenerationWait; deferralRemaining = s.DeferralRemaining;
            burning = s.Statuses.Burning; bleeding = s.Statuses.Bleeding; poison = s.Statuses.Poison;
            concussion = s.Statuses.Concussion; revealed = s.Statuses.Revealed;
        }
    }

    [Serializable]
    public sealed class TraceActor
    {
        public int instance, stableId, life, team;
        public string name;
        public Vector3 position;
        public TraceActor(DamageableTarget target)
        {
            instance = target.GetInstanceID(); stableId = target.StableId; life = target.DiagnosticLife;
            name = target.name; position = target.transform.position;
            team = target.GetComponentInParent<ICombatAffiliation>()?.Team ?? -1;
        }
    }

    [Serializable]
    public sealed class CombatHealthTrace : CombatTraceEvent
    {
        public TraceActor target;
        public TraceVitals before, after;
        public string zone, damageKind, reason;
        public float incoming, healthDamage, healthLost, armorDamage, temporaryArmorDamage, deferredDamage;
        public float restoredHealth, restoredArmor;
        public int penetration, sourceId, periodicKinds;
        public bool killed, armorBroken, beforeAvailable, afterAvailable;
    }

    // Diagnostics only: no gameplay decisions, random calls, or second health store.
    public static class CombatTrace
    {
        [Serializable] sealed class SessionEvent : CombatTraceEvent
        { public string utc, unity, scene, reason; public long events; }
        static StreamWriter writer;
        static long sequence, nextShot, bytes;
        static readonly HashSet<(int, int)> actors = new HashSet<(int, int)>();
        public static bool Enabled => writer != null;
        public static string FilePath { get; private set; }
        public static string Session { get; private set; }
        public static long CurrentShot { get; private set; }
        public static int CurrentPellet { get; set; } = -1;
        public static string DirectoryPath => Application.isEditor
            ? Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/CombatTrace"))
            : Path.Combine(Application.persistentDataPath, "CombatTrace");
        public const long MaximumBytes = 256L * 1024 * 1024;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Stop(); FilePath = null; CurrentShot = 0; CurrentPellet = -1; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            Start();
            var host = new GameObject("Combat trace recorder");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<CombatTraceRecorder>();
        }

        public static bool Start(string directory = null)
        {
            Stop();
            try
            {
                directory = directory ?? DirectoryPath;
                Directory.CreateDirectory(directory);
                Session = Guid.NewGuid().ToString("N");
                FilePath = Path.Combine(directory, "combat-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" + Session.Substring(0, 8) + ".jsonl");
                writer = new StreamWriter(new FileStream(FilePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false), 65536);
                sequence = nextShot = bytes = CurrentShot = 0; CurrentPellet = -1; actors.Clear();
                Write(new SessionEvent { kind = "session_start", utc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
                    scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path });
                Flush();
                Debug.Log("[CombatTrace] Recording: " + FilePath);
                return Enabled;
            }
            catch (Exception e) { Fail(e); return false; }
        }

        public static void Stop(string reason = "stopped")
        {
            if (!Enabled) return;
            Write(new SessionEvent { kind = "session_end", reason = reason, events = sequence });
            var previous = writer; writer = null;
            try { previous?.Dispose(); } catch (Exception e) { Debug.LogWarning("[CombatTrace] Close failed: " + e.Message); }
            CurrentShot = 0; CurrentPellet = -1; actors.Clear();
        }

        public readonly struct Scope : IDisposable
        {
            readonly long previous;
            readonly int pellet;
            internal Scope(long shot) { previous = CurrentShot; pellet = CurrentPellet; CurrentShot = shot; CurrentPellet = -1; }
            public void Dispose() { CurrentShot = previous; CurrentPellet = pellet; }
        }
        public static Scope BeginShot() => new Scope(Enabled ? ++nextShot : 0);
        public static Scope UseShot(long shot) => new Scope(shot);
        public static void Observe(DamageableTarget target)
        {
            if (!Enabled || !target) return;
            var key = (target.GetInstanceID(), target.DiagnosticLife);
            if (actors.Add(key)) Write(new CombatHealthTrace { kind = "target_state", target = new TraceActor(target), after = new TraceVitals(target.Vitals) });
        }
        public static void Write(CombatTraceEvent entry)
        {
            if (!Enabled) return;
            try
            {
                entry.session = Session; entry.sequence = ++sequence; entry.shot = CurrentShot; entry.pellet = CurrentPellet;
                entry.frame = Time.frameCount; entry.time = Time.timeAsDouble; entry.realtime = Time.realtimeSinceStartupAsDouble;
                if (entry is CombatHealthTrace health) { health.beforeAvailable = health.before != null; health.afterAvailable = health.after != null; }
                string json = JsonUtility.ToJson(entry);
                writer.WriteLine(json); bytes += Encoding.UTF8.GetByteCount(json) + 2;
                if (bytes >= MaximumBytes && entry.kind != "session_end")
                { Stop("size_limit"); Debug.LogWarning("[CombatTrace] Reached 256 MiB; recording stopped. Start another session from Tools/KOCP/Combat Trace."); }
            }
            catch (Exception e) { Fail(e); }
        }
        public static void Flush()
        { try { writer?.Flush(); } catch (Exception e) { Fail(e); } }
        static void Fail(Exception e)
        {
            var previous = writer; writer = null;
            try { previous?.Dispose(); } catch { /* Diagnostics must never interrupt combat. */ }
            Debug.LogWarning("[CombatTrace] Recording disabled: " + e.Message);
        }
    }
}
