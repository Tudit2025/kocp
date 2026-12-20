using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Kocp.Vegetation;

namespace Kocp.SceneReview
{
    [ExecuteAlways]
    public sealed class ParkGrassField : MonoBehaviour
    {
        [Serializable] public sealed class Patch
        {
            public Mesh Mesh;
            public Vector3[] Positions;
            public float[] Yaws;
            public Bounds Bounds;
            [NonSerialized] public Matrix4x4[] Matrices;
            [NonSerialized] public Bounds WorldBounds;
        }
        public DynamicGrassController Controller;
        public Kocp.WorldMap.MapWorld World;
        public float ImageRadius = 45;
        public Texture2D SurfaceControl;
        public Vector4 SurfaceBounds = new Vector4(0, 0, 200, 200);
        public Patch[] Patches = Array.Empty<Patch>();
        public bool AnimateInEditor = true;
        public int TuftCount { get { int n=0; foreach(var p in Patches) n+=p.Positions.Length; return n; } }
        public int TriangleCount { get { int n=0; foreach(var p in Patches) n+=(int)p.Mesh.GetIndexCount(0)/3*p.Positions.Length; return n; } }
        public int LastDrawCalls { get; private set; }
        readonly Plane[] planes = new Plane[6];
        readonly List<Vector2Int> images = new List<Vector2Int>();
        readonly Matrix4x4[] imageMatrices = new Matrix4x4[1023];
        public int LastImageDrawCalls { get; private set; }
        Matrix4x4 cachedTransform;
        bool dirty = true;
        double lastEditorTime;

        void OnEnable() { dirty=true; lastEditorTime=Time.realtimeSinceStartupAsDouble; RenderPipelineManager.beginCameraRendering+=Draw; }
        void OnValidate() { dirty=true; }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=Draw;
            if (Controller) Controller.ReleaseResources();
        }
        void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (!Controller || !isActiveAndEnabled || !gameObject.activeInHierarchy || camera.cameraType==CameraType.Preview) return;
            if ((camera.cullingMask & (1<<gameObject.layer))==0) return;
            if (!Application.isPlaying)
            {
                double now=Time.realtimeSinceStartupAsDouble;
                Controller.Tick(AnimateInEditor ? Mathf.Clamp((float)(now-lastEditorTime),0,.1f) : 0);
                lastEditorTime=now;
            }
            if (!Controller.RuntimeMaterial) Controller.Tick(0);
            if (!Controller.RuntimeMaterial) return;
            ApplySurfaceAppearance();
            var topology = World && World.isActiveAndEnabled ? World.Topology : null;
            Controller.RuntimeMaterial.SetVector("_GrassMap", topology == null ? Vector4.zero :
                new Vector4(topology.Width, topology.Depth, topology.Origin.x, topology.Origin.z));
            if (dirty || cachedTransform!=transform.localToWorldMatrix) RebuildMatrices();
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            LastDrawCalls=0; LastImageDrawCalls=0;
            foreach(var patch in Patches)
            {
                DrawPatch(patch, Vector3.zero, camera);
                if (topology == null) continue;
                topology.ImagesOverlapping(patch.WorldBounds, new Bounds(camera.transform.position, Vector3.one * ImageRadius * 2), images);
                foreach (var image in images) DrawPatch(patch, topology.ImageOffset(image), camera);
            }
        }
        void DrawPatch(Patch patch, Vector3 offset, Camera camera)
        {
            var bounds = patch.WorldBounds; bounds.center += offset;
            if (!GeometryUtility.TestPlanesAABB(planes, bounds)) return;
            var parameters = new RenderParams(Controller.RuntimeMaterial) { camera = camera, layer = gameObject.layer,
                worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
            if (offset == Vector3.zero) Graphics.RenderMeshInstanced(parameters, patch.Mesh, 0, patch.Matrices);
            else
            {
                var translation = Matrix4x4.Translate(offset);
                for (int i = 0; i < patch.Matrices.Length; i++) imageMatrices[i] = translation * patch.Matrices[i];
                Graphics.RenderMeshInstanced(parameters, patch.Mesh, 0, imageMatrices, patch.Matrices.Length);
                LastImageDrawCalls++;
            }
            LastDrawCalls++;
        }
        public void ApplySurfaceAppearance()
        {
            if (!Controller || !Controller.RuntimeMaterial) return;
            Controller.RuntimeMaterial.SetTexture("_GroundControl", SurfaceControl ? SurfaceControl : Texture2D.blackTexture);
            Controller.RuntimeMaterial.SetVector("_GroundControlRect", SurfaceBounds);
        }
        void RebuildMatrices()
        {
            cachedTransform=transform.localToWorldMatrix;
            foreach(var patch in Patches)
            {
                patch.Matrices=new Matrix4x4[patch.Positions.Length];
                for(int i=0;i<patch.Positions.Length;i++) patch.Matrices[i]=cachedTransform*Matrix4x4.TRS(patch.Positions[i],Quaternion.Euler(0,patch.Yaws[i],0),Vector3.one);
                Vector3 e=patch.Bounds.extents;
                Vector3 x=cachedTransform.MultiplyVector(new Vector3(e.x,0,0)), y=cachedTransform.MultiplyVector(new Vector3(0,e.y,0)), z=cachedTransform.MultiplyVector(new Vector3(0,0,e.z));
                patch.WorldBounds=new Bounds(cachedTransform.MultiplyPoint3x4(patch.Bounds.center),new Vector3(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z))*2);
            }
            dirty=false;
        }
    }
}
