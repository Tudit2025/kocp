using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kocp.CharacterPrototype.Editor
{
    /// <summary>Builds the generated mannequin as native Unity assets. Never edits an existing scene.</summary>
    public static class CharacterPrototypeBuilder
    {
        static string Output = "Assets/Art/Characters/Prototype03";

        [Serializable] public class Skin { public int[] indices; public float[] weights; }
        [Serializable] public class Bone { public string name, parent, human; public Vector3 position; }
        [Serializable] public class Source
        {
            public string name, outputFolder;
            public int triangleBudget;
            public string sharedMaterial;
            public bool metricUV, handShapes;
            public Vector3 materialColor;
            public Vector3[] positions, cornerNormals;
            public int[] triangles;
            public Skin[] skin;
            public Bone[] bones, sockets;
        }
        [Serializable] public class Validation
        {
            public int triangles, renderVertices, skeletonNodes, maxInfluences;
            public bool humanoidAvatarValid, bakedBindPoseMatchesSource, posedMeshFinite;
            public string materialShader, uv, prefab;
            public float bindPoseMaxError;
            public int triangleBudget, blendShapes, skinRenderers, materialSlots;
            public bool metricUVValid, handShapesValid;
            public string sharedMaterial;
        }

        [MenuItem("Tools/KOCP/Characters/Rebuild Prototype 03")]
        public static void BuildPrototype03()
        {
            BuildInternal(Path.Combine(Directory.GetCurrentDirectory(), "Tools/CharacterPrototype03/mesh.json"));
        }

        static void BuildInternal(string requestedSource)
        {
            if (!Application.isBatchMode && string.IsNullOrEmpty(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path))
                throw new InvalidOperationException("Save the current untitled scene before building the separate prototype preview scene.");
            string sourceFile = requestedSource ?? Path.Combine(Directory.GetCurrentDirectory(), "Tools/CharacterPrototype03/mesh.json");
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-characterPrototypeSource") sourceFile = args[i + 1];
            Source source = JsonUtility.FromJson<Source>(File.ReadAllText(sourceFile));
            Output = string.IsNullOrEmpty(source.outputFolder) ? "Assets/Art/Characters/Prototype03" : source.outputFolder;
            if (source.name != "Prototype03") throw new InvalidDataException("Only the current Prototype03 body may be authored into Assets.");
            if (!Output.StartsWith("Assets/Art/Characters/", StringComparison.Ordinal) || Output.Contains(".."))
                throw new InvalidDataException("Character output must stay inside Assets/Art/Characters.");
            int budget = source.triangleBudget > 0 ? source.triangleBudget : 1000;
            if (budget > 20000 || source.triangles.Length % 3 != 0 || source.triangles.Length / 3 > budget)
                throw new InvalidDataException("The prototype exceeds its declared triangle budget: " + budget);
            if (source.bones.Length != 22 || source.skin.Length != source.positions.Length)
                throw new InvalidDataException("Invalid skeleton or skin data.");
            Directory.CreateDirectory(Output + "/Preview");
            AssetDatabase.Refresh();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP Lit is required by this project.");
            Color color = source.materialColor == Vector3.zero ? new Color(.57f, .65f, .66f) :
                new Color(source.materialColor.x, source.materialColor.y, source.materialColor.z);
            Material material;
            if (!string.IsNullOrEmpty(source.sharedMaterial))
            {
                if (!source.sharedMaterial.StartsWith("Assets/Art/PixelMaterials/Materials/", StringComparison.Ordinal) || source.sharedMaterial.Contains(".."))
                    throw new InvalidDataException("Shared material must come from the project material library.");
                material = AssetDatabase.LoadAssetAtPath<Material>(source.sharedMaterial);
                if (!material || material.shader.name != "KOCP/Character Flat Skin")
                    throw new InvalidDataException("The existing shared flat skin material is required.");
            }
            else material = SaveMaterial(Output + "/M_PrototypeClay.mat", shader, color);
            Material floor = SaveMaterial(Output + "/Preview/M_PreviewFloor.mat", shader, new Color(.24f, .29f, .29f));
            var root = new GameObject(source.name);
            try
            {
                var byName = new Dictionary<string, Transform>();
                var bones = new Transform[source.bones.Length];
                for (int i = 0; i < source.bones.Length; i++)
                {
                    Bone def = source.bones[i];
                    Transform t = new GameObject(def.name).transform;
                    t.SetParent(string.IsNullOrEmpty(def.parent) ? root.transform : byName[def.parent], false);
                    t.position = def.position;
                    bones[i] = t;
                    byName.Add(def.name, t);
                }
                Mesh mesh = BuildMesh(source, bones, root.transform);
                if (source.handShapes) Kocp.ProceduralAnimation.Editor.HandCurlAuthoring.Build(mesh, bones);
                mesh = SaveAsset(mesh, Output + "/" + source.name + "_Mesh.asset");
                var body = new GameObject("Body");
                body.transform.SetParent(root.transform, false);
                var renderer = body.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh;
                renderer.bones = bones;
                renderer.rootBone = byName["Hips"];
                renderer.sharedMaterial = material;
                renderer.quality = SkinQuality.Bone4;
                renderer.localBounds = new Bounds(new Vector3(0, .9f, 0), new Vector3(2.5f, 2.4f, 1.8f));
                renderer.updateWhenOffscreen = false;

                Avatar avatar = MakeAvatar(root, source, bones);
                if (!avatar.isValid || !avatar.isHuman)
                    throw new InvalidDataException("Unity rejected the Humanoid Avatar.");
                avatar.name = source.name + "_Avatar";
                avatar = SaveAsset(avatar, Output + "/" + source.name + "_Avatar.asset");
                Animator animator = root.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                if (source.sockets != null)
                {
                    foreach (Bone socket in source.sockets)
                        AddSocket(byName[socket.parent], socket.name, socket.position);
                }
                else
                {
                    AddSocket(byName["Hand_L"], "Socket_Hand_L", new Vector3(.065f, 0, .025f));
                    AddSocket(byName["Hand_R"], "Socket_Hand_R", new Vector3(-.065f, 0, .025f));
                    AddSocket(byName["Chest"], "Socket_Back", new Vector3(0, .055f, -.16f));
                    AddSocket(byName["Hips"], "Socket_Hip_L", new Vector3(.225f, .025f, 0));
                    AddSocket(byName["Hips"], "Socket_Hip_R", new Vector3(-.225f, .025f, 0));
                }

                var baked = new Mesh();
                renderer.BakeMesh(baked);
                Vector3[] actual = baked.vertices;
                Vector3[] expected = mesh.vertices;
                float error = 0;
                if (actual.Length != expected.Length) throw new InvalidDataException("BakeMesh vertex count mismatch.");
                for (int i = 0; i < actual.Length; i++) error = Mathf.Max(error, Vector3.Distance(actual[i], expected[i]));
                Object.DestroyImmediate(baked);

                bool handShapesValid = !source.handShapes || ValidateHandShapes(mesh);
                bool metricUVValid = !source.metricUV || ValidateMetricUV(mesh);
                if (error > .0001f) throw new InvalidDataException("Bind pose mismatch: " + error);
                string prefabPath = Output + "/" + source.name + ".prefab";
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                if (!prefab) throw new IOException("Could not save mannequin prefab.");

                Pose(root, true);
                baked = new Mesh();
                renderer.BakeMesh(baked);
                foreach (Vector3 p in baked.vertices)
                    if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) ||
                        float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z))
                        throw new InvalidDataException("Nonfinite posed mesh.");
                Object.DestroyImmediate(baked);

                var report = new Validation
                {
                    triangles = mesh.triangles.Length / 3, renderVertices = mesh.vertexCount,
                    skeletonNodes = bones.Length, maxInfluences = source.skin.Max(s => s.indices.Length),
                    humanoidAvatarValid = avatar.isValid && avatar.isHuman,
                    bakedBindPoseMatchesSource = error <= .0001f, bindPoseMaxError = error,
                    posedMeshFinite = true, materialShader = material.shader.name,
                    uv = source.metricUV ? "UV0: metric per-triangle projection; shared tiling materials." : "UV0: separate padded triangle islands; suitable for flat prototype material.",
                    prefab = prefabPath, triangleBudget = budget, blendShapes = mesh.blendShapeCount,
                    skinRenderers = root.GetComponentsInChildren<SkinnedMeshRenderer>().Length,
                    materialSlots = renderer.sharedMaterials.Length, metricUVValid = metricUVValid,
                    handShapesValid = handShapesValid, sharedMaterial = AssetDatabase.GetAssetPath(material)
                };
                File.WriteAllText(Output + "/UnityValidation.json", JsonUtility.ToJson(report, true) + "\n");
                BuildPreview(prefab, floor, source.metricUV);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("CHARACTER_PROTOTYPE_OK: " + report.triangles + " triangles, valid Humanoid Avatar, bind error " + error);
            }
            finally { Object.DestroyImmediate(root); }
        }

        public static void BuildBatch()
        {
            try { BuildPrototype03(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static Mesh BuildMesh(Source source, Transform[] bones, Transform root)
        {
            int count = source.triangles.Length;
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            var weights = new BoneWeight[count];
            var indices = new int[count];
            int cells = Mathf.CeilToInt(Mathf.Sqrt(count / 3f));
            for (int i = 0; i < count; i += 3)
            {
                Vector3 a = source.positions[source.triangles[i]];
                Vector3 b = source.positions[source.triangles[i + 1]];
                Vector3 c = source.positions[source.triangles[i + 2]];
                Vector3 cross = Vector3.Cross(b - a, c - a);
                if (cross.magnitude < 1e-12f) throw new InvalidDataException("Degenerate source triangle.");
                // Vector3.normalized treats tiny but valid finger triangles as zero.
                Vector3 normal = cross / cross.magnitude;
                bool arm = Mathf.Abs((a.x + b.x + c.x) / 3) > .20f && (a.y + b.y + c.y) / 3 > 1.3f;
                Vector3 reference = arm ? Vector3.right : Vector3.up;
                if (Mathf.Abs(Vector3.Dot(reference, normal)) > .95f) reference = Vector3.forward;
                Vector3 metricU = Vector3.Cross(reference, normal).normalized, metricV = Vector3.Cross(normal, metricU);
                int face = i / 3;
                Vector2 cell = new Vector2(face % cells, face / cells);
                for (int corner = 0; corner < 3; corner++)
                {
                    int index = i + corner;
                    int sourceIndex = source.triangles[index];
                    positions[index] = source.positions[sourceIndex];
                    normals[index] = source.cornerNormals != null && source.cornerNormals.Length == count ?
                        source.cornerNormals[index].normalized : normal;
                    indices[index] = index;
                    Vector2 offset = corner == 0 ? new Vector2(.12f, .12f) :
                        corner == 1 ? new Vector2(.88f, .12f) : new Vector2(.12f, .88f);
                    uv[index] = source.metricUV ? new Vector2(Vector3.Dot(positions[index], metricU), Vector3.Dot(positions[index], metricV)) : (cell + offset) / cells;
                    Skin skin = source.skin[sourceIndex];
                    if (skin.indices.Length == 0 || skin.indices.Length > 3 || skin.indices.Length != skin.weights.Length ||
                        skin.indices.Any(k => k < 0 || k >= bones.Length) || skin.weights.Any(w => w < 0 || float.IsNaN(w) || float.IsInfinity(w)) ||
                        Mathf.Abs(skin.weights.Sum() - 1) > .0001f)
                        throw new InvalidDataException("Invalid bone weights.");
                    var weight = new BoneWeight();
                    for (int k = 0; k < skin.indices.Length; k++)
                    {
                        switch (k)
                        {
                            case 0: weight.boneIndex0 = skin.indices[k]; weight.weight0 = skin.weights[k]; break;
                            case 1: weight.boneIndex1 = skin.indices[k]; weight.weight1 = skin.weights[k]; break;
                            case 2: weight.boneIndex2 = skin.indices[k]; weight.weight2 = skin.weights[k]; break;
                            case 3: weight.boneIndex3 = skin.indices[k]; weight.weight3 = skin.weights[k]; break;
                        }
                    }
                    weights[index] = weight;
                }
            }
            var mesh = new Mesh { name = source.name + "_Mesh", indexFormat = IndexFormat.UInt16 };
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.boneWeights = weights;
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * root.localToWorldMatrix).ToArray();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        static bool ValidateMetricUV(Mesh mesh)
        {
            var v = mesh.vertices; var uv = mesh.uv; var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3) for (int k = 0; k < 3; k++)
            {
                int a = t[i + k], b = t[i + (k + 1) % 3];
                if (Mathf.Abs(Vector3.Distance(v[a], v[b]) - Vector2.Distance(uv[a], uv[b])) > .00001f)
                    throw new InvalidDataException("Metric UV edge length mismatch.");
            }
            return true;
        }

        static bool ValidateHandShapes(Mesh mesh)
        {
            string[] channels = { Kocp.ProceduralAnimation.HandShapeChannels.LeftCurl,
                Kocp.ProceduralAnimation.HandShapeChannels.RightCurl };
            var v = mesh.vertices;
            for (int side = 0; side < 2; side++)
            {
                int shape = mesh.GetBlendShapeIndex(channels[side]);
                if (shape < 0 || mesh.GetBlendShapeFrameCount(shape) != 4) throw new InvalidDataException("Missing hand curl frames.");
                var delta = new Vector3[v.Length]; var normals = new Vector3[v.Length]; var tangents = new Vector3[v.Length];
                float max = 0;
                for (int frame = 0; frame < 4; frame++)
                {
                    mesh.GetBlendShapeFrameVertices(shape, frame, delta, normals, tangents);
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (float.IsNaN(delta[i].sqrMagnitude) || float.IsInfinity(delta[i].sqrMagnitude))
                            throw new InvalidDataException("Nonfinite hand shape.");
                        if ((side == 0 ? v[i].x < 0 : v[i].x > 0) && delta[i].sqrMagnitude > 1e-12f)
                            throw new InvalidDataException("Hand shape changes the opposite hand.");
                        max = Mathf.Max(max, delta[i].magnitude);
                    }
                }
                if (max < .01f) throw new InvalidDataException("Hand shape has no meaningful deformation.");
            }
            return true;
        }

        static Avatar MakeAvatar(GameObject root, Source source, Transform[] bones)
        {
            var skeleton = new List<SkeletonBone>
            {
                new SkeletonBone { name = root.name, position = Vector3.zero, rotation = Quaternion.identity, scale = Vector3.one }
            };
            skeleton.AddRange(bones.Select(b => new SkeletonBone
            {
                name = b.name, position = b.localPosition, rotation = b.localRotation, scale = b.localScale
            }));
            var description = new HumanDescription
            {
                human = source.bones.Where(b => !string.IsNullOrEmpty(b.human)).Select(b => new HumanBone
                {
                    boneName = b.name, humanName = b.human, limit = new HumanLimit { useDefaultValues = true }
                }).ToArray(),
                skeleton = skeleton.ToArray(), upperArmTwist = .5f, lowerArmTwist = .5f,
                upperLegTwist = .5f, lowerLegTwist = .5f, armStretch = .05f,
                legStretch = .05f, feetSpacing = 0, hasTranslationDoF = false
            };
            return AvatarBuilder.BuildHumanAvatar(root, description);
        }

        static void AddSocket(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
        }

        static Material SaveMaterial(string path, Shader shader, Color color)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .15f);
            material.SetFloat("_Metallic", 0);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static T SaveAsset<T>(T created, string path) where T : Object
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(created, existing);
                Object.DestroyImmediate(created);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        static void Pose(GameObject root, bool stress)
        {
            var bones = root.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
            SetRotation(bones["UpperArm_L"], 0, 0, stress ? -42 : -72);
            SetRotation(bones["UpperArm_R"], 0, 0, stress ? 55 : 72);
            SetRotation(bones["LowerArm_L"], 0, stress ? -90 : -12, 0);
            SetRotation(bones["LowerArm_R"], 0, stress ? 75 : 12, 0);
            if (stress)
            {
                SetRotation(bones["UpperLeg_L"], -35, 0, 0);
                SetRotation(bones["LowerLeg_L"], 65, 0, 0);
                SetRotation(bones["UpperLeg_R"], 12, 0, 0);
                SetRotation(bones["LowerLeg_R"], 15, 0, 0);
            }
        }

        static void SetRotation(Transform t, float x, float y, float z)
        {
            t.localRotation = Quaternion.AngleAxis(z, Vector3.forward) *
                Quaternion.AngleAxis(y, Vector3.up) * Quaternion.AngleAxis(x, Vector3.right);
        }

        static void BuildPreview(GameObject prefab, Material floorMaterial, bool diagnostic = false)
        {
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var scene = Kocp.SceneManagement.Editor.PreviewScenes.Create();
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    actor.name = new[] { "T_Pose", "Relaxed", "Bend_Check" }[i];
                    actor.transform.position = new Vector3((i - 1) * 2.3f, 0, 0);
                    if (i > 0) Pose(actor, i == 2);
                    // Keep these authored inspection poses when entering Play Mode.
                    actor.GetComponent<Animator>().enabled = false;
                }
                if (diagnostic)
                {
                    var clay = SaveMaterial(Output + "/Preview/M_DiagnosticClay.mat", Shader.Find("Universal Render Pipeline/Lit"), new Color(.63f, .67f, .68f));
                    for (int i = 0; i < 3; i++)
                    {
                        var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                        actor.name = "DiagnosticClay_" + new[] { "T_Pose", "Relaxed", "Bend_Check" }[i];
                        actor.transform.position = new Vector3((i - 1) * 2.3f, 0, -2.4f);
                        if (i > 0) Pose(actor, i == 2);
                        actor.GetComponent<Animator>().enabled = false;
                        actor.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial = clay;
                    }
                }
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Preview Ground";
                floor.transform.position = new Vector3(0, -.055f, 0);
                floor.transform.localScale = new Vector3(9, .1f, 5);
                floor.GetComponent<MeshRenderer>().sharedMaterial = floorMaterial;
                Object.DestroyImmediate(floor.GetComponent<Collider>());
                var camera = new GameObject("Main Camera").AddComponent<Camera>();
                camera.tag = "MainCamera";
                camera.transform.position = new Vector3(3.4f, 6.8f, 8.6f);
                camera.transform.LookAt(new Vector3(0, .85f, 0));
                camera.orthographic = true;
                camera.orthographicSize = 3.05f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.11f, .15f, .15f);
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 60;
                var light = new GameObject("Key Light").AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.4f;
                light.shadows = LightShadows.Soft;
                light.transform.rotation = Quaternion.Euler(45, -35, 0);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.5f, .54f, .55f);
                
            }
            finally
            {
                if (!Application.isBatchMode) EditorSceneManager.CloseScene(scene, true);
                if (active.IsValid() && active.isLoaded) UnityEngine.SceneManagement.SceneManager.SetActiveScene(active);
            }
        }
    }
}
