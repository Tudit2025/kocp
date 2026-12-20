using UnityEngine;

namespace Kocp.Projectiles
{
    [System.Serializable] public sealed class ProjectileRecipe
    {
        public string Id;
        public ProjectileProfile Profile;
        public ProjectileLaunchSettings Launch = ProjectileLaunchSettings.Contact();
    }
    [CreateAssetMenu(menuName = "KOCP/Projectiles/Catalog")]
    public sealed class ProjectileCatalog : ScriptableObject
    {
        public ProjectileProfile TimedGrenade, ContactGrenade, Rocket, GuidedRocket, Bolt;
        public ProjectileRecipe[] Entries = new ProjectileRecipe[0];
        public ProjectileRecipe Find(string id) => System.Array.Find(Entries, entry => entry.Id == id);
        public static ProjectileCatalog Load() => Resources.Load<ProjectileCatalog>("Projectiles/Catalog");
    }
}
