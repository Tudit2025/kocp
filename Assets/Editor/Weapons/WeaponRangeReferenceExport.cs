using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Kocp.WeaponAssets;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEngine;

namespace Kocp.Weapons.Editor
{
    public static class WeaponRangeReferenceExport
    {
        static string Asset(UnityEngine.Object value) => value ? AssetDatabase.GetAssetPath(value) + " # " + value.name : "（未指定）";
        static string Node(Transform value, Transform root)
        {
            if (!value) return "（未指定）";
            string path = value.name;
            for (var p = value.parent; p && p != root; p = p.parent) path = p.name + "/" + path;
            return path + " | localPosition=" + Format(value.localPosition, root) + " | localEuler=" + Format(value.localEulerAngles, root);
        }
        static string Format(object value, Transform root)
        {
            if (value == null) return "（未指定）";
            if (value is Transform transform) return Node(transform, root);
            if (value is UnityEngine.Object asset) return Asset(asset);
            if (value is Vector3 vector) return vector.ToString("G9", CultureInfo.InvariantCulture);
            if (value is string text) return text;
            if (value is IEnumerable list) return string.Join("\n", list.Cast<object>().Select((v, i) => (i + 1) + ": " + Format(v, root)));
            var type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is decimal) return Convert.ToString(value, CultureInfo.InvariantCulture);
            return string.Join("; ", type.GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name + "=" + Format(f.GetValue(value), root)));
        }
        public static WeaponRangeReference Export(WeaponDefinition w)
        {
            var b = w.visualPrefab.GetComponent<WeaponAssetBinding>();
            var p = w.animationProfile; var a = w.shotAudio; var root = w.visualPrefab.transform;
            string F(object v) => Format(v, root);
            var meshes = w.visualPrefab.GetComponentsInChildren<MeshFilter>(true).Select(m => Node(m.transform, root) + " -> " + Asset(m.sharedMesh))
                .Concat(w.visualPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(m => Node(m.transform, root) + " -> " + Asset(m.sharedMesh)));
            var result = new WeaponRangeReference { id = w.id, values = new[] {
                F(w.slot), F(w.delivery), Asset(w), Asset(w.visualPrefab), string.Join("\n", meshes),
                string.Join("\n", w.visualPrefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct().Select(Asset)),
                Asset(w.hudIcon ? w.hudIcon : Resources.Load<Texture2D>("CombatHud/Weapons/" + w.id)), Asset(p), F(b.AimFrame), F(b.Muzzle), F(b.PrimaryGrip), F(b.SupportGrip), F(b.StockContact),
                F(b.EjectionPort), F(b.MagazineSocket), F(b.MagazineGrip), F(b.Magazine), F(b.LoadingPort), F(b.FeedTray), F(b.ActionHandles), F(b.movingParts),
                F(b.magazineWithdrawalAxis), F(b.magazineWithdrawalDistance), F(b.EjectsCasings), F(p.feedStyle), F(p.referenceLength),
                F(p.poses.Single(x => x.name == "Aim")), F(p.poses.Single(x => x.name == "Sprint")), F(p.poses.Single(x => x.name == "Reload")),
                F(p.aimingTorsoYaw), F(p.primaryHandCurl), F(p.supportHandCurl), F(p.recoil), F(p.reloadStages), p.freshAmmunitionSource,
                Asset(a), a ? F(a.shots) : "（未指定）", a ? Asset(a.output) : "（未指定）", F(w.shotPitch), F(w.shotGainDb),
                a ? F(a.gainDb) : "", a ? F(a.minDistance) : "", a ? F(a.maxDistance) : "", a ? F(a.pitchVariation) : "",
                Asset(w.projectileProfile), F(w.projectileLaunch), F(w.projectileSpeed), F(w.blastRadius)
            } };
            if (result.values.Length != WeaponRangeWorkbook.ReferenceLabels.Length) throw new InvalidOperationException("Reference column mismatch.");
            return result;
        }
    }
}
