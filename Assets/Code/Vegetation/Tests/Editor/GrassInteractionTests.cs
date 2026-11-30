using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kocp.Vegetation.Tests
{
    public class GrassInteractionTests
    {
        static GrassInteractorState State(int id, float x = 0) => new GrassInteractorState(id, new Vector3(x, 0, 0), Vector3.right);
        static float Weight(GrassInteractionModel model)
        {
            var p = new Vector4[GrassInteractionModel.Capacity]; var m = new Vector4[GrassInteractionModel.Capacity]; model.WriteGpuData(p, m); return m[0].z;
        }
        [Test] public void CapacityDoesNotEvictExistingActors()
        {
            var model = new GrassInteractionModel();
            for (int i = 0; i < 64; i++) Assert.IsTrue(model.Upsert(State(i)));
            Assert.IsFalse(model.Upsert(State(64))); Assert.AreEqual(64, model.Count);
            Assert.IsTrue(model.Upsert(State(0, .2f)));
            Assert.IsTrue(model.Upsert(State(63, .7f)));
            model.Advance(.1f);
            var p = new Vector4[GrassInteractionModel.Capacity]; var m = new Vector4[GrassInteractionModel.Capacity]; model.WriteGpuData(p, m);
            Assert.AreEqual(.2f, p[0].x);
            Assert.AreEqual(.7f, p[63].x); Assert.Greater(m[63].z, 0);
            model.Remove(63); model.Advance(1);
            model.WriteGpuData(p, m); Assert.AreEqual(Vector4.zero, p[63]); Assert.AreEqual(Vector4.zero, m[63]);
        }
        [Test] public void RemovalFadesThenReleasesSlot()
        {
            var model = new GrassInteractionModel(); model.Upsert(State(7)); model.Advance(.2f);
            float before = Weight(model); model.Remove(7); model.Advance(.05f);
            Assert.That(Weight(model), Is.GreaterThan(0).And.LessThan(before));
            model.Advance(1); Assert.AreEqual(0, model.Count); Assert.AreEqual(0, Weight(model));
        }
        [Test] public void MissingUpdatesExpireEvenDuringLongFrame()
        {
            var model = new GrassInteractionModel(); model.Upsert(State(1)); model.Advance(2);
            Assert.AreEqual(0, model.Count);
        }
        [Test] public void TeleportStartsInfluenceAtDestinationWithoutSweep()
        {
            var model = new GrassInteractionModel(); model.Upsert(State(1)); model.Advance(.2f);
            model.Upsert(State(1, 100)); Assert.AreEqual(0, Weight(model));
            var p = new Vector4[GrassInteractionModel.Capacity]; var m = new Vector4[GrassInteractionModel.Capacity]; model.WriteGpuData(p, m); Assert.AreEqual(100, p[0].x);
        }
        [Test] public void InvalidStateCannotPoisonGpuInputs()
        {
            var model = new GrassInteractionModel();
            Assert.IsFalse(model.Upsert(new GrassInteractorState(1, new Vector3(float.NaN, 0, 0), Vector3.zero)));
            Assert.IsFalse(model.Upsert(new GrassInteractorState(1, Vector3.zero, Vector3.zero, -1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => model.Advance(float.NaN));
            Assert.AreEqual(0, model.Count);
        }
        [Test] public void ResponseIsStableAcrossFrameRates()
        {
            var a = new GrassInteractionModel(); var b = new GrassInteractionModel();
            a.Upsert(State(1)); b.Upsert(State(1)); a.Advance(.2f);
            for (int i = 0; i < 12; i++) b.Advance(1f / 60);
            Assert.AreEqual(Weight(a), Weight(b), 1e-5f);
        }
        sealed class Bus : IGrassEventSource
        {
            public event Action<GrassInteractorState> InteractorUpdated;
            public event Action<int> InteractorRemoved;
            public event Action<GrassWindState> WindChanged;
            public int ListenerCount => (InteractorUpdated?.GetInvocationList().Length ?? 0)
                + (InteractorRemoved?.GetInvocationList().Length ?? 0) + (WindChanged?.GetInvocationList().Length ?? 0);
            public void Emit() { InteractorUpdated?.Invoke(State(3)); WindChanged?.Invoke(GrassWindState.Default); }
            public void Remove() => InteractorRemoved?.Invoke(3);
        }
        [UnityTest] public IEnumerator ControllerUnsubscribesAndReconnectsWithoutDuplicateEvents()
        {
            yield return new EnterPlayMode();
            var go = new GameObject("Grass test");
            try
            {
                var controller = go.AddComponent<DynamicGrassController>(); var bus = new Bus();
                controller.Bind(bus); bus.Emit(); Assert.AreEqual(1, controller.ActiveInteractorCount); Assert.AreEqual(3, bus.ListenerCount);
                controller.enabled = false; bus.Emit(); Assert.AreEqual(0, controller.ActiveInteractorCount); Assert.AreEqual(0, bus.ListenerCount);
                controller.enabled = true; bus.Emit(); Assert.AreEqual(1, controller.ActiveInteractorCount); Assert.AreEqual(3, bus.ListenerCount);
                controller.Bind(bus); Assert.AreEqual(3, bus.ListenerCount);
                controller.Bind(null); bus.Emit(); Assert.AreEqual(0, controller.ActiveInteractorCount); Assert.AreEqual(0, bus.ListenerCount);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
            yield return new ExitPlayMode();
        }
        [UnityTest] public IEnumerator RuntimeMaterialIsSharedPerGroupAndRestoredOnDisable()
        {
            yield return new EnterPlayMode();
            var shader = Shader.Find("KOCP/Vegetation/DynamicGrass"); Assert.IsNotNull(shader);
            var material = new Material(shader); var go = new GameObject("Grass owner");
            var a = new GameObject("Grass A", typeof(MeshRenderer)); var b = new GameObject("Grass B", typeof(MeshRenderer));
            try
            {
                var ra = a.GetComponent<MeshRenderer>(); var rb = b.GetComponent<MeshRenderer>();
                ra.sharedMaterial = rb.sharedMaterial = material;
                var controller = go.AddComponent<DynamicGrassController>(); controller.Configure(material, new[] { ra, rb });
                for (int i = 0; i < 64; i++) Assert.IsTrue(controller.UpsertInteractor(State(i, i * .01f)));
                controller.Tick(.02f);
                Assert.AreNotSame(material, controller.RuntimeMaterial);
                Assert.AreSame(ra.sharedMaterial, rb.sharedMaterial);
                Vector4[] uploaded = controller.RuntimeMaterial.GetVectorArray("_GrassActors");
                Assert.AreEqual(64, uploaded.Length); Assert.AreEqual(.63f, uploaded[63].x, 1e-5f);
                Assert.AreEqual(64, controller.RuntimeMaterial.GetInt("_GrassActorCount"));
                controller.RemoveInteractor(63); controller.Tick(2);
                Assert.AreEqual(0,controller.RuntimeMaterial.GetInt("_GrassActorCount"), "Expired actors must stop shader interaction scans");
                Assert.IsTrue(controller.RuntimeMaterial.SetPass(0), "Dynamic grass forward shader must compile with 64 slots.");
                Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader));
                Assert.IsFalse(controller.SetWind(new GrassWindState { Amplitude = float.NaN }));
                controller.enabled = false;
                Assert.AreSame(material, ra.sharedMaterial); Assert.AreSame(material, rb.sharedMaterial);
                Assert.IsTrue(controller.RuntimeMaterial == null);
            }
            finally
            { UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(a); UnityEngine.Object.DestroyImmediate(b); UnityEngine.Object.DestroyImmediate(material); }
            yield return new ExitPlayMode();
        }
    }
}
