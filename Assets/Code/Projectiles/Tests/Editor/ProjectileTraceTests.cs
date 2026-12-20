using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kocp.Combat;
using Kocp.Projectiles.Combat;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kocp.Projectiles.Tests
{
    public sealed class ProjectileTraceTests
    {
        readonly List<Object> cleanup = new List<Object>();
        string directory;
        [SetUp] public void Setup()
        {
            CombatTrace.Stop(); if (!Application.isPlaying) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/CombatTraceTests/" + Guid.NewGuid().ToString("N")));
        }
        void StartTrace() { ProjectileEffectWorld.Ensure(); Assert.That(CombatTrace.Start(directory), Is.True); }
        [TearDown] public void Cleanup()
        {
            CombatTrace.Stop();
            foreach (var p in ProjectileInstance.Active.ToArray()) p.Cancel();
            if (ProjectileEffectWorld.Current) Object.DestroyImmediate(ProjectileEffectWorld.Current.gameObject);
            foreach (var item in cleanup) if (item) Object.DestroyImmediate(item); cleanup.Clear();
        }
        [UnityTearDown] public IEnumerator ExitPlay() { if (Application.isPlaying) yield return new ExitPlayMode(); }
        ProjectileInstance Launch()
        {
            var go = new GameObject("Trace blast target"); cleanup.Add(go);
            go.transform.position = Vector3.forward * 5;
            var target = go.AddComponent<DamageableTarget>();
            foreach (var zone in target.Zones) zone.LocalCenter = Vector3.zero;
            var profile = ScriptableObject.CreateInstance<ProjectileProfile>(); cleanup.Add(profile);
            var payload = ScriptableObject.CreateInstance<ProjectilePayload>(); cleanup.Add(payload);
            payload.Damage = 20; payload.Duration = 1; payload.RequireLineOfSight = false;
            profile.Payload = payload;
            using (CombatTrace.BeginShot())
                return new ProjectileInstance(profile, ProjectileLaunchSettings.Contact(), null, go.transform.position, Vector3.zero);
        }
        CombatTraceEvent[] Read()
        {
            CombatTrace.Flush();
            using var stream = new FileStream(CombatTrace.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(JsonUtility.FromJson<CombatTraceEvent>).ToArray();
        }
        [UnityTest] public IEnumerator DelayedImpactAndAreaPulsesKeepTheLaunchShot()
        {
            yield return new EnterPlayMode(); StartTrace();
            var p = Launch();
            using (CombatTrace.BeginShot()) { /* A later unrelated shot. */ }
            p.Detonate(); ProjectileEffectWorld.Current.Tick(.25f);
            var events = Read();
            Assert.That(events.Single(e => e.kind == "projectile_resolved").shot, Is.EqualTo(1));
            var damage = events.Where(e => e.kind == "damage").ToArray();
            Assert.That(damage.Length, Is.EqualTo(2));
            Assert.That(damage.All(e => e.shot == 1), Is.True);
            Assert.That(CombatTrace.CurrentShot, Is.Zero);
            yield return new ExitPlayMode();
        }
        [UnityTest] public IEnumerator OldProjectileCannotBorrowANewSessionsShotNumber()
        {
            yield return new EnterPlayMode(); StartTrace();
            var p = Launch();
            CombatTrace.Start(directory);
            using (CombatTrace.BeginShot()) { }
            p.Detonate();
            Assert.That(Read().Single(e => e.kind == "damage").shot, Is.Zero);
            yield return new ExitPlayMode();
        }
    }
}
