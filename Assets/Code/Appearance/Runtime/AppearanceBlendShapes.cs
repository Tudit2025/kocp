using System;
using UnityEngine;

namespace Kocp.Appearance
{
    // Runs only during authoring or an outfit cache miss. Added clothing vertices
    // have source index -1 and remain unaffected by the body's hand shapes.
    public static class AppearanceBlendShapes
    {
        public static void Copy(Mesh source, Mesh destination, int[] sourceVertices = null)
        {
            if (source == destination) throw new ArgumentException("Copy blend shapes into a separate mesh.");
            int count = destination.vertexCount;
            if (sourceVertices != null && sourceVertices.Length != count)
                throw new ArgumentException("Blend shape mapping must cover every destination vertex.");
            if (sourceVertices == null && source.vertexCount != count)
                throw new ArgumentException("Meshes with different topology require a vertex mapping.");
            destination.ClearBlendShapes();
            if (source.blendShapeCount == 0) return;
            var p = new Vector3[source.vertexCount]; var n = new Vector3[p.Length]; var t = new Vector3[p.Length];
            var dp = new Vector3[count]; var dn = new Vector3[count]; var dt = new Vector3[count];
            for (int shape = 0; shape < source.blendShapeCount; shape++)
            for (int frame = 0; frame < source.GetBlendShapeFrameCount(shape); frame++)
            {
                source.GetBlendShapeFrameVertices(shape, frame, p, n, t);
                for (int i = 0; i < count; i++)
                {
                    int index = sourceVertices == null ? i : sourceVertices[i];
                    dp[i] = index < 0 ? Vector3.zero : p[index];
                    dn[i] = index < 0 ? Vector3.zero : n[index];
                    dt[i] = index < 0 ? Vector3.zero : t[index];
                }
                destination.AddBlendShapeFrame(source.GetBlendShapeName(shape), source.GetBlendShapeFrameWeight(shape, frame), dp, dn, dt);
            }
        }
    }
}
