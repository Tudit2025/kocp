using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.WorldMap
{
    /// <summary>Copies evaluated presentation, never executes cloned gameplay or animation controllers.</summary>
    internal sealed class MapVisualSnapshot
    {
        public GameObject Root { get; private set; }
        MapEntity source;
        Transform[] originals, copies;
        Renderer[] renderers, rendererCopies;
        Collider[] colliders, colliderCopies;
        Light[] lights, lightCopies;
        ParticleSystem[] particles, particleCopies;
        ParticleSystem.Particle[][] particleBuffers;
        Mesh[] particleTrailMeshes;
        MeshRenderer[] particleTrailViews;
        readonly List<Material> sharedMaterials = new List<Material>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        Vector3[] positions = Array.Empty<Vector3>();
        readonly Dictionary<Transform, Transform> sources = new Dictionary<Transform, Transform>();
        public Transform SourceTransform(Transform copy) => sources.TryGetValue(copy, out var original) ? original : source.transform;

        public static MapVisualSnapshot Create(MapEntity source, Transform parent)
        {
            // Inactive ancestry prevents Awake/OnEnable on every cloned script. Remove scripts before activation.
            var staging = new GameObject("Inactive replica construction"); staging.SetActive(false);
            GameObject root = null;
            try
            {
                root = UnityEngine.Object.Instantiate(source.gameObject, staging.transform, true);
                root.name = source.name + " [image]";
                foreach (var nested in root.GetComponentsInChildren<MapEntity>(true))
                    if (nested && nested.gameObject != root) UnityEngine.Object.DestroyImmediate(nested.gameObject);
                RemoveScripts(root);
                // Native constraints and joints go before the bodies they require.
                foreach (var joint in root.GetComponentsInChildren<Joint>(true)) UnityEngine.Object.DestroyImmediate(joint);
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                {
                    if (!component || Keep(component)) continue;
                    if (component is CharacterController controller)
                    {
                        var capsule = controller.gameObject.AddComponent<CapsuleCollider>();
                        capsule.center = controller.center; capsule.radius = controller.radius; capsule.height = controller.height;
                        capsule.enabled = controller.enabled;
                    }
                    UnityEngine.Object.DestroyImmediate(component);
                }
                var snapshot = new MapVisualSnapshot { source = source, Root = root };
                snapshot.originals = Owned<Transform>(source);
                snapshot.copies = root.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < snapshot.copies.Length; i++) snapshot.sources.Add(snapshot.copies[i], snapshot.originals[i]);
                snapshot.renderers = Owned<Renderer>(source); snapshot.rendererCopies = root.GetComponentsInChildren<Renderer>(true);
                snapshot.colliders = Owned<Collider>(source); snapshot.colliderCopies = root.GetComponentsInChildren<Collider>(true);
                snapshot.lights = Owned<Light>(source); snapshot.lightCopies = root.GetComponentsInChildren<Light>(true);
                snapshot.particles = Owned<ParticleSystem>(source); snapshot.particleCopies = root.GetComponentsInChildren<ParticleSystem>(true);
                snapshot.particleBuffers = new ParticleSystem.Particle[snapshot.particles.Length][];
                snapshot.particleTrailMeshes = new Mesh[snapshot.particles.Length];
                snapshot.particleTrailViews = new MeshRenderer[snapshot.particles.Length];
                foreach (var particle in snapshot.particleCopies)
                {
                    particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = particle.main; main.playOnAwake = false; main.stopAction = ParticleSystemStopAction.None;
                    var collision = particle.collision; collision.enabled = false;
                    var trigger = particle.trigger; trigger.enabled = false;
                    var sub = particle.subEmitters; sub.enabled = false;
                    var emission = particle.emission; emission.enabled = false;
                }
                foreach (var trail in root.GetComponentsInChildren<TrailRenderer>(true)) trail.emitting = false;
                root.SetActive(false);
                root.transform.SetParent(parent, true);
                return snapshot;
            }
            catch { if (root) UnityEngine.Object.DestroyImmediate(root); throw; }
            finally { UnityEngine.Object.DestroyImmediate(staging); }
        }

        /// <summary>Build only collider nodes and their parents. No renderer, script, audio, particle or rigidbody is cloned.</summary>
        public static MapVisualSnapshot CreateContacts(MapEntity source, Transform parent)
        {
            var snapshot = new MapVisualSnapshot { source = source, colliders = Owned<Collider>(source) };
            var needed = new HashSet<Transform> { source.transform };
            foreach (var collider in snapshot.colliders)
                for (var node = collider.transform; node && node.IsChildOf(source.transform); node = node.parent) needed.Add(node);
            var owned = new List<Transform>();
            foreach (var node in Owned<Transform>(source)) if (needed.Contains(node)) owned.Add(node);
            snapshot.originals = owned.ToArray(); snapshot.copies = new Transform[owned.Count];
            var copies = new Dictionary<Transform, Transform>();
            try
            {
                for (int i = 0; i < owned.Count; i++)
                {
                    var original = owned[i]; var copy = new GameObject(original.name).transform;
                    if (i == 0)
                    {
                        snapshot.Root = copy.gameObject; snapshot.Root.name += " [contacts]";
                        snapshot.Root.SetActive(false); copy.SetParent(parent, false);
                    }
                    else copy.SetParent(copies[original.parent], false);
                    copies.Add(original, copy); snapshot.copies[i] = copy; snapshot.sources.Add(copy, original);
                }
                snapshot.colliderCopies = new Collider[snapshot.colliders.Length];
                for (int i = 0; i < snapshot.colliders.Length; i++)
                {
                    var original = snapshot.colliders[i];
                    var type = original is CharacterController ? typeof(CapsuleCollider) : original.GetType();
                    snapshot.colliderCopies[i] = (Collider)copies[original.transform].gameObject.AddComponent(type);
                }
                return snapshot;
            }
            catch { if (snapshot.Root) MapObjects.Release(snapshot.Root); throw; }
        }

        static T[] Owned<T>(MapEntity source) where T : Component
        {
            var result = new List<T>();
            foreach (var value in source.GetComponentsInChildren<T>(true))
                if (value.GetComponentInParent<MapEntity>(true) == source) result.Add(value);
            return result.ToArray();
        }
        static bool Keep(Component component) => component is Transform || component is Renderer || component is MeshFilter ||
            component is ParticleSystem || component is Light || component is LODGroup || component is Terrain ||
            (component is Collider && !(component is CharacterController));

        static void RemoveScripts(GameObject root)
        {
            // RequireComponent only relates components on the same GameObject. Group once instead
            // of comparing every imported prop script with every other script in a whole tile.
            var groups = new Dictionary<GameObject, List<MonoBehaviour>>();
            foreach (var script in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!script) continue;
                if (!groups.TryGetValue(script.gameObject, out var group))
                    groups.Add(script.gameObject, group = new List<MonoBehaviour>());
                group.Add(script);
            }
            foreach (var group in groups.Values) RemoveScripts(group);
        }
        static void RemoveScripts(List<MonoBehaviour> remaining)
        {
            // Respect RequireComponent dependencies even if components were added in an unusual order.
            while (remaining.Count > 0)
            {
                bool progress = false;
                for (int i = remaining.Count - 1; i >= 0; i--)
                {
                    var candidate = remaining[i]; bool required = false;
                    if (!candidate) { remaining.RemoveAt(i); progress = true; continue; }
                    foreach (var other in remaining)
                    {
                        if (!other || other == candidate || other.gameObject != candidate.gameObject) continue;
                        foreach (RequireComponent attribute in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                            if (Requires(attribute.m_Type0, candidate) || Requires(attribute.m_Type1, candidate) || Requires(attribute.m_Type2, candidate)) required = true;
                    }
                    if (required) continue;
                    UnityEngine.Object.DestroyImmediate(candidate); remaining.RemoveAt(i); progress = true;
                }
                if (!progress) throw new InvalidOperationException("Cyclic RequireComponent scripts need a custom IMapReplicaFactory.");
            }
        }
        static bool Requires(Type type, Component component) => type != null && type.IsInstanceOfType(component);

        // Immutable local-space hierarchies only need one root translation when a cached image
        // changes periodic offset. World-space effects must still use the full snapshot path.
        internal bool TryTranslateRoot(Vector3 offset)
        {
            if (particles != null && particles.Length != 0) return false;
            if (renderers != null) foreach (var renderer in renderers)
                if (renderer is TrailRenderer || renderer is LineRenderer) return false;
            Root.transform.position = source.transform.position + offset;
            return true;
        }

        void SynchronizeTransforms(Vector3 offset)
        {
            if (!source) return;
            for (int i = 0; i < copies.Length; i++)
            {
                if (!originals[i] || !copies[i]) continue;
                if (i == 0)
                {
                    copies[i].SetPositionAndRotation(originals[i].position + offset, originals[i].rotation);
                    Vector3 parentScale = copies[i].parent ? copies[i].parent.lossyScale : Vector3.one;
                    Vector3 scale = originals[i].lossyScale;
                    copies[i].localScale = new Vector3(scale.x / parentScale.x, scale.y / parentScale.y, scale.z / parentScale.z);
                }
                else
                {
                    copies[i].localPosition = originals[i].localPosition; copies[i].localRotation = originals[i].localRotation;
                    copies[i].localScale = originals[i].localScale;
                }
                copies[i].gameObject.layer = originals[i].gameObject.layer;
                copies[i].gameObject.SetActive(i == 0 ? source.isActiveAndEnabled : originals[i].gameObject.activeSelf);
            }
        }

        public void Synchronize(Vector3 offset)
        {
            SynchronizePhysics(offset);
            for (int i = 0; i < renderers.Length; i++)
            {
                var from = renderers[i]; var to = rendererCopies[i];
                if (!from || !to) continue;
                to.enabled = from.enabled; to.forceRenderingOff = from.forceRenderingOff;
                from.GetSharedMaterials(sharedMaterials); to.SetSharedMaterials(sharedMaterials);
                to.renderingLayerMask = from.renderingLayerMask;
                to.shadowCastingMode = from.shadowCastingMode; to.receiveShadows = from.receiveShadows;
                to.sortingLayerID = from.sortingLayerID; to.sortingOrder = from.sortingOrder;
                from.GetPropertyBlock(block); to.SetPropertyBlock(block);
                for (int m = 0; m < sharedMaterials.Count; m++) { from.GetPropertyBlock(block, m); to.SetPropertyBlock(block, m); }
                if (from is SkinnedMeshRenderer skin && to is SkinnedMeshRenderer skinCopy)
                {
                    skinCopy.sharedMesh = skin.sharedMesh; skinCopy.localBounds = skin.localBounds;
                    if (skin.sharedMesh) for (int b = 0; b < skin.sharedMesh.blendShapeCount; b++) skinCopy.SetBlendShapeWeight(b, skin.GetBlendShapeWeight(b));
                }
                if (from is MeshRenderer && from.TryGetComponent<MeshFilter>(out var mesh)) to.GetComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                if (from is SpriteRenderer sprite && to is SpriteRenderer spriteCopy)
                { spriteCopy.sprite = sprite.sprite; spriteCopy.color = sprite.color; spriteCopy.flipX = sprite.flipX; spriteCopy.flipY = sprite.flipY; }
                if (from is LineRenderer line && to is LineRenderer lineCopy)
                {
                    EnsurePositions(line.positionCount); line.GetPositions(positions);
                    if (line.useWorldSpace) for (int p = 0; p < line.positionCount; p++) positions[p] += offset;
                    lineCopy.useWorldSpace = line.useWorldSpace; lineCopy.positionCount = line.positionCount;
                    for (int p = 0; p < line.positionCount; p++) lineCopy.SetPosition(p, positions[p]);
                    lineCopy.colorGradient = line.colorGradient; lineCopy.widthCurve = line.widthCurve; lineCopy.widthMultiplier = line.widthMultiplier;
                }
                if (from is TrailRenderer trail && to is TrailRenderer trailCopy)
                {
                    EnsurePositions(trail.positionCount); int count = trail.GetPositions(positions);
                    for (int p = 0; p < count; p++) positions[p] += offset;
                    trailCopy.Clear();
                    if (count > 0) { var exact = new Vector3[count]; Array.Copy(positions, exact, count); trailCopy.AddPositions(exact); }
                    trailCopy.colorGradient = trail.colorGradient; trailCopy.widthCurve = trail.widthCurve; trailCopy.widthMultiplier = trail.widthMultiplier;
                }
            }
            for (int i = 0; i < lights.Length; i++)
            {
                if (!lights[i] || !lightCopies[i]) continue;
                lightCopies[i].enabled = lights[i].enabled; lightCopies[i].color = lights[i].color;
                lightCopies[i].intensity = lights[i].intensity; lightCopies[i].range = lights[i].range;
            }
            for (int i = 0; i < particles.Length; i++) SynchronizeParticles(i, offset);
        }

        public void SynchronizePhysics(Vector3 offset)
        {
            if (!source) return;
            SynchronizeTransforms(offset);
            for (int i = 0; i < colliders.Length; i++)
            {
                var from = colliders[i]; var to = colliderCopies[i];
                if (!from || !to) continue;
                to.enabled = from.enabled; to.isTrigger = from.isTrigger; to.sharedMaterial = from.sharedMaterial;
                to.contactOffset = from.contactOffset;
                to.includeLayers = from.includeLayers; to.excludeLayers = from.excludeLayers; to.layerOverridePriority = from.layerOverridePriority;
                if (from is BoxCollider box && to is BoxCollider boxCopy) { boxCopy.center = box.center; boxCopy.size = box.size; }
                if (from is SphereCollider sphere && to is SphereCollider sphereCopy) { sphereCopy.center = sphere.center; sphereCopy.radius = sphere.radius; }
                if (from is CapsuleCollider capsule && to is CapsuleCollider capsuleCopy) { capsuleCopy.center = capsule.center; capsuleCopy.radius = capsule.radius; capsuleCopy.height = capsule.height; capsuleCopy.direction = capsule.direction; }
                if (from is CharacterController controller && to is CapsuleCollider controllerCopy) { controllerCopy.center = controller.center; controllerCopy.radius = controller.radius; controllerCopy.height = controller.height; }
                if (from is MeshCollider mesh && to is MeshCollider meshCopy) { meshCopy.sharedMesh = mesh.sharedMesh; meshCopy.convex = mesh.convex; }
                if (from is TerrainCollider terrain && to is TerrainCollider terrainCopy) terrainCopy.terrainData = terrain.terrainData;
            }
        }

        void SynchronizeParticles(int index, Vector3 offset)
        {
            var from = particles[index]; var to = particleCopies[index];
            if (!from || !to) return;
            if (particleBuffers[index] == null || particleBuffers[index].Length < from.particleCount)
                particleBuffers[index] = new ParticleSystem.Particle[Mathf.Max(16, from.particleCount)];
            var buffer = particleBuffers[index]; int count = from.GetParticles(buffer);
            // SetParticles on a stopped system is discarded when it is activated. Start then freeze its simulation first.
            if (!to.isPaused && to.gameObject.activeInHierarchy) { to.Play(false); to.Pause(false); }
            var main = from.main;
            var copyMain = to.main;
            // Preserve the same simulation frame, translating world-space particles once.
            copyMain.simulationSpace = main.simulationSpace;
            if (main.simulationSpace == ParticleSystemSimulationSpace.Custom && main.customSimulationSpace)
            {
                copyMain.simulationSpace = ParticleSystemSimulationSpace.World;
                for (int p = 0; p < count; p++)
                { buffer[p].position = main.customSimulationSpace.TransformPoint(buffer[p].position) + offset; buffer[p].velocity = main.customSimulationSpace.TransformVector(buffer[p].velocity); }
            }
            else if (main.simulationSpace == ParticleSystemSimulationSpace.World)
                for (int p = 0; p < count; p++) buffer[p].position += offset;
            to.SetPlaybackState(from.GetPlaybackState());
            to.SetParticles(buffer, count);
            var copyTrails = to.trails; copyTrails.enabled = false;
            // Native trail history is opaque. Bake its evaluated geometry instead of trying to mutate private trail buffers.
            if (from.trails.enabled && Camera.main)
            {
                if (!particleTrailMeshes[index])
                {
                    particleTrailMeshes[index] = new Mesh { name = "Map particle trails" };
                    var trailObject = new GameObject("Particle trail snapshot"); trailObject.transform.SetParent(to.transform, false);
                    trailObject.AddComponent<MeshFilter>().sharedMesh = particleTrailMeshes[index];
                    particleTrailViews[index] = trailObject.AddComponent<MeshRenderer>();
                }
                var renderer = from.GetComponent<ParticleSystemRenderer>();
                renderer.BakeTrailsMesh(particleTrailMeshes[index], Camera.main, (ParticleSystemBakeMeshOptions)0);
                particleTrailViews[index].sharedMaterial = renderer.trailMaterial;
                particleTrailViews[index].enabled = renderer.enabled;
            }
            else if (particleTrailViews[index]) particleTrailViews[index].enabled = false;
            to.Pause(false);
        }
        void EnsurePositions(int count) { if (positions.Length < count) positions = new Vector3[count]; }
        public void Dispose()
        {
            if (particleTrailMeshes == null) return;
            foreach (var mesh in particleTrailMeshes) if (mesh)
            { if (Application.isPlaying) UnityEngine.Object.Destroy(mesh); else UnityEngine.Object.DestroyImmediate(mesh); }
        }

        internal static void TranslateWorldEffects(GameObject root, Vector3 offset)
        {
            foreach (var trail in root.GetComponentsInChildren<TrailRenderer>(true))
            {
                var points = new Vector3[trail.positionCount]; trail.GetPositions(points);
                for (int i = 0; i < points.Length; i++) points[i] += offset;
                trail.SetPositions(points);
            }
            foreach (var line in root.GetComponentsInChildren<LineRenderer>(true))
            {
                if (!line.useWorldSpace) continue;
                var points = new Vector3[line.positionCount]; line.GetPositions(points);
                for (int i = 0; i < points.Length; i++) points[i] += offset;
                line.SetPositions(points);
            }
            foreach (var particle in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (particle.main.simulationSpace != ParticleSystemSimulationSpace.World) continue;
                var buffer = new ParticleSystem.Particle[particle.particleCount]; int count = particle.GetParticles(buffer);
                for (int i = 0; i < count; i++) buffer[i].position += offset;
                particle.SetParticles(buffer, count);
                // World-space native particle trails cannot be translated by Unity's public API.
                // Use local particle trails or TrailRenderer for an uninterrupted trail through a wrap.
                if (particle.trails.enabled) { var empty = new ParticleSystem.Trails(); empty.capacity = 0; particle.SetParticlesAndTrails(buffer, empty, count); }
            }
        }
    }
}
