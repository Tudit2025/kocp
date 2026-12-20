using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kocp.Appearance.Tests
{
    public sealed class CharacterSurfaceTests
    {
        AppearanceCatalog Catalog => AssetDatabase.LoadAssetAtPath<AppearanceCatalog>("Assets/Game/Appearance05/AppearanceCatalog05.asset");
        [Test] public void DiffusePaletteIsIndependentOfPatternNormalsAndResponse()
        {
            var lib=Catalog.surfaceLibrary;lib.Validate();Assert.That(lib.profiles.Length,Is.EqualTo(10));
            foreach(var id in new[]{"Canvas","Denim","Tactical"})
            {
                var a=lib.Find(id,"Cloth_Ivory");var b=lib.Find(id,"Cloth_Navy");
                Assert.That(a.GetColor("_BaseColor"),Is.Not.EqualTo(b.GetColor("_BaseColor")));
                foreach(var slot in new[]{"_BaseMap","_BumpMap","_PatternAtlas","_NormalAtlas","_ResponseAtlas","_ProfileData"})
                    Assert.That(a.GetTexture(slot),Is.SameAs(b.GetTexture(slot)),id+slot);
            }
            foreach(var p in lib.profiles)
            {
                Assert.That(p.pattern.width,Is.EqualTo(32)); Assert.That(p.normal.width,Is.EqualTo(32));
                Assert.That(p.normal,Is.Not.SameAs(p.pattern));
                foreach(var texture in new[]{p.pattern,p.normal,p.response})
                { Assert.That(texture.filterMode,Is.EqualTo(FilterMode.Point));Assert.That(texture.mipmapCount,Is.EqualTo(1)); }
                var gray=p.pattern.GetPixels32();Assert.That(gray.All(c=>c.r==c.g&&c.g==c.b),Is.True,p.id);
                Assert.That(gray.Select(c=>c.r).Distinct().Count(),Is.GreaterThan(1),p.id);
            }
        }
        [Test] public void FabricChangesSurviveSaveLoadAndNeverChangeGeometryColorOrDrawBudget()
        {
            var catalog=Catalog;var choice=catalog.defaults.Copy();choice.upper.color=2;
            var before=AppearanceMeshCache.Acquire(catalog,choice);
            try
            {
                foreach(var surface in new[]{"Canvas","Denim","Tactical"})
                {
                    choice.upper.surface=surface;var restored=JsonUtility.FromJson<AppearanceSelection>(JsonUtility.ToJson(choice));
                    Assert.That(restored.upper.surface,Is.EqualTo(surface));Assert.That(restored.upper.color,Is.EqualTo(2));
                    var next=AppearanceMeshCache.Acquire(catalog,restored);
                    try
                    {
                        Assert.That(next.Mesh.vertices,Is.EqualTo(before.Mesh.vertices));Assert.That(next.Mesh.triangles,Is.EqualTo(before.Mesh.triangles));
                        Assert.That(next.Materials.Length,Is.EqualTo(1));Assert.That(next.Materials[0],Is.SameAs(catalog.surfaceLibrary.sharedMaterial));
                        var coords=new List<Vector2>();next.Mesh.GetUVs(3,coords);
                        var token=catalog.Find(choice.upper.id).ResolveMaterial(0,2,false,surface);
                        Assert.That(coords,Does.Contain(catalog.surfaceLibrary.Coordinates(token)));
                    }
                    finally{AppearanceMeshCache.Release(next);}
                }
                choice.upper.surface="Unknown";Assert.Throws<ArgumentException>(()=>AppearanceMeshCache.Acquire(catalog,choice));
            }
            finally{AppearanceMeshCache.Release(before);}
        }
        [Test] public void RestCoordinatesStayAttachedWhileBonesDeformAndAllSurfaceIdsAreValid()
        {
            var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance05/Character05_Appearance.prefab"));
            var baked=new Mesh();
            try
            {
                var appearance=actor.GetComponent<CharacterAppearance>();appearance.Apply(Catalog.presets[2]);
                var source=appearance.Target.sharedMesh;var rest=new List<Vector3>();source.GetUVs(1,rest);
                Assert.That(rest.Count,Is.EqualTo(source.vertexCount));Assert.That(rest,Is.EqualTo(source.vertices));
                appearance.Target.bones.First(b=>b.name=="UpperArm_L").localRotation=Quaternion.Euler(0,0,60);
                appearance.Target.BakeMesh(baked);var posedRest=new List<Vector3>();baked.GetUVs(1,posedRest);
                Assert.That(posedRest,Is.EqualTo(rest));Assert.That(baked.vertices,Is.Not.EqualTo(source.vertices));
                var ids=new List<Vector2>();source.GetUVs(3,ids);Assert.That(ids.Count,Is.EqualTo(source.vertexCount));
                foreach(var v in ids){Assert.That(v.x,Is.InRange(0,9));Assert.That(v.y,Is.InRange(0,28));}
            }
            finally{Object.DestroyImmediate(baked);Object.DestroyImmediate(actor);}
        }
        [Test] public void RenderRespondsToIndependentNormalRoughnessSpecularAndMetalParameters()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            bool async=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
            var material=new Material(Catalog.surfaceLibrary.Find("Denim","Cloth_Ivory"));
            var parameters=Object.Instantiate((Texture2D)material.GetTexture("_ProfileData"));
            var target=new RenderTexture(192,192,24);target.Create();var image=new Texture2D(192,192,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;Camera camera=null;
            try
            {
                Assert.That(ShaderUtil.ShaderHasError(material.shader),Is.False);material.SetTexture("_ProfileData",parameters);
                var sphere=GameObject.CreatePrimitive(PrimitiveType.Sphere);sphere.GetComponent<Renderer>().sharedMaterial=material;
                camera=new GameObject("Material test").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=.6f;camera.targetTexture=target;
                camera.transform.position=new Vector3(0,0,3);camera.transform.LookAt(Vector3.zero);camera.allowHDR=false;camera.allowMSAA=false;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
                var light=new GameObject("Surface test light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.transform.rotation=Quaternion.Euler(15,165,0);
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=Color.gray;RenderSettings.fog=false;
                Color32[] Render(){parameters.Apply(false);camera.Render();camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,192,192),0,0);image.Apply();return image.GetPixels32();}
                int Changed(Color32[] a,Color32[] b)=>a.Zip(b,(x,y)=>Mathf.Abs(x.r-y.r)+Mathf.Abs(x.g-y.g)+Mathf.Abs(x.b-y.b)>8?1:0).Sum();
                int row=(int)material.GetFloat("_SurfaceIndex");var a=parameters.GetPixel(0,row);var b=parameters.GetPixel(1,row);
                a.g=0;parameters.SetPixel(0,row,a);var smooth=Render();a.g=1;parameters.SetPixel(0,row,a);var normal=Render();
                Assert.That(Changed(smooth,normal),Is.GreaterThan(100),"Independent normal strength must affect actual pixels.");
                a.g=0;a.a=.2f;b.r=0;b.g=1;parameters.SetPixel(0,row,a);parameters.SetPixel(1,row,b);var glossy=Render();
                a.a=.95f;parameters.SetPixel(0,row,a);var rough=Render();Assert.That(Changed(glossy,rough),Is.GreaterThan(50),"Roughness response");
                b.g=0;parameters.SetPixel(1,row,b);var matte=Render();Assert.That(Changed(rough,matte),Is.GreaterThan(50),"Specular response");
                b.r=1;b.g=1;parameters.SetPixel(1,row,b);var metal=Render();Assert.That(Changed(rough,metal),Is.GreaterThan(100),"Metallic response");
            }
            finally{if(camera)camera.targetTexture=null;RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);Object.DestroyImmediate(parameters);Object.DestroyImmediate(material);ShaderUtil.allowAsyncCompilation=async;EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);}
        }
    }
}
