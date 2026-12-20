using System;
using UnityEngine;

namespace Kocp.MapProps.Editor
{
    public static partial class ScenePropRecipes
    {
        static float Range(System.Random random, float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

        static void Branch(Vector3 start, Vector3 end, float radius, float tip, bool solid = false)
        {
            Vector3 direction = end - start;
            using (g.Transform(start, Quaternion.FromToRotation(Vector3.up, direction).eulerAngles))
                g.Cylinder(Vector3.zero, radius, direction.magnitude, "Bark_Brown", 8, tip, solid);
        }

        static void LeafSpray(Vector3 center, Vector3 size, int count, System.Random random)
        {
            // Individual folded leaves create real silhouette gaps and contact shadows.
            // The paired back face keeps foliage visible from high gameplay cameras.
            for (int k = 0; k < count; k++)
            {
                float azimuth = Range(random, 0, Mathf.PI * 2), y = Range(random, -1, 1);
                float r = Mathf.Sqrt(1 - y * y) * Mathf.Pow(Range(random, .05f, 1), .3333f);
                Vector3 offset = Vector3.Scale(new Vector3(Mathf.Cos(azimuth) * r, y, Mathf.Sin(azimuth) * r), size * .5f);
                float length = Range(random, .10f, .19f), width = length * Range(random, .43f, .68f);
                Quaternion rotation = Quaternion.Euler(Range(random, -55, 55), Range(random, 0, 360), Range(random, -40, 40));
                Vector3[] vertices = {
                    new Vector3(0, 0, -length * .5f), new Vector3(-width * .5f, 0, -length * .10f),
                    new Vector3(-width * .32f, .008f, length * .27f), new Vector3(0, .012f, length * .5f),
                    new Vector3(width * .32f, .008f, length * .27f), new Vector3(width * .5f, 0, -length * .10f),
                    new Vector3(0, .016f, 0)
                };
                for (int j = 0; j < vertices.Length; j++) vertices[j] = center + offset + rotation * vertices[j];
                int[] triangles = new int[36];
                for (int j = 0; j < 6; j++)
                {
                    int next = (j + 1) % 6;
                    triangles[j * 6] = j; triangles[j * 6 + 1] = 6; triangles[j * 6 + 2] = next;
                    triangles[j * 6 + 3] = next; triangles[j * 6 + 4] = 6; triangles[j * 6 + 5] = j;
                }
                string material = y < -.4f ? "Foliage_Deep" : random.Next(6) == 0 ? "Foliage_YellowGreen" : Leaf;
                g.Raw(vertices, triangles, material, false);
            }
        }

        static void NaturalTree(float height, float width, bool tall, bool spreading)
        {
            var random = new System.Random(7919 + Mathf.RoundToInt(height * 100) + (tall ? 37 : spreading ? 81 : 0));
            float trunkRadius = height * .038f;
            Vector3 previous = Vector3.zero;
            for (int k = 0; k < 5; k++)
            {
                float t = (k + 1) / 5f;
                Vector3 next = new Vector3(Mathf.Sin(t * 3) * height * .022f, height * .78f * t, Mathf.Sin(t * 5) * height * .014f);
                Branch(previous, next, trunkRadius * (1 - k * .15f), trunkRadius * (1 - (k + 1) * .15f), true);
                previous = next;
            }
            for (int k = 0; k < 6; k++)
            {
                float angle = k * 2.39996f;
                Vector3 end = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * height * Range(random, .09f, .15f);
                Branch(new Vector3(0, height * .055f, 0), end + Vector3.up * .018f, trunkRadius * .42f, .015f, true);
            }
            int boughs = tall ? 16 : 13;
            for (int k = 0; k < boughs; k++)
            {
                float t = k / (float)(boughs - 1), angle = k * 2.39996f + .3f;
                float reach = width * (spreading ? .65f : .45f) * (tall ? 1 - t * .78f : Mathf.Sin(.45f + t * 2.3f));
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 start = new Vector3(.03f, height * (.36f + t * .4f), 0);
                Vector3 fork = start + radial * reach * .58f + Vector3.up * height * .09f;
                Vector3 tip = start + radial * reach + Vector3.up * height * (tall ? .06f : .15f);
                Branch(start, fork, trunkRadius * .45f * (1 - t * .65f), .022f);
                Branch(fork, tip, .023f, .006f);
                for (int twig = 0; twig < 3; twig++)
                {
                    Vector3 side = Quaternion.Euler(0, (twig - 1) * 42, 0) * radial;
                    Vector3 leafCenter = Vector3.Lerp(fork, tip, .45f + twig * .24f)
                        + side * reach * .24f + Vector3.up * Range(random, -.1f, .16f);
                    Branch(fork, leafCenter, .013f, .003f);
                    LeafSpray(leafCenter, new Vector3(width * .42f, height * .18f, width * .42f), 64, random);
                }
            }
            LeafSpray(previous + Vector3.up * height * .06f, new Vector3(width * .5f, height * .23f, width * .5f), 160, random);
        }

        static void NaturalBush(float width, float height, float depth, int seed)
        {
            var random = new System.Random(seed);
            for (int i = 0; i < 7; i++)
            {
                float angle = i * 2.39996f;
                Vector3 center = new Vector3(Mathf.Cos(angle) * width * .23f, height * Range(random, .4f, .72f), Mathf.Sin(angle) * depth * .23f);
                Branch(new Vector3(0, .03f, 0), center, .018f, .004f);
                LeafSpray(center, new Vector3(width * .7f, height * .6f, depth * .7f), 95, random);
            }
        }
    }
}
