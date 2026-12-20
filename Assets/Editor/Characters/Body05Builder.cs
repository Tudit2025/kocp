using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kocp.Characters.Editor
{
    // Independent authoring body. Does not replace the gameplay character/catalog.
    public static class Body05Builder
    {
        const string Art = "Assets/Art/Characters/Body05";
        const string Skin = "Assets/Art/PixelMaterials/Materials/Character/M_Skin_Medium.mat";
        [Serializable] public sealed class Weight { public int[] indices; public float[] weights; }
        [Serializable] public sealed class Bone { public string name, parent, human; public Vector3 position; }
        [Serializable] public sealed class Source
        {
            public string name;
            public Vector3[] positions, normals;
            public Vector2[] uv;
            public int[] triangles;
            public Weight[] skin;
            public Bone[] bones;
        }
        [Serializable] public sealed class Report
        {
            public int vertices, triangles, bones, materialSlots, maxInfluences, gripChannels, gripFramesPerChannel;
            public float height, bindPoseMaxError;
            public bool humanoidAvatarValid, posedVerticesFinite, gripFramesValid;
            public string prefab, shader;
        }

        [MenuItem("Tools/KOCP/Characters/Build Body 05 Authoring Prefab")]
        public static void Build()
        {
            var source = JsonUtility.FromJson<Source>(File.ReadAllText("Tools/CharacterBody05/body.json"));
            if (source.name != "Body05" || source.positions.Length != source.skin.Length || source.bones.Length != 22 || source.triangles.Length / 3 > 3600)
                throw new InvalidDataException("Unexpected Body05 source format.");
            Directory.CreateDirectory(Art);
            AssetDatabase.Refresh();
            var material = AssetDatabase.LoadAssetAtPath<Material>(Skin);
            if (!material || material.shader.name != "KOCP/Character Pixel Surface")
                throw new InvalidOperationException("Build the shared character pixel surfaces first.");
            var root = new GameObject("Body05");
            try
            {
                var byName = new Dictionary<string, Transform>();
                var bones = new Transform[source.bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    var definition = source.bones[i];
                    var bone = new GameObject(definition.name).transform;
                    bone.SetParent(string.IsNullOrEmpty(definition.parent) ? root.transform : byName[definition.parent], false);
                    bone.position = definition.position;
                    byName.Add(definition.name, bone); bones[i] = bone;
                }
                var weights = new BoneWeight[source.skin.Length];
                for (int i = 0; i < weights.Length; i++)
                {
                    var w = source.skin[i];
                    if (w.indices.Length != 4 || w.weights.Length != 4 || w.weights[3] != 0 || Mathf.Abs(w.weights.Sum() - 1f) > .00001f)
                        throw new InvalidDataException("Invalid Body05 skin weights.");
                    if (w.indices.Any(v => v < 0 || v >= bones.Length) || w.weights.Any(v => v < 0 || !float.IsFinite(v)))
                        throw new InvalidDataException("Out-of-range Body05 skin influence.");
                    weights[i] = new BoneWeight { boneIndex0 = w.indices[0], boneIndex1 = w.indices[1], boneIndex2 = w.indices[2], boneIndex3 = w.indices[3],
                        weight0 = w.weights[0], weight1 = w.weights[1], weight2 = w.weights[2], weight3 = w.weights[3] };
                }
                var mesh = new Mesh { name = "Body05_Mesh", vertices = source.positions, normals = source.normals, uv = source.uv,
                    triangles = source.triangles, boneWeights = weights,
                    bindposes = bones.Select(b => b.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray() };
                mesh.RecalculateBounds(); mesh.RecalculateTangents();
                mesh.SetUVs(1, new List<Vector3>(source.positions)); mesh.SetUVs(2, new List<Vector3>(source.normals));
                Kocp.ProceduralAnimation.Editor.HandCurlAuthoring.Build(mesh, bones);
                ValidateGripFrames(mesh);
                mesh = Save(mesh, Art + "/Body05_Mesh.asset");
                var renderer = new GameObject("BodySurface").AddComponent<SkinnedMeshRenderer>();
                renderer.transform.SetParent(root.transform, false);
                renderer.sharedMesh = mesh; renderer.sharedMaterial = material;
                renderer.bones = bones; renderer.rootBone = byName["Hips"]; renderer.quality = SkinQuality.Bone4;
                renderer.localBounds = new Bounds(new Vector3(0, .95f, 0), new Vector3(2.2f, 2.1f, 1.2f));
                var human = new List<HumanBone>();
                void Map(string target, string sourceName) => human.Add(new HumanBone { humanName = target, boneName = sourceName,
                    limit = new HumanLimit { useDefaultValues = true } });
                foreach (var bone in source.bones) if (!string.IsNullOrEmpty(bone.human)) Map(bone.human, bone.name);
                var skeleton = root.GetComponentsInChildren<Transform>().Where(t => t != renderer.transform).Select(t => new SkeletonBone
                { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray();
                var avatar = AvatarBuilder.BuildHumanAvatar(root, new HumanDescription { human = human.ToArray(), skeleton = skeleton,
                    upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f, armStretch = .05f, legStretch = .05f });
                if (!avatar.isValid || !avatar.isHuman) throw new InvalidDataException("Unity rejected the Body05 Humanoid Avatar.");
                avatar.name = "Body05_Avatar"; avatar = Save(avatar, Art + "/Body05_Avatar.asset");
                var animator = root.AddComponent<Animator>(); animator.avatar = avatar; animator.applyRootMotion = false;
                var baked = new Mesh();
                renderer.BakeMesh(baked);
                float error = 0;
                var bakedPositions = baked.vertices;
                if (bakedPositions.Length != source.positions.Length) throw new InvalidDataException("Body05 baked vertex count differs.");
                for (int i = 0; i < source.positions.Length; i++) error = Mathf.Max(error, Vector3.Distance(bakedPositions[i], source.positions[i]));
                if (error > .00002f) throw new InvalidDataException("Body05 rest skin differs from the source.");
                byName["UpperArm_L"].localRotation = Quaternion.Euler(0, 0, 35);
                byName["UpperArm_R"].localRotation = Quaternion.Euler(0, 0, -35);
                renderer.BakeMesh(baked);
                bool finite = baked.vertices.All(v => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z));
                if (!finite) throw new InvalidDataException("Body05 posed skin has invalid vertices.");
                foreach (string side in new[] { "L", "R" })
                {
                    byName["UpperArm_" + side].localRotation = Quaternion.identity;
                    byName["LowerArm_" + side].localRotation = Quaternion.Euler(0, side == "L" ? -85 : 85, 0);
                    byName["UpperLeg_" + side].localRotation = Quaternion.Euler(-40, 0, 0);
                    byName["LowerLeg_" + side].localRotation = Quaternion.Euler(80, 0, 0);
                }
                for (int frame = 0; frame <= 4; frame++)
                {
                    renderer.SetBlendShapeWeight(0, frame * 25); renderer.SetBlendShapeWeight(1, frame * 25);
                    renderer.BakeMesh(baked);
                    if (!baked.vertices.All(v => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z)))
                        throw new InvalidDataException("Body05 bent/curled skin has invalid vertices.");
                }
                foreach (var bone in bones) bone.localRotation = Quaternion.identity;
                renderer.SetBlendShapeWeight(0, 0); renderer.SetBlendShapeWeight(1, 0);
                Object.DestroyImmediate(baked);
                string path = Art + "/Body05.prefab";
                if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException("Body05 prefab was not saved.");
                AssetDatabase.SaveAssets();
                Directory.CreateDirectory("output/character-body05");
                File.WriteAllText("output/character-body05/unity-report.json", JsonUtility.ToJson(new Report
                { vertices = mesh.vertexCount, triangles = mesh.triangles.Length / 3, bones = bones.Length,
                    materialSlots = 1, maxInfluences = 3, gripChannels = mesh.blendShapeCount, gripFramesPerChannel = 4,
                    gripFramesValid = true, shader = material.shader.name, height = mesh.bounds.size.y,
                    bindPoseMaxError = error, humanoidAvatarValid = true, posedVerticesFinite = finite, prefab = path }, true));
                Debug.Log("BODY05_BUILD_OK");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void ValidateGripFrames(Mesh mesh)
        {
            if (mesh.blendShapeCount != 2) throw new InvalidDataException("Body05 requires two grip channels.");
            foreach (string name in new[] { "GripCurl_L", "GripCurl_R" })
            {
                int index = mesh.GetBlendShapeIndex(name);
                if (index < 0 || mesh.GetBlendShapeFrameCount(index) != 4) throw new InvalidDataException("Missing progressive grip frames.");
                float previous = 0;
                for (int frame = 0; frame < 4; frame++)
                {
                    var delta = new Vector3[mesh.vertexCount]; mesh.GetBlendShapeFrameVertices(index, frame, delta, null, null);
                    float extent = delta.Max(v => v.magnitude);
                    if (mesh.GetBlendShapeFrameWeight(index, frame) != (frame + 1) * 25 || extent <= previous || extent > .3f ||
                        delta.Any(v => !float.IsFinite(v.x) || !float.IsFinite(v.y) || !float.IsFinite(v.z)))
                        throw new InvalidDataException("Invalid progressive grip deformation.");
                    previous = extent;
                }
            }
        }

        static T Save<T>(T value, string path) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!existing) { AssetDatabase.CreateAsset(value, path); return value; }
            if (value is Mesh source && existing is Mesh target)
            {
                target.Clear(false); target.indexFormat=source.indexFormat;
                target.vertices=source.vertices;target.normals=source.normals;target.tangents=source.tangents;
                for(int channel=0;channel<3;channel++){var uv=new List<Vector3>();source.GetUVs(channel,uv);if(uv.Count>0)target.SetUVs(channel,uv);}
                target.boneWeights=source.boneWeights;target.bindposes=source.bindposes;target.subMeshCount=source.subMeshCount;
                for(int i=0;i<source.subMeshCount;i++)target.SetTriangles(source.GetTriangles(i),i,false);
                target.ClearBlendShapes();
                var dp=new Vector3[source.vertexCount];var dn=new Vector3[source.vertexCount];var dt=new Vector3[source.vertexCount];
                for(int shape=0;shape<source.blendShapeCount;shape++)for(int frame=0;frame<source.GetBlendShapeFrameCount(shape);frame++)
                {source.GetBlendShapeFrameVertices(shape,frame,dp,dn,dt);target.AddBlendShapeFrame(source.GetBlendShapeName(shape),source.GetBlendShapeFrameWeight(shape,frame),dp,dn,dt);}
                target.bounds=source.bounds;
            }
            else EditorUtility.CopySerialized(value, existing);
            Object.DestroyImmediate(value);
            EditorUtility.SetDirty(existing); return existing;
        }

        public static void BuildBatch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
