using System;
using UnityEngine;

namespace Kocp.Appearance
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class CharacterAppearance : MonoBehaviour
    {
        public AppearanceCatalog Catalog;
        public SkinnedMeshRenderer Target;
        [SerializeField] AppearanceSelection selection;
        AppearanceMeshCache.Entry entry;
        Mesh originalMesh;
        Material[] originalMaterials;
        Bounds originalBounds;
        SkinnedMeshRenderer capturedTarget;
        AppearanceCatalog capturedCatalog;
        public int RebuildCount { get; private set; }
        public AppearanceSelection Selection => (selection ?? Catalog.defaults).Copy();
        public Func<AppearanceSelection, bool> RequestRemote;

        void OnEnable() { if (Application.isPlaying && Catalog && Target) Apply(selection ?? Catalog.defaults); }
        void OnDisable() { Restore(); }
        void OnDestroy() { Restore(); }

        public void Apply(AppearanceSelection requested)
        {
            if (RequestRemote != null) { RequestRemote(requested); return; }
            if (!Catalog || !Target) throw new InvalidOperationException("Assign appearance catalog and body renderer.");
            Catalog.CheckSelection(requested);
            if (!capturedTarget || capturedTarget != Target || capturedCatalog != Catalog)
            {
                Catalog.Validate();
                var bones = Target.bones;
                if (bones.Length != Catalog.boneNames.Length) throw new InvalidOperationException("Appearance skeleton size mismatch.");
                for (int i = 0; i < bones.Length; i++)
                    if (!bones[i] || bones[i].name != Catalog.boneNames[i]) throw new InvalidOperationException("Appearance bone order mismatch.");
                if (Catalog.bodyProfile) Catalog.bodyProfile.CheckMesh(Target.sharedMesh);
                Restore();
                capturedTarget = Target; capturedCatalog = Catalog; originalMesh = Target.sharedMesh;
                originalMaterials = Target.sharedMaterials; originalBounds = Target.localBounds;
            }
            string key = AppearanceMeshCache.Key(Catalog, requested);
            if (entry != null && entry.Key == key) return;
            // Acquire completely before touching the visible renderer or previous selection.
            var replacement = AppearanceMeshCache.Acquire(Catalog, requested);
            var previous = entry; entry = replacement;
            Target.sharedMesh = replacement.Mesh; Target.sharedMaterials = replacement.Materials;
            Target.localBounds = Catalog.bounds;
            selection = requested.Copy(); RebuildCount++;
            AppearanceMeshCache.Release(previous);
        }

        public string SaveJson() => JsonUtility.ToJson(Selection);
        public bool ApplyReplicaJson(string json)
        {
            var request = RequestRemote; RequestRemote = null;
            try { return TryLoadJson(json, out _); } finally { RequestRemote = request; }
        }

        public bool TryLoadJson(string json, out string error)
        {
            try
            {
                if (!Catalog) throw new InvalidOperationException("Assign appearance catalog before loading a save.");
                if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("Appearance save is empty.");
                var loaded = JsonUtility.FromJson<AppearanceSelection>(json);
                Apply(Catalog.MigrateSelection(loaded)); error = null; return true;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
            { error = e.Message; return false; }
        }

        public void SetInitialSelection(AppearanceSelection value)
        {
            if (entry != null) throw new InvalidOperationException("Use Apply after the appearance is initialized.");
            Catalog.CheckSelection(value); selection = value.Copy();
        }

        public void Restore()
        {
            if (capturedTarget)
            {
                capturedTarget.sharedMesh = originalMesh; capturedTarget.sharedMaterials = originalMaterials;
                capturedTarget.localBounds = originalBounds;
            }
            AppearanceMeshCache.Release(entry); entry = null;
            capturedTarget = null; capturedCatalog = null; originalMesh = null; originalMaterials = null;
        }
    }
}
