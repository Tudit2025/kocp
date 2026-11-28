using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Kocp.ProceduralAnimation.Editor
{
    // Prototype02's connected mitten topology has no finger bones. Author progressive shapes
    // once; the normal pose sink controls them without changing the skeleton or triangle count.
    public static class HandCurlAuthoring
    {
        const string Prototype = "Assets/Art/Characters/Prototype02/Prototype02.prefab";
        sealed class Frame
        {
            public string Name; public float Weight; public Vector3[] Vertices, Normals, Tangents;
        }
        [MenuItem("Tools/KOCP/Animation/Build Prototype02 Hand Shapes")]
        public static void BuildPrototype()
        {
            var skin = AssetDatabase.LoadAssetAtPath<GameObject>(Prototype).GetComponentInChildren<SkinnedMeshRenderer>();
            Build(skin.sharedMesh, skin.bones);
            EditorUtility.SetDirty(skin.sharedMesh); AssetDatabase.SaveAssets();
        }
        public static void BuildBatch()
        {
            try { BuildPrototype(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        public static void Build(Mesh mesh, Transform[] bones)
        {
            int left = Array.FindIndex(bones, t => t.name == "Hand_L");
            int right = Array.FindIndex(bones, t => t.name == "Hand_R");
            int lowerLeft = Array.FindIndex(bones, t => t.name == "LowerArm_L");
            int lowerRight = Array.FindIndex(bones, t => t.name == "LowerArm_R");
            if (Mathf.Min(left, right, lowerLeft, lowerRight) < 0)
                throw new ArgumentException("Prototype02 hand and forearm bones are required.");
            int count = mesh.vertexCount;
            var retained = new List<Frame>();
            for (int shape = 0; shape < mesh.blendShapeCount; shape++)
            {
                string name = mesh.GetBlendShapeName(shape);
                if (name == HandShapeChannels.LeftCurl || name == HandShapeChannels.RightCurl) continue;
                for (int f = 0; f < mesh.GetBlendShapeFrameCount(shape); f++)
                {
                    var frame = new Frame { Name = name, Weight = mesh.GetBlendShapeFrameWeight(shape, f),
                        Vertices = new Vector3[count], Normals = new Vector3[count], Tangents = new Vector3[count] };
                    mesh.GetBlendShapeFrameVertices(shape, f, frame.Vertices, frame.Normals, frame.Tangents);
                    retained.Add(frame);
                }
            }
            mesh.ClearBlendShapes();
            foreach (var frame in retained) mesh.AddBlendShapeFrame(frame.Name, frame.Weight, frame.Vertices, frame.Normals, frame.Tangents);
            AddHand(HandShapeChannels.LeftCurl, left, lowerLeft);
            AddHand(HandShapeChannels.RightCurl, right, lowerRight);

            void AddHand(string name, int hand, int lower)
            {
                Vector3 wrist = mesh.bindposes[hand].inverse.MultiplyPoint3x4(Vector3.zero);
                Vector3 elbow = mesh.bindposes[lower].inverse.MultiplyPoint3x4(Vector3.zero);
                Vector3 forward = (wrist - elbow).normalized;
                Quaternion basis = Quaternion.LookRotation(forward, Vector3.ProjectOnPlane(Vector3.up, forward));
                Quaternion inverse = Quaternion.Inverse(basis);
                var vertices = mesh.vertices; var normals = mesh.normals; var tangents = mesh.tangents; var weights = mesh.boneWeights;
                float scale = Vector3.Distance(wrist, elbow) / .25f;
                for (int frame = 1; frame <= 4; frame++)
                {
                    float curl = frame * .25f, angle = curl * 125 * Mathf.Deg2Rad;
                    var dv = new Vector3[count]; var dn = new Vector3[count]; var dt = new Vector3[count];
                    for (int v = 0; v < count; v++)
                    {
                        var w = weights[v];
                        float influence = (w.boneIndex0 == hand ? w.weight0 : 0) + (w.boneIndex1 == hand ? w.weight1 : 0) +
                            (w.boneIndex2 == hand ? w.weight2 : 0) + (w.boneIndex3 == hand ? w.weight3 : 0);
                        if (influence < .8f) continue;
                        Vector3 p = inverse * (vertices[v] - wrist) / scale, bent = p;
                        Quaternion rotation = Quaternion.identity;
                        const float pivot = .04f, length = .13f;
                        if (p.z > pivot)
                        {
                            float theta = Mathf.Clamp01((p.z - pivot) / length) * angle, radius = length / angle;
                            rotation = Quaternion.AngleAxis(theta * Mathf.Rad2Deg, Vector3.right);
                            bent = new Vector3(p.x, -(1 - Mathf.Cos(theta)) * radius, pivot + Mathf.Sin(theta) * radius) + rotation * new Vector3(0, p.y, 0);
                        }
                        else if (Mathf.Abs(p.x) > .052f && p.z > 0)
                        {
                            Vector3 thumbBase = new Vector3(Mathf.Sign(p.x) * .035f, 0, .025f);
                            rotation = Quaternion.AngleAxis(-Mathf.Sign(p.x) * curl * 40, Vector3.forward);
                            bent = thumbBase + rotation * (p - thumbBase);
                        }
                        dv[v] = basis * (bent - p) * scale;
                        Quaternion normalRotation = basis * rotation * inverse;
                        if (normals.Length == count) dn[v] = normalRotation * normals[v] - normals[v];
                        if (tangents.Length == count)
                        { Vector3 tangent = tangents[v]; dt[v] = normalRotation * tangent - tangent; }
                    }
                    mesh.AddBlendShapeFrame(name, curl * 100, dv, dn, dt);
                }
            }
        }
    }
}
