using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Scene-owned, bounded CPU thumbnails. Never changes importers or instantiates surface materials.
    public sealed class WeaponSurfaceColors : IDisposable
    {
        const int TextureLimit = 64, ThumbnailSize = 32;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), MainTex = Shader.PropertyToID("_MainTex");
        static readonly int BaseST = Shader.PropertyToID("_BaseMap_ST"), MainST = Shader.PropertyToID("_MainTex_ST");
        readonly Dictionary<Texture, Samples> textures = new Dictionary<Texture, Samples>();
        readonly Queue<Texture> order = new Queue<Texture>();
        readonly List<Material> materials = new List<Material>();
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        public int CachedTextures => textures.Count;

        sealed class Samples
        {
            public Color[] Pixels;
            public Color Average;
            public int Width, Height;
        }

        public Color Resolve(RaycastHit hit)
        {
            if (!hit.collider) return new Color(.5f, .46f, .4f);
            var source = Kocp.Spatial.WorldSpace.Source(hit.collider.transform);
            var collider = source.GetComponent<Collider>() ?? hit.collider;
            var point = Kocp.Spatial.WorldSpace.Nearest(source, source.position, hit.point);
            Renderer renderer = FindRenderer(collider, point);
            if (!renderer) return new Color(.5f, .46f, .4f);
            renderer.GetSharedMaterials(materials);
            if (materials.Count == 0) return Color.gray;
            int slot = 0;
            bool hasUV = false;
            if (hit.collider is MeshCollider meshCollider && meshCollider.sharedMesh && hit.triangleIndex >= 0)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter && filter.sharedMesh == meshCollider.sharedMesh)
                {
                    var mesh = meshCollider.sharedMesh;
                    int index = hit.triangleIndex * 3;
                    for (int i = 0; i < mesh.subMeshCount; i++)
                    {
                        var sub = mesh.GetSubMesh(i);
                        if (index >= sub.indexStart && index < sub.indexStart + sub.indexCount) { slot = i; break; }
                    }
                    hasUV = mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0);
                }
            }
            slot = Mathf.Min(slot, materials.Count - 1);
            Material material = materials[slot];
            if (!material) return Color.gray;
            // Per-material blocks replace renderer-wide blocks, as they do in Unity rendering.
            block.Clear(); renderer.GetPropertyBlock(block, slot);
            if (block.isEmpty) renderer.GetPropertyBlock(block);
            int colorId = material.HasProperty(BaseColor) ? BaseColor : ColorId;
            Color tint = block.HasColor(colorId) ? block.GetColor(colorId) : material.HasProperty(colorId) ? material.GetColor(colorId) : Color.white;
            int mapId = material.HasProperty(BaseMap) ? BaseMap : MainTex;
            Texture texture = block.HasTexture(mapId) ? block.GetTexture(mapId) : material.HasProperty(mapId) ? material.GetTexture(mapId) : null;
            if (texture)
            {
                Samples samples = GetSamples(texture);
                if (samples != null)
                {
                    Color sampled = samples.Average;
                    if (hasUV)
                    {
                        Vector2 uv = Vector2.Scale(hit.textureCoord, material.GetTextureScale(mapId)) + material.GetTextureOffset(mapId);
                        int stId = mapId == BaseMap ? BaseST : MainST;
                        if (block.HasVector(stId))
                        {
                            Vector4 st = block.GetVector(stId);
                            uv = Vector2.Scale(hit.textureCoord, new Vector2(st.x, st.y)) + new Vector2(st.z, st.w);
                        }
                        int x = Mathf.Min(samples.Width - 1, Mathf.FloorToInt(Wrap(uv.x, texture.wrapModeU) * samples.Width));
                        int y = Mathf.Min(samples.Height - 1, Mathf.FloorToInt(Wrap(uv.y, texture.wrapModeV) * samples.Height));
                        sampled = samples.Pixels[y * samples.Width + x];
                    }
                    tint *= sampled;
                }
            }
            tint.a = 1;
            return tint;
        }

        Renderer FindRenderer(Collider collider, Vector3 point)
        {
            var direct = collider.GetComponent<Renderer>();
            if (direct && !(direct is ParticleSystemRenderer)) return direct;
            var parent = collider.GetComponentInParent<Renderer>();
            if (parent && !(parent is ParticleSystemRenderer)) return parent;
            // Map props use a StaticCollision sibling of their material meshes.
            // Search the smallest containing branch, preferring a matching mesh over approximate bounds.
            Mesh collisionMesh = collider is MeshCollider meshCollider ? meshCollider.sharedMesh : null;
            for (Transform branch = collider.transform; branch; branch = branch.parent)
            {
                branch.GetComponentsInChildren(false, renderers);
                Renderer best = null; float distance = float.PositiveInfinity;
                foreach (var candidate in renderers)
                {
                    if (!candidate.enabled || candidate is ParticleSystemRenderer || candidate is LineRenderer) continue;
                    var filter = candidate.GetComponent<MeshFilter>();
                    if (collisionMesh && filter && filter.sharedMesh == collisionMesh) return candidate;
                    float next = (candidate.bounds.ClosestPoint(point) - point).sqrMagnitude;
                    if (next < distance) { best = candidate; distance = next; }
                }
                if (best) return best;
            }
            return null;
        }

        Samples GetSamples(Texture texture)
        {
            if (textures.TryGetValue(texture, out var cached)) return cached;
            int width = Mathf.Min(ThumbnailSize, texture.width), height = Mathf.Min(ThumbnailSize, texture.height);
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            Texture2D cpu = null;
            Samples samples = null;
            try
            {
                GL.sRGBWrite = false;
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                cpu = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
                cpu.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                var pixels = cpu.GetPixels();
                Color average = Color.clear;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (QualitySettings.activeColorSpace == ColorSpace.Linear) pixels[i] = pixels[i].gamma;
                    average += pixels[i];
                }
                samples = new Samples { Pixels = pixels, Average = average / pixels.Length, Width = width, Height = height };
            }
            finally
            {
                RenderTexture.active = previous; GL.sRGBWrite = previousSrgb;
                RenderTexture.ReleaseTemporary(target);
                if (cpu) { if (Application.isPlaying) UnityEngine.Object.Destroy(cpu); else UnityEngine.Object.DestroyImmediate(cpu); }
            }
            if (textures.Count >= TextureLimit) textures.Remove(order.Dequeue());
            textures.Add(texture, samples); order.Enqueue(texture);
            return samples;
        }

        static float Wrap(float value, TextureWrapMode mode)
        {
            if (mode == TextureWrapMode.Clamp) return Mathf.Clamp01(value);
            if (mode == TextureWrapMode.Mirror) return Mathf.PingPong(value, 1);
            if (mode == TextureWrapMode.MirrorOnce) return Mathf.Clamp01(Mathf.Abs(value));
            return Mathf.Repeat(value, 1);
        }

        public void Dispose() { textures.Clear(); order.Clear(); materials.Clear(); renderers.Clear(); }
    }
}
