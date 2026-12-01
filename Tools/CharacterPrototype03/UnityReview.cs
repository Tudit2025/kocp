using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copied into the isolated authoring project by build_unity.ps1, never into runtime.
public static class Prototype03Review
{
    public static void BuildBatch()
    {
        try { Capture(); Debug.Log("PROTOTYPE03_RENDER_OK"); EditorApplication.Exit(0); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void Capture()
    {
        string output = null;
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-prototype03ReviewOutput") output = args[i + 1];
        if (string.IsNullOrEmpty(output)) throw new ArgumentException("Missing review output path.");
        Directory.CreateDirectory(output);
        ShaderUtil.allowAsyncCompilation = false;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        // Creating a scene unloads transient objects; initialize the temporary pipeline afterwards.
        var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
        ResourceReloader.ReloadAllNullIn(rendererData, "Packages/com.unity.render-pipelines.universal");
        var pipeline = UniversalRenderPipelineAsset.Create(rendererData);
        GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Prototype03/Prototype03.prefab");
        var actor = Object.Instantiate(prefab); actor.GetComponent<Animator>().enabled = false;
        var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
        var restVertices = skin.sharedMesh.vertices;
        var material = skin.sharedMaterial;
        var clay = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Characters/Prototype03/Preview/M_DiagnosticClay.mat");
        var bones = actor.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
        var baked = new Mesh();
        var visible = new GameObject("Baked asset review", typeof(MeshFilter), typeof(MeshRenderer));
        visible.GetComponent<MeshFilter>().sharedMesh = baked;
        var meshRenderer = visible.GetComponent<MeshRenderer>(); skin.enabled = false;
        var camera = new GameObject("Review Camera").AddComponent<Camera>();
        camera.orthographic = true; camera.nearClipPlane = .01f; camera.farClipPlane = 30;
        camera.backgroundColor = new Color(.80f, .84f, .83f); camera.clearFlags = CameraClearFlags.SolidColor;
        camera.allowHDR = false; camera.allowMSAA = false;
        var light = new GameObject("Key").AddComponent<Light>(); light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(35, 145, 0); light.intensity = 1.4f;
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.45f, .45f, .45f);
        const int width = 600, height = 800;
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); target.Create(); camera.targetTexture = target;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        var sheet = new Texture2D(width * 3, height * 2, TextureFormat.RGB24, false);
        for (int panel = 0; panel < 6; panel++)
        {
            foreach (var bone in skin.bones) bone.localRotation = Quaternion.identity;
            for (int shape = 0; shape < skin.sharedMesh.blendShapeCount; shape++) skin.SetBlendShapeWeight(shape, 0);
            if (panel != 0 && panel != 5)
            {
                Rotate("UpperArm_L", 0, 0, -72); Rotate("UpperArm_R", 0, 0, 72);
                Rotate("LowerArm_L", 0, -12, 0); Rotate("LowerArm_R", 0, 12, 0);
            }
            if (panel == 3)
            {
                Rotate("UpperArm_L", 0, 0, -42); Rotate("UpperArm_R", 0, 0, 55);
                Rotate("LowerArm_L", 0, -90, 0); Rotate("LowerArm_R", 0, 75, 0);
                Rotate("UpperLeg_L", -35, 0, 0); Rotate("LowerLeg_L", 65, 0, 0);
            }
            if (panel == 5) skin.SetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex("GripCurl_L"), 100);
            skin.BakeMesh(baked);
            baked.RecalculateBounds();
            meshRenderer.sharedMaterial = panel == 4 ? material : clay;
            float yaw = panel == 2 ? 90 : panel == 0 ? 0 : 28;
            var focus = panel == 5 ? new Vector3(.82f, 1.44f, .025f) : new Vector3(0, .9f, 0);
            if (panel == 5)
            {
                var points = baked.vertices.Where((v, index) => restVertices[index].x > .77f).ToArray();
                var bounds = new Bounds(points[0], Vector3.zero); foreach (var point in points) bounds.Encapsulate(point);
                focus = bounds.center;
            }
            camera.orthographicSize = panel == 5 ? .15f : panel == 0 ? 1.3f : 1.02f;
            Vector3 direction = panel == 5 ? new Vector3(.3f, .7f, .8f) : new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), .06f, Mathf.Cos(yaw * Mathf.Deg2Rad));
            camera.transform.position = focus + direction.normalized * 4; camera.transform.LookAt(focus);
            camera.Render(); camera.Render();
            RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            var pixels = image.GetPixels32(); var background = pixels[0]; int visiblePixels = 0;
            foreach (var pixel in pixels)
            {
                if (Math.Abs(pixel.r - background.r) + Math.Abs(pixel.g - background.g) + Math.Abs(pixel.b - background.b) > 30) visiblePixels++;
                if (pixel.r > 240 && pixel.b > 240 && pixel.g < 20) throw new InvalidDataException("Pink shader error in Unity capture.");
            }
            File.WriteAllBytes(Path.Combine(output, "Unity_" + panel + ".png"), image.EncodeToPNG());
            if (visiblePixels < 2000) throw new InvalidDataException("Unity capture is empty: panel " + panel + ", vertices " + baked.vertexCount + ", bounds " + baked.bounds + ", pipeline " + RenderPipelineManager.currentPipeline);
            sheet.SetPixels32((panel % 3) * width, (1 - panel / 3) * height, width, height, pixels);
        }
        sheet.Apply(); File.WriteAllBytes(Path.Combine(output, "Prototype03_UnityReview.png"), sheet.EncodeToPNG());
        File.WriteAllText(Path.Combine(output, "UnityRenderValidation.json"), "{\"panels\":6,\"nonEmpty\":true,\"shaderErrorPixels\":0,\"source\":\"Unity URP rendering of delivered prefab and actual GripCurl_L blendshape\"}\n");
        RenderTexture.active = null; camera.targetTexture = null; target.Release();
        Object.DestroyImmediate(image); Object.DestroyImmediate(sheet); Object.DestroyImmediate(target); Object.DestroyImmediate(baked);
        void Rotate(string name, float x, float y, float z) { bones[name].localRotation = Quaternion.AngleAxis(z, Vector3.forward) * Quaternion.AngleAxis(y, Vector3.up) * Quaternion.AngleAxis(x, Vector3.right); }
    }
}
