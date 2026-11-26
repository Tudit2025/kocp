using System;
using Kocp.ProceduralAnimation;
using UnityEngine;

namespace Kocp.Vegetation.Samples
{
    /// <summary>The sample bus and actor animation are optional adapters, outside the grass runtime assembly.</summary>
    public sealed class GrassInteractionDemo : MonoBehaviour
    {
        public DynamicGrassController Grass;
        public ProceduralAnimator Actor;
        public bool Automatic = true;
        DemoBus bus;
        float elapsed;
        bool initialized;
        sealed class DemoBus : IGrassEventSource
        {
            public event Action<GrassInteractorState> InteractorUpdated;
            public event Action<int> InteractorRemoved;
            public event Action<GrassWindState> WindChanged;
            public void Publish(GrassInteractorState state) => InteractorUpdated?.Invoke(state);
            public void Remove(int id) => InteractorRemoved?.Invoke(id);
            public void Wind(GrassWindState state) => WindChanged?.Invoke(state);
        }
        sealed class FlatGround : IGroundProbe
        {
            public bool Sample(Vector3 point, Vector3 up, float above, float below, out GroundContact contact)
            { contact = new GroundContact(new Vector3(point.x, 0, point.z), Vector3.up); return true; }
        }
        public void Initialize()
        {
            if (initialized) return;
            if (!Grass || !Actor) throw new InvalidOperationException("Assign grass controller and demo actor.");
            initialized = true; elapsed = 0;
            Grass.AutomaticUpdate = false; Grass.ResetSimulation();
            Actor.AutomaticEvaluation = false; Actor.Initialize(new FlatGround());
            bus = new DemoBus(); Grass.Bind(bus); bus.Wind(GrassWindState.Default);
        }
        void Update() { if (Automatic) Step(Time.deltaTime); }
        public void Step(float dt)
        {
            Initialize(); elapsed += dt;
            float phase = elapsed % 8;
            float walk = Mathf.Clamp01((phase - 1.3f) / 3.8f);
            float speed = phase > 1.3f && phase < 5.1f ? 1.1f : 0;
            Actor.transform.position = new Vector3(Mathf.Lerp(-2.1f, 2.08f, walk), 0, .02f);
            Actor.transform.rotation = Quaternion.Euler(0, 90, 0);
            Actor.Evaluate(new AnimationInput
            {
                Grounded = true, Velocity = Vector3.right * speed, Weapon = 0,
                AimPoint = Actor.transform.position + Vector3.right * 10 + Vector3.up * 1.3f
            }, dt);
            if (phase > 1.3f && phase < 5.1f)
                bus.Publish(new GrassInteractorState(1, Actor.transform.position, Vector3.right * speed, .65f, 1, .55f));
            else bus.Remove(1);
            Grass.Tick(dt);
        }
        void OnDisable()
        {
            if (Grass) { Grass.Bind(null); Grass.AutomaticUpdate = true; }
            if (Actor) Actor.AutomaticEvaluation = true;
            initialized = false; bus = null;
        }
    }
}
