using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Catalog = Kocp.MapProps.Editor.ScenePropLibraryBuilder.DebrisScatterCatalog;
using Asset = Kocp.MapProps.Editor.ScenePropLibraryBuilder.DebrisPlacement;

namespace Kocp.MapProps.Editor
{
    /// <summary>Deterministic placement using the existing debris catalog, not a second asset library.</summary>
    public static class DebrisSurfaceScatter
    {
        [Serializable] public sealed class Region
        {
            public string id, preset;
            public Vector2 center;
            public int seed, count;
            public float spread = 2;
            public string[] assets;
        }
        [Serializable] public sealed class Placement
        {
            public string key, prefab, region;
            public Vector3 position;
            public Quaternion rotation;
            public float radius;
        }
        public struct Support { public Vector3 Point, Normal; }
        public delegate bool SurfaceProbe(Vector2 point, float radius, out Support support);

        public static List<Placement> Generate(Catalog catalog, IEnumerable<Region> regions, SurfaceProbe probe)
        {
            if (catalog == null || probe == null) throw new ArgumentNullException();
            var result = new List<Placement>();
            foreach (var region in regions)
            {
                var preset = catalog.presets.Single(p=>p.id==region.preset);
                var pool = (region.assets != null && region.assets.Length > 0 ? region.assets : preset.assets)
                    .Select(k=>catalog.assets.Single(a=>a.key==k)).ToArray();
                if(pool.Any(a=>a.needsCollider || a.blocksNavigation || !a.surfaces.Contains("Ground")))
                    throw new InvalidOperationException("Ground decorations must use nonblocking ground assets.");
                var random = new System.Random(region.seed);
                int target = region.count > 0 ? region.count : preset.count, made = 0;
                for(int attempt=0; attempt<target*100 && made<target; attempt++)
                {
                    Asset asset = Pick(pool,random);
                    float angle=(float)random.NextDouble()*Mathf.PI*2;
                    float distance=Mathf.Sqrt((float)random.NextDouble())*preset.radius*region.spread;
                    Vector2 p=region.center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*distance;
                    if(!probe(p,asset.footprintRadius,out var support) || Vector3.Angle(Vector3.up,support.Normal)>asset.maxSlopeDegrees) continue;
                    if(result.Any(old=>new Vector2(old.position.x-p.x,old.position.z-p.y).sqrMagnitude<
                        Mathf.Pow(old.radius+asset.footprintRadius+.025f,2))) continue;
                    float yaw=Mathf.Lerp(asset.yawDegrees.x,asset.yawDegrees.y,(float)random.NextDouble());
                    result.Add(new Placement {key=asset.key,prefab=asset.prefab,region=region.id,radius=asset.footprintRadius,
                        position=support.Point+support.Normal*asset.surfaceOffset,
                        rotation=Quaternion.FromToRotation(Vector3.up,support.Normal)*Quaternion.Euler(0,yaw,0)});
                    made++;
                }
            }
            return result;
        }
        static Asset Pick(Asset[] pool,System.Random random)
        {
            float value=(float)random.NextDouble()*pool.Sum(a=>Mathf.Max(.001f,a.weight));
            foreach(var asset in pool) {value-=Mathf.Max(.001f,asset.weight);if(value<=0)return asset;}
            return pool[pool.Length-1];
        }
    }
}
