using System;
using UnityEngine;

namespace Kocp.Vegetation
{
    /// <summary>Bounded, stable interaction slots; no physics, scene queries or renderer dependency.</summary>
    public sealed class GrassInteractionModel
    {
        // Keep in sync with GRASS_INTERACTOR_CAPACITY in Shaders/DynamicGrass.shader.
        // TODO(GRASS_BLOCK_INTERACTION): 64 is the input capacity. Future block filtering must
        // produce a smaller local interaction list; raising this limit is not spatial culling.
        public const int Capacity = 64;
        struct Slot { public bool Used, Requested; public GrassInteractorState State; public float Age, Weight; }
        readonly Slot[] slots = new Slot[Capacity];
        public float StaleAfter { get; }
        public float Response { get; }
        public int Count { get { int n = 0; foreach (var slot in slots) if (slot.Used) n++; return n; } }
        public GrassInteractionModel(float staleAfter = .5f, float response = 10)
        {
            if (!float.IsFinite(staleAfter) || staleAfter <= 0 || !float.IsFinite(response) || response <= 0)
                throw new ArgumentOutOfRangeException();
            StaleAfter = staleAfter; Response = response;
        }
        public bool Upsert(GrassInteractorState state)
        {
            if (!state.IsValid) return false;
            int index = -1, free = -1;
            for (int i = 0; i < Capacity; i++)
            {
                if (slots[i].Used && slots[i].State.Id == state.Id) { index = i; break; }
                if (!slots[i].Used && free < 0) free = i;
            }
            if (index < 0) index = free;
            if (index < 0) return false; // Never steal an existing actor's fading slot.
            ref Slot slot = ref slots[index];
            if (!slot.Used || Vector3.Distance(slot.State.Position, state.Position) > state.Radius * 2)
                slot.Weight = 0; // Teleports must not sweep influence across the map.
            slot.Used = slot.Requested = true; slot.State = state; slot.Age = 0;
            return true;
        }
        public void Remove(int id)
        {
            for (int i = 0; i < Capacity; i++) if (slots[i].Used && slots[i].State.Id == id) slots[i].Requested = false;
        }
        public void Advance(float dt)
        {
            if (!float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
            for (int i = 0; i < Capacity; i++)
            {
                ref Slot slot = ref slots[i];
                if (!slot.Used) continue;
                // Integrate a stale boundary in two pieces, so a large frame cannot skip recovery.
                float activeTime = slot.Requested ? Mathf.Min(dt, Mathf.Max(0, StaleAfter - slot.Age)) : 0;
                slot.Weight = Mathf.Lerp(slot.Weight, slot.State.Strength, 1 - Mathf.Exp(-Response * activeTime));
                slot.Age += dt;
                if (slot.Age >= StaleAfter) slot.Requested = false;
                slot.Weight *= Mathf.Exp(-Response * (dt - activeTime));
                if (!slot.Requested && slot.Weight < .001f) slot = default;
            }
        }
        public int WriteGpuData(Vector4[] positions, Vector4[] motions)
        {
            if (positions == null || motions == null || positions.Length < Capacity || motions.Length < Capacity)
                throw new ArgumentException($"Provide at least {Capacity} output entries.");
            int lastUsed = 0;
            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = slots[i];
                if (slot.Used) lastUsed = i + 1;
                positions[i] = slot.Used ? new Vector4(slot.State.Position.x, slot.State.Position.y, slot.State.Position.z, slot.State.Radius) : Vector4.zero;
                motions[i] = slot.Used ? new Vector4(slot.State.Velocity.x, slot.State.Velocity.z, slot.Weight, slot.State.HeightTolerance) : Vector4.zero;
            }
            return lastUsed;
        }
        public void Clear() => Array.Clear(slots, 0, slots.Length);
    }
}
