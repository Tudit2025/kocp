using System;
using System.Linq;
using Kocp.Combat;
using Kocp.ProceduralAnimation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.Appearance.Editor
{
    public static class CurrentCharacterBody
    {
        public const string SourcePath = "Assets/Art/Characters/Prototype03/Prototype03.prefab";
        public static void Apply(GameObject actor, AppearanceSelection selection = null, bool body05 = true)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(body05 ? "Assets/Art/Characters/Body05/Body05.prefab" : SourcePath);
            var reference = source.GetComponentInChildren<SkinnedMeshRenderer>();
            var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var appearance = actor.GetComponent<CharacterAppearance>();
            if (appearance) { selection = selection ?? appearance.Selection; appearance.Restore(); }
            if (!skin || skin.bones.Length != reference.bones.Length) throw new InvalidOperationException("Unsupported character skeleton: " + actor.name);
            var animator = actor.GetComponent<Animator>(); animator.avatar = source.GetComponent<Animator>().avatar;
            for (int i = 0; i < skin.bones.Length; i++)
            {
                var bone = skin.bones[i]; var next = reference.bones[i];
                if (bone.name != next.name) throw new InvalidOperationException("Bone order differs: " + bone.name);
                bone.SetLocalPositionAndRotation(next.localPosition, next.localRotation); bone.localScale = next.localScale;
            }
            foreach (var socket in source.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Socket_", StringComparison.Ordinal)))
            {
                var target = actor.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == socket.name);
                if (target) { target.SetLocalPositionAndRotation(socket.localPosition, socket.localRotation); target.localScale = socket.localScale; }
            }
            skin.transform.SetLocalPositionAndRotation(reference.transform.localPosition, reference.transform.localRotation);
            skin.transform.localScale = reference.transform.localScale;
            skin.sharedMesh = reference.sharedMesh; skin.sharedMaterials = reference.sharedMaterials;
            var rig = actor.GetComponent<HumanoidRigBinding>(); rig.Animator = animator; rig.MapAndCapture();
            if (appearance)
            {
                var catalog = AssetDatabase.LoadAssetAtPath<AppearanceCatalog>(body05 ? Body05AppearanceBuilder.CatalogPath : Prototype03AppearanceBuilder.CatalogPath);
                selection = catalog.MigrateSelection(selection ?? catalog.defaults);
                appearance.Catalog = catalog; appearance.SetInitialSelection(selection); appearance.Apply(selection);
                var mesh = Object.Instantiate(skin.sharedMesh); mesh.name = actor.name.Replace("(Clone)", "") + (body05 ? "_Outfit05" : "_Outfit03"); mesh.hideFlags = HideFlags.None;
                var palette = skin.sharedMaterials; appearance.Restore();
                skin.sharedMesh = AppearanceBuilder.SaveMesh(mesh, body05 ? Body05AppearanceBuilder.Art : AppearanceBuilder.Art); skin.sharedMaterials = palette; skin.localBounds = catalog.bounds;
            }
            var health = actor.GetComponent<DamageableTarget>();
            if (health) ConfigureHitZones(health, rig, body05);
            foreach (var component in actor.GetComponentsInChildren<Component>(true))
                if (component) { EditorUtility.SetDirty(component); PrefabUtility.RecordPrefabInstancePropertyModifications(component); }
        }
        public static void ConfigureHitZones(DamageableTarget target, HumanoidRigBinding rig, bool body05 = false)
        {
            var bones = new[] { BoneId.Head, BoneId.Chest, BoneId.Spine, BoneId.Hips };
            var outerRadii = new[] { .245f, .42f, .4025f, .4375f };
            for (int i = 0; i < bones.Length; i++)
            {
                target.Zones[i].Anchor = rig[bones[i]].Transform; target.Zones[i].LocalCenter = Vector3.zero;
                target.Zones[i].OuterRadius = outerRadii[i];
            }
            // Prototype03's head transform is at the chin, below the center of the head volume.
            target.Zones[0].LocalCenter = new Vector3(0, body05 ? .071f : .12f, 0);
            target.Zones[0].SphereRadius = body05 ? .12f : .135f;
            target.Zones[3].LocalCenter = new Vector3(0, body05 ? 0 : -.17f, 0);
            target.Validate();
        }
    }
}
