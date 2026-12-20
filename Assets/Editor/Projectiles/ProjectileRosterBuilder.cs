using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.Projectiles.Editor
{
    public static partial class ProjectileRosterBuilder
    {
        const string Root = ProjectileLibraryBuilder.Root;
        static readonly Color[] Colors = {
            new Color(1,.73f,.18f), new Color(1,.35f,.23f), new Color(1,.5f,.12f), new Color(1,.29f,.08f),
            new Color(.78f,.85f,.91f), new Color(1,.86f,.38f), new Color(.63f,.92f,.17f), new Color(.15f,.8f,1),
            new Color(.78f,.25f,1), new Color(.1f,1,.25f), new Color(.65f,.8f,.94f) };
        public static Color ColorFor(ProjectileEffectKind kind) => Colors[(int)kind];
        static readonly string[] EffectLabels = { "BLAST", "FRAG / BLEED", "CLUSTER", "BURN", "SMOKE", "CONCUSS", "POISON", "DEVICE EMP", "REVEAL", "HEAL ALLIES", "DIRECT" };
        static T Asset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); }
            return asset;
        }
        public static ProjectileCatalog Build(Material smoke, Material dust, Material fire, Material exhaust, Material spark,
            Material flash, ParticleSystem blast, ParticleSystem rocketTrail, ParticleSystem grenadeTrail, ParticleSystem boltTrail)
        {
            foreach (string folder in new[] { "Payloads", "Icons", "Resources/Projectiles/Throwables" }) Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();
            var catalog = Asset<ProjectileCatalog>(Root + "/Resources/Projectiles/Catalog.asset");
            var entries = new List<ProjectileRecipe>();
            var effects = new Dictionary<ProjectileEffectKind, ParticleSystem>();
            foreach (ProjectileEffectKind kind in Enum.GetValues(typeof(ProjectileEffectKind)))
                effects[kind] = Effect(kind, smoke, dust, fire, spark, flash, blast);
            ProjectileRecipe Add(string id, string label, ProjectileFamily family, ProjectileEffectKind kind, bool timer = false)
            {
                var profile = Asset<ProjectileProfile>(Root + "/Profiles/" + id + ".asset");
                var payload = Asset<ProjectilePayload>(Root + "/Payloads/" + id + ".asset");
                payload.Kind = kind; payload.Radius = kind == ProjectileEffectKind.Direct ? 0 : 4;
                payload.Damage = kind == ProjectileEffectKind.Blast ? (family == ProjectileFamily.Rocket ? 120 : 90) : kind == ProjectileEffectKind.Healing ? 40 : 0;
                payload.Intensity = kind == ProjectileEffectKind.Burning ? 45 : kind == ProjectileEffectKind.Poison ? 20 : kind == ProjectileEffectKind.Direct ? 0 : 75;
                payload.Duration = kind == ProjectileEffectKind.Smoke ? 8 : kind == ProjectileEffectKind.Burning || kind == ProjectileEffectKind.Poison ? 6 : 0;
                payload.Penetration = family == ProjectileFamily.Rocket ? 3 : 2; payload.ImpulsePerDamage = 1;
                payload.RequireLineOfSight = true; payload.FriendlyFire = false;
                payload.Child = null; payload.ChildCount = 0;
                if (family == ProjectileFamily.Rocket) payload.Radius = 5;
                if (family == ProjectileFamily.Bolt) payload.Radius = kind == ProjectileEffectKind.Direct ? 0 : 2.5f;
                if (kind == ProjectileEffectKind.Emp || kind == ProjectileEffectKind.Revealed) payload.Radius = 5;
                profile.Id = id; profile.Label = label; profile.Family = family; profile.Payload = payload;
                profile.Motion = family == ProjectileFamily.Bolt || family == ProjectileFamily.Fragment || id == "skill_trapdart" ? ProjectileMotionKind.Straight : ProjectileMotionKind.Ballistic;
                profile.GravityScale = family == ProjectileFamily.Rocket ? .25f : 1;
                profile.Radius = family == ProjectileFamily.Fragment ? .008f : family == ProjectileFamily.Bolt || id == "skill_trapdart" ? .018f : .075f;
                profile.Bounce = kind == ProjectileEffectKind.Blast || kind == ProjectileEffectKind.Fragmentation || kind == ProjectileEffectKind.Smoke || kind == ProjectileEffectKind.Concussion ? .42f : 0;
                profile.WarningColor = ColorFor(kind); profile.EffectLabel = EffectLabels[(int)kind]; profile.HudIcon = Icon(kind);
                profile.BodyPrefab = Body(id, family, kind); profile.TrailPrefab = family == ProjectileFamily.Rocket ? rocketTrail :
                    family == ProjectileFamily.Bolt || family == ProjectileFamily.Fragment || id == "skill_trapdart" ? boltTrail : grenadeTrail;
                profile.ExplosionPrefab = effects[kind]; profile.EffectScale = family == ProjectileFamily.Rocket ? 1.25f : family == ProjectileFamily.Bolt ? .7f : 1;
                profile.ShowWarning = family != ProjectileFamily.Fragment && family != ProjectileFamily.Bolt && id != "skill_trapdart";
                profile.VisualSource = "Kenney Particle Pack 1.1 CC0 original sprites. Shuriken layering references: CFXR Explosion, Fire Ring, Smoke Source 3D, Electric Explosion, Hit Sparks; https://www.jeanmoreno.com/unity/cartoonfxremaster_gallery/ . Original models and HUD symbols by project; no CFX assets redistributed.";
                var recipe = new ProjectileRecipe { Id = id, Profile = profile, Launch = timer ? ProjectileLaunchSettings.Timed() : ProjectileLaunchSettings.Contact() };
                entries.Add(recipe); EditorUtility.SetDirty(profile); EditorUtility.SetDirty(payload); return recipe;
            }
            var fragment = Add("fragment", "FRAGMENT", ProjectileFamily.Fragment, ProjectileEffectKind.Direct);
            fragment.Profile.Payload.Damage = 18; fragment.Profile.Payload.Intensity = 24;
            var sub = Add("submunition", "BOMBLET", ProjectileFamily.Submunition, ProjectileEffectKind.Fragmentation, true);
            sub.Profile.Payload.Child = fragment.Profile; sub.Profile.Payload.ChildCount = 12; sub.Profile.Payload.ChildSpeed = 65;
            sub.Launch = ProjectileLaunchSettings.Timed(.7f);
            string[] ids = { "he", "frag", "incendiary", "concussion", "gas", "emp", "pulse", "smoke" };
            string[] labels = { "HE", "FRAG", "INCENDIARY", "CONCUSSION", "TOXIC", "EMP", "PULSE", "SMOKE" };
            ProjectileEffectKind[] kinds = { ProjectileEffectKind.Blast, ProjectileEffectKind.Fragmentation, ProjectileEffectKind.Burning,
                ProjectileEffectKind.Concussion, ProjectileEffectKind.Poison, ProjectileEffectKind.Emp, ProjectileEffectKind.Revealed, ProjectileEffectKind.Smoke };
            for (int i = 0; i < ids.Length; i++)
            {
                var recipe = Add("grenade_" + ids[i], labels[i], ProjectileFamily.HandGrenade, kinds[i], true);
                if (kinds[i] == ProjectileEffectKind.Fragmentation)
                { recipe.Profile.Payload.Child = fragment.Profile; recipe.Profile.Payload.ChildCount = 24; recipe.Profile.Payload.ChildSpeed = 70; }
                ProjectileLibraryBuilder.Throwable(Root + "/Resources/Projectiles/Throwables/" + recipe.Id + ".prefab", recipe.Profile, recipe.Launch);
            }
            Add("rocket_he", "HE ROCKET", ProjectileFamily.Rocket, ProjectileEffectKind.Blast);
            var cluster = Add("rocket_cluster", "CLUSTER", ProjectileFamily.Rocket, ProjectileEffectKind.Cluster, true);
            cluster.Profile.Payload.Child = sub.Profile; cluster.Profile.Payload.ChildCount = 6; cluster.Profile.Payload.ChildSpeed = 7;
            cluster.Profile.Payload.ChildFuse = .65f;
            cluster.Launch = ProjectileLaunchSettings.Timed(.65f); cluster.Launch.Trigger |= ProjectileTrigger.Contact;
            Add("rocket_incendiary", "FIRE ROCKET", ProjectileFamily.Rocket, ProjectileEffectKind.Burning);
            Add("rocket_emp", "EMP ROCKET", ProjectileFamily.Rocket, ProjectileEffectKind.Emp);
            Add("round_he", "HE ROUND", ProjectileFamily.LauncherRound, ProjectileEffectKind.Blast);
            var fragRound = Add("round_frag", "BOUNCE FRAG", ProjectileFamily.LauncherRound, ProjectileEffectKind.Fragmentation, true);
            fragRound.Profile.Payload.Child = fragment.Profile; fragRound.Profile.Payload.ChildCount = 20; fragRound.Profile.Payload.ChildSpeed = 70;
            Add("round_smoke", "SMOKE ROUND", ProjectileFamily.LauncherRound, ProjectileEffectKind.Smoke);
            Add("round_concussion", "CONCUSS ROUND", ProjectileFamily.LauncherRound, ProjectileEffectKind.Concussion);
            Add("round_healing", "HEAL ROUND", ProjectileFamily.LauncherRound, ProjectileEffectKind.Healing);
            Add("bolt_ap", "AP BOLT", ProjectileFamily.Bolt, ProjectileEffectKind.Direct);
            Add("bolt_explosive", "HE BOLT", ProjectileFamily.Bolt, ProjectileEffectKind.Blast).Profile.Payload.Damage = 40;
            Add("bolt_recon", "RECON BOLT", ProjectileFamily.Bolt, ProjectileEffectKind.Revealed);
            Add("bolt_gas", "GAS BOLT", ProjectileFamily.Bolt, ProjectileEffectKind.Poison);
            Add("bolt_thermite", "THERMITE", ProjectileFamily.Bolt, ProjectileEffectKind.Burning);
            var dart = Add("skill_trapdart", "TRAP DART", ProjectileFamily.Skill, ProjectileEffectKind.Direct);
            dart.Profile.Payload.Damage = 20; dart.Profile.Payload.Intensity = 40;
            Add("skill_turretgrenade", "TURRET HE", ProjectileFamily.Skill, ProjectileEffectKind.Blast);
            Add("skill_dronebomb", "DRONE BOMB", ProjectileFamily.Skill, ProjectileEffectKind.Blast);
            catalog.Entries = entries.ToArray();
            catalog.TimedGrenade = catalog.Find("grenade_he").Profile; catalog.ContactGrenade = catalog.Find("round_he").Profile;
            catalog.Rocket = catalog.Find("rocket_he").Profile; catalog.GuidedRocket = catalog.Rocket; catalog.Bolt = catalog.Find("bolt_ap").Profile;
            foreach (var entry in entries) { entry.Profile.Validate(); EditorUtility.SetDirty(entry.Profile.Payload); }
            EditorUtility.SetDirty(catalog); return catalog;
        }
        static Texture2D Icon(ProjectileEffectKind kind)
        {
            string path = Root + "/Icons/" + kind + ".asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            bool create = !texture;
            if (create) texture = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = kind.ToString(), filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[64 * 64];
            // Code-native HUD symbols; white alpha silhouettes tint consistently in all views.
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                Vector2 p = new Vector2((x - 31.5f) / 27, (y - 31.5f) / 27); float r = p.magnitude;
                bool mark = false;
                switch (kind)
                {
                    case ProjectileEffectKind.Blast: mark = r < .62f + .22f * Mathf.Cos(Mathf.Atan2(p.y,p.x) * 8) && r > .25f; break;
                    case ProjectileEffectKind.Fragmentation: case ProjectileEffectKind.Cluster:
                        mark = (p - new Vector2(-.4f,-.3f)).magnitude < .26f || (p - new Vector2(.4f,-.3f)).magnitude < .26f || (p-new Vector2(0,.4f)).magnitude < .26f;
                        if (kind == ProjectileEffectKind.Cluster) mark |= Mathf.Abs(r-.9f)<.045f; break;
                    case ProjectileEffectKind.Burning: mark = p.y > -.75f && p.y < .85f && Mathf.Abs(p.x + .13f*Mathf.Sin(p.y*5)) < (.85f-p.y)*.43f && !(p.y<0 && Mathf.Abs(p.x)<.12f); break;
                    case ProjectileEffectKind.Smoke: mark = (p-new Vector2(-.45f,-.15f)).magnitude<.34f || (p-new Vector2(0,.18f)).magnitude<.48f || (p-new Vector2(.45f,-.15f)).magnitude<.34f; break;
                    case ProjectileEffectKind.Concussion: mark = Mathf.Abs(r-.7f)<.09f || Mathf.Abs(r-.38f)<.07f || (Mathf.Abs(p.x)<.07f && Mathf.Abs(p.y)<.2f); break;
                    case ProjectileEffectKind.Poison: mark = r<.18f || (r>.35f && r<.8f && Mathf.Cos(Mathf.Atan2(p.y,p.x)*3)>.15f); break;
                    case ProjectileEffectKind.Emp: mark = Mathf.Abs(p.x + p.y*.48f) < .19f && Mathf.Abs(p.y)<.8f || Mathf.Abs(p.y)<.1f && Mathf.Abs(p.x)<.5f; break;
                    case ProjectileEffectKind.Revealed: mark = Mathf.Abs(r-.55f)<.08f || Mathf.Abs(p.x)<.07f && Mathf.Abs(p.y)<.9f || Mathf.Abs(p.y)<.07f && Mathf.Abs(p.x)<.9f; break;
                    case ProjectileEffectKind.Healing: mark = Mathf.Abs(p.x)<.21f && Mathf.Abs(p.y)<.8f || Mathf.Abs(p.y)<.21f && Mathf.Abs(p.x)<.8f; break;
                    case ProjectileEffectKind.Direct: mark = Mathf.Abs(p.x)<.09f && Mathf.Abs(p.y)<.8f || p.y>.1f && p.y<.8f && Mathf.Abs(p.x)<(.8f-p.y)*.65f; break;
                }
                pixels[y*64+x] = mark ? Color.white : Color.clear;
            }
            texture.SetPixels(pixels); texture.Apply(); if (create) AssetDatabase.CreateAsset(texture, path); else EditorUtility.SetDirty(texture); return texture;
        }
    }
}
