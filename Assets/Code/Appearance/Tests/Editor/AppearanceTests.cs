using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using Object = UnityEngine.Object;

namespace Kocp.Appearance.Tests
{
    public sealed class AppearanceTests
    {
        const string CatalogPath = "Assets/Game/Appearance03/AppearanceCatalog03.asset";
        const string LegacyActorPath = "Assets/Game/Appearance03/Character03_Appearance.prefab";
        const string GameplayActorPath = "Assets/Game/Appearance03/Player_Appearance.prefab";
        AppearanceCatalog catalog;
        readonly List<GameObject> actors = new List<GameObject>();
        int initialEntries;
        [SetUp] public void Setup()
        { catalog = AssetDatabase.LoadAssetAtPath<AppearanceCatalog>(CatalogPath); Assert.That(catalog, Is.Not.Null); initialEntries = AppearanceMeshCache.Count; }
        [TearDown] public void Cleanup()
        { foreach (var actor in actors) if (actor) Object.DestroyImmediate(actor); actors.Clear(); Assert.That(AppearanceMeshCache.Count, Is.EqualTo(initialEntries), "All live outfit meshes must be released."); }
        CharacterAppearance Spawn(bool gameplay = false)
        {
            var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(gameplay ? GameplayActorPath : LegacyActorPath)); actors.Add(actor);
            return actor.GetComponent<CharacterAppearance>();
        }

        [Test] public void StandardKeepsFourCategoriesAndOnlyExistingMaterials()
        {
            catalog.Validate(); Assert.That(Enum.GetValues(typeof(AppearanceCategory)).Length, Is.EqualTo(4));
            Assert.That(catalog.body.triangles.Length / 3, Is.EqualTo(3284)); Assert.That(catalog.boneNames.Length, Is.EqualTo(22));
            foreach (var item in catalog.items)
                foreach (var m in item.materials.Concat(item.footwearMaterials).Concat(item.detailMaterials).Concat(item.footwearDetailMaterials))
                    Assert.That(AssetDatabase.GetAssetPath(m), Does.StartWith("Assets/Art/PixelMaterials/Materials/"));
            Assert.That(AssetDatabase.FindAssets("t:Material",new[]{"Assets/Art/Characters/Appearance03","Assets/Game/Appearance03"}),Is.Empty);
        }

        [Test] public void EveryAuthoredMeshUsesMetricUVAndMatchingBindPose()
        {
            var meshes = catalog.items.SelectMany(i => new[]{i.mesh,i.footwearMesh}).Where(m=>m).Distinct().Concat(new[] { catalog.body });
            foreach (var mesh in meshes)
            {
                var vertices=mesh.vertices;var uv=mesh.uv;var indices=mesh.triangles;
                Assert.That(indices.Min(),Is.GreaterThanOrEqualTo(0),mesh.name);
                Assert.That(indices.Max(),Is.LessThan(vertices.Length),"Rebuilt native mesh must not retain an older, smaller vertex buffer: "+mesh.name);
                Assert.That(mesh.bindposes, Is.EqualTo(catalog.body.bindposes));
                for(int i=0;i<indices.Length;i+=3) for(int j=0;j<3;j++)
                {int a=indices[i+j],b=indices[i+(j+1)%3];Assert.That(Vector2.Distance(uv[a],uv[b]),Is.EqualTo(Vector3.Distance(vertices[a],vertices[b])).Within(.0001f),mesh.name);}
                foreach(var w in mesh.boneWeights)
                {
                    Assert.That(w.weight0+w.weight1+w.weight2+w.weight3,Is.EqualTo(1).Within(.0001f));
                    Assert.That(w.boneIndex0,Is.InRange(0,21));Assert.That(w.weight3,Is.Zero);
                }
            }
        }

        [Test] public void IdenticalOutfitsShareMeshAndLastOwnerReleasesIt()
        {
            var a=Spawn();var b=Spawn();Mesh originalA=a.Target.sharedMesh,originalB=b.Target.sharedMesh;
            a.Apply(catalog.presets[2]);b.Apply(catalog.presets[2]);Mesh combined=a.Target.sharedMesh;
            Assert.That(b.Target.sharedMesh,Is.SameAs(combined));Assert.That(AppearanceMeshCache.Count,Is.EqualTo(initialEntries+1));
            Assert.That(a.Target.sharedMaterials.Distinct().Count(),Is.EqualTo(a.Target.sharedMaterials.Length));
            a.Restore();Assert.That(a.Target.sharedMesh,Is.SameAs(originalA));Assert.That(combined!=null,Is.True);
            b.Restore();Assert.That(b.Target.sharedMesh,Is.SameAs(originalB));Assert.That(combined==null,Is.True);
        }

        [Test] public void DerivedBodyPreservesOriginalHandShapeFrames()
        {
            var source=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Characters/Prototype03/Prototype03_Mesh.asset");
            Assert.That(source.blendShapeCount,Is.GreaterThanOrEqualTo(2));
            Assert.That(catalog.body.blendShapeCount,Is.EqualTo(source.blendShapeCount));
            int[] indices=source.triangles;
            for(int shape=0;shape<source.blendShapeCount;shape++)
            {
                Assert.That(catalog.body.GetBlendShapeName(shape),Is.EqualTo(source.GetBlendShapeName(shape)));
                Assert.That(catalog.body.GetBlendShapeFrameCount(shape),Is.EqualTo(source.GetBlendShapeFrameCount(shape)));
                for(int frame=0;frame<source.GetBlendShapeFrameCount(shape);frame++)
                {
                    Assert.That(catalog.body.GetBlendShapeFrameWeight(shape,frame),Is.EqualTo(source.GetBlendShapeFrameWeight(shape,frame)));
                    var original=new Vector3[source.vertexCount];var derived=new Vector3[catalog.body.vertexCount];
                    source.GetBlendShapeFrameVertices(shape,frame,original,null,null);
                    catalog.body.GetBlendShapeFrameVertices(shape,frame,derived,null,null);
                    for(int i=0;i<derived.Length;i++)Assert.That(derived[i],Is.EqualTo(original[indices[i]]));
                }
            }
        }

        [Test] public void SavedAndLiveOutfitsRetainHandDeformationAfterChangingClothes()
        {
            var a=Spawn();var b=Spawn();
            void Check(Mesh mesh)
            {
                Assert.That(mesh.blendShapeCount,Is.EqualTo(catalog.body.blendShapeCount));
                var sourcePositions=catalog.body.vertices;var positions=mesh.vertices;
                for(int shape=0;shape<catalog.body.blendShapeCount;shape++)
                {
                    Assert.That(mesh.GetBlendShapeName(shape),Is.EqualTo(catalog.body.GetBlendShapeName(shape)));
                    Assert.That(mesh.GetBlendShapeFrameCount(shape),Is.EqualTo(catalog.body.GetBlendShapeFrameCount(shape)));
                    for(int frame=0;frame<catalog.body.GetBlendShapeFrameCount(shape);frame++)
                    {
                        Assert.That(mesh.GetBlendShapeFrameWeight(shape,frame),Is.EqualTo(catalog.body.GetBlendShapeFrameWeight(shape,frame)));
                        var original=new Vector3[catalog.body.vertexCount];var combined=new Vector3[mesh.vertexCount];
                        catalog.body.GetBlendShapeFrameVertices(shape,frame,original,null,null);
                        mesh.GetBlendShapeFrameVertices(shape,frame,combined,null,null);
                        var expected=new List<(Vector3,Vector3)>();var actual=new List<(Vector3,Vector3)>();
                        for(int i=0;i<original.Length;i++)if(original[i].sqrMagnitude>0)expected.Add((sourcePositions[i],original[i]));
                        for(int i=0;i<combined.Length;i++)if(combined[i].sqrMagnitude>0)actual.Add((positions[i],combined[i]));
                        Assert.That(actual,Is.EquivalentTo(expected),"Visible hands must retain the exact deformation; added clothing stays unaffected.");
                    }
                }
            }
            Check(a.Target.sharedMesh);
            foreach(var preset in catalog.presets){a.Apply(preset);Check(a.Target.sharedMesh);}
            b.Apply(catalog.presets[2]);
            int channel=a.Target.sharedMesh.GetBlendShapeIndex("GripCurl_L");
            Assert.That(channel,Is.GreaterThanOrEqualTo(0));
            a.Target.SetBlendShapeWeight(channel,100);b.Target.SetBlendShapeWeight(channel,0);
            Assert.That(b.Target.sharedMesh,Is.SameAs(a.Target.sharedMesh));
            Assert.That(a.Target.GetBlendShapeWeight(channel),Is.EqualTo(100));
            Assert.That(b.Target.GetBlendShapeWeight(channel),Is.Zero);
        }

        [Test] public void ColorChangeIsPerCharacterAndDoesNotMutateSharedDefinitions()
        {
            var a=Spawn();var b=Spawn();a.Apply(catalog.defaults);b.Apply(catalog.defaults);
            var oldMesh=b.Target.sharedMesh;var oldMaterials=b.Target.sharedMaterials;
            var definitionColors=catalog.items.SelectMany(i=>i.materials).Distinct().ToDictionary(m=>m,m=>m.GetColor("_BaseColor"));
            var selection=a.Selection;selection.upper.color=2;a.Apply(selection);
            Assert.That(b.Target.sharedMesh,Is.SameAs(oldMesh));Assert.That(b.Target.sharedMaterials,Is.EqualTo(oldMaterials));
            Assert.That(a.Target.sharedMesh,Is.Not.SameAs(oldMesh));Assert.That(catalog.defaults.upper.color,Is.Zero);
            foreach(var pair in definitionColors)Assert.That(pair.Key.GetColor("_BaseColor"),Is.EqualTo(pair.Value));
        }

        [Test] public void ReorderedAdditionsAndRepeatedSelectionDoNotRebuild()
        {
            var a=Spawn();a.Apply(catalog.presets[2]);var mesh=a.Target.sharedMesh;int count=a.RebuildCount;
            var selection=a.Selection;Array.Reverse(selection.additions);a.Apply(selection);a.Apply(selection.Copy());
            Assert.That(a.Target.sharedMesh,Is.SameAs(mesh));Assert.That(a.RebuildCount,Is.EqualTo(count));
        }

        [Test] public void ShoeDetailUsesFootwearPaletteAndSharesItsMaterialGroup()
        {
            var a=Spawn();var selection=catalog.defaults.Copy();var lower=catalog.Find(selection.lower.id);
            Assert.That(lower.footwearMesh,Is.Not.Null);
            selection.lower.footwearColor=1;a.Apply(selection);
            Material chosen=lower.footwearMaterials[1];int group=Array.IndexOf(a.Target.sharedMaterials,chosen);
            Assert.That(group,Is.GreaterThanOrEqualTo(0));
            int expected=lower.footwearMesh.GetTriangles(0).Length;
            for(int region=0;region<catalog.body.subMeshCount;region++)
                if((lower.footwearRegions&(1<<region))!=0 && (lower.hiddenRegions&(1<<region))==0)expected+=catalog.body.GetTriangles(region).Length;
            Assert.That(a.Target.sharedMesh.GetTriangles(group).Length,Is.EqualTo(expected),"Shoe uppers retain their selected shared material; soles use their own surface.");
            Assert.That(Array.IndexOf(a.Target.sharedMaterials,lower.footwearMaterials[0]),Is.EqualTo(-1));
        }

        [Test] public void InvalidSelectionsAreAtomicAndDoNotChangeVisibleOutfit()
        {
            var a=Spawn();a.Apply(catalog.defaults);var mesh=a.Target.sharedMesh;string saved=a.SaveJson();
            var wrong=a.Selection;wrong.upper.id="lower_jeans";
            Assert.Throws<ArgumentException>(()=>a.Apply(wrong));
            wrong=a.Selection;wrong.additions=new[]{new ItemSelection{id="torso_pack"},new ItemSelection{id="torso_pack"}};
            Assert.Throws<ArgumentException>(()=>a.Apply(wrong));
            wrong=a.Selection;wrong.skin=-1;Assert.Throws<ArgumentException>(()=>a.Apply(wrong));
            Assert.That(a.TryLoadJson("{\"version\":99}",out _),Is.False);
            Assert.That(a.TryLoadJson("{}",out _),Is.False);
            Assert.That(a.Target.sharedMesh,Is.SameAs(mesh));Assert.That(a.SaveJson(),Is.EqualTo(saved));
        }

        [Test] public void SaveRestoreAndDisablingRestoreReferences()
        {
            var a=Spawn();var original=a.Target.sharedMesh;var materials=a.Target.sharedMaterials;
            a.Apply(catalog.presets[2]);string save=a.SaveJson();a.Apply(catalog.defaults);
            Assert.That(a.TryLoadJson(save,out var error),Is.True,error);Assert.That(a.SaveJson(),Is.EqualTo(save));
            a.enabled=false;Assert.That(a.Target.sharedMesh,Is.SameAs(original));Assert.That(a.Target.sharedMaterials,Is.EqualTo(materials));
            a.enabled=true;a.Apply(a.Selection);Assert.That(a.SaveJson(),Is.EqualTo(save));
        }

        [Test] public void HeadwearFitsTheCurrentBodyAndFollowsItsHeadBone()
        {
            var cap=catalog.Find("head_cap").mesh;var helmet=catalog.Find("head_helmet").mesh;
            foreach(var mesh in new[]{cap,helmet})
            {
                Assert.That(mesh.bounds.size.x,Is.InRange(.18f,.32f));
                Assert.That(mesh.bounds.max.y,Is.InRange(1.78f,1.95f));
                Assert.That(mesh.bindposes,Is.EqualTo(catalog.body.bindposes));
            }
            Assert.That(cap.triangles.Length/3,Is.EqualTo(154));Assert.That(helmet.triangles.Length/3,Is.EqualTo(172));
            int head=Array.IndexOf(catalog.boneNames,"Head");
            foreach(var mesh in new[]{cap,helmet})foreach(var weight in mesh.boneWeights)
            {Assert.That(weight.boneIndex0,Is.EqualTo(head));Assert.That(weight.weight0,Is.EqualTo(1));}
        }

        [Test] public void ThreeArmorStylesAreExclusiveAndEachSupportsBackpackAndSave()
        {
            string[] ids={"torso_vest_light","torso_vest","torso_vest_heavy"};
            var a=Spawn();var medium=catalog.Find("torso_vest").mesh;
            Assert.That(medium.triangles.Length/3,Is.EqualTo(408));
            Assert.That(catalog.Find(ids[0]).mesh.bounds.size.x,Is.LessThan(medium.bounds.size.x));
            Assert.That(catalog.Find(ids[2]).mesh.bounds.size.x,Is.GreaterThan(medium.bounds.size.x));
            Assert.That(catalog.Find(ids[2]).mesh.bounds.min.y,Is.LessThan(medium.bounds.min.y));
            foreach(string id in ids)
            {
                var item=catalog.Find(id);Assert.That(item.materials,Is.EqualTo(catalog.Find("torso_vest").materials));
                var choice=catalog.defaults.Copy();choice.additions=new[]{new ItemSelection{id=id,color=2},new ItemSelection{id="torso_pack",color=1}};
                a.Apply(choice);string saved=a.SaveJson();var mesh=a.Target.sharedMesh;
                foreach(string other in ids.Where(x=>x!=id))
                {
                    var conflict=choice.Copy();conflict.additions=new[]{new ItemSelection{id=id},new ItemSelection{id=other}};
                    Assert.Throws<ArgumentException>(()=>a.Apply(conflict));Assert.That(a.Target.sharedMesh,Is.SameAs(mesh));
                }
                a.Apply(catalog.defaults);Assert.That(a.TryLoadJson(saved,out var error),Is.True,error);
                Assert.That(a.SaveJson(),Is.EqualTo(saved));
            }
        }

        [Test] public void All216CombinationsUseOneRendererAndReleasePreviousMeshes()
        {
            var a=Spawn();int count=0;
            var armorIds=new[]{(string)null}.Concat(catalog.items.Where(i=>i.category==AppearanceCategory.TorsoAddon&&i.occupies==AttachmentLocation.Front).Select(i=>i.id));
            foreach(var upper in catalog.items.Where(i=>i.category==AppearanceCategory.UpperFitted))
            foreach(var lower in catalog.items.Where(i=>i.category==AppearanceCategory.LowerBody))
            foreach(var head in catalog.items.Where(i=>i.category==AppearanceCategory.Headwear))
            foreach(string armor in armorIds)
            for(int pack=0;pack<2;pack++)
            {
                var choice=catalog.defaults.Copy();choice.upper.id=upper.id;choice.lower.id=lower.id;choice.head.id=head.id;
                var extra=new List<ItemSelection>();if(armor!=null)extra.Add(new ItemSelection{id=armor});if(pack!=0)extra.Add(new ItemSelection{id="torso_pack"});choice.additions=extra.ToArray();
                a.Apply(choice);count++;
                Assert.That(a.GetComponentsInChildren<SkinnedMeshRenderer>().Length,Is.EqualTo(1));
                Assert.That(a.Target.sharedMesh.subMeshCount,Is.EqualTo(a.Target.sharedMaterials.Length));
                Assert.That(AppearanceMeshCache.Count,Is.EqualTo(initialEntries+1));
                Assert.That(a.Target.sharedMesh.triangles.Length/3,Is.LessThanOrEqualTo(6000));
                Assert.That(a.Target.sharedMaterials.Length,Is.LessThanOrEqualTo(9));
            }
            Assert.That(count,Is.EqualTo(216));
        }

        sealed class Ground:IGroundProbe
        {public bool Sample(Vector3 p,Vector3 up,float above,float below,out GroundContact contact){contact=new GroundContact(new Vector3(p.x,0,p.z),Vector3.up);return true;}}

        [TestCase(0,null)] [TestCase(1,null)] [TestCase(2,null)]
        [TestCase(2,"torso_vest_light")] [TestCase(2,"torso_vest_heavy")]
        public void OutfitsFollowExistingAnimationWithoutChangingWeaponState(int preset,string armor)
        {
            var a=Spawn(gameplay: true);var catalog=a.Catalog;var selection=catalog.presets[preset].Copy();
            if(armor!=null)selection.additions[0].id=armor;
            a.Apply(selection);var animation=a.GetComponent<ProceduralAnimator>();var weapons=a.GetComponent<GameWeaponController>();
            animation.AutomaticEvaluation=false;animation.StateSource=null;animation.Initialize(new Ground());weapons.Initialize();
            var bones=a.Target.bones;int rounds=weapons.State.Rounds;
            Mesh mesh=a.Target.sharedMesh;int builds=a.RebuildCount;var baked=new Mesh();
            try
            {
                for(int mode=0;mode<4;mode++)for(int frame=0;frame<90;frame++)
                {
                    var velocity=mode==1?Vector3.forward*1.2f:mode==2?Vector3.forward*2.8f:Vector3.zero;
                    a.transform.position+=velocity/60;
                    var input=new AnimationInput{Grounded=true,Weapon=1,Velocity=velocity,Sprint=mode==2?1:0,Crouch=mode==3?1:0,AimPoint=a.transform.position+new Vector3(0,1.3f,10)};
                    weapons.SetCommand(false,false,mode==2,input.AimPoint);weapons.Tick(1f/60);animation.Evaluate(input,1f/60);
                    if(frame==89)
                    {
                        a.Target.BakeMesh(baked);
                        foreach(var vertex in baked.vertices)Assert.That(float.IsNaN(vertex.x)||float.IsInfinity(vertex.x)||float.IsNaN(vertex.y)||float.IsInfinity(vertex.y)||float.IsNaN(vertex.z)||float.IsInfinity(vertex.z),Is.False);
                        Assert.That(baked.bounds.size.magnitude,Is.LessThan(5),"No exploding skinning.");
                    }
                }
                Assert.That(a.Target.sharedMesh,Is.SameAs(mesh));Assert.That(a.RebuildCount,Is.EqualTo(builds));
                Assert.That(a.Target.bones,Is.EqualTo(bones));Assert.That(weapons.State.Rounds,Is.EqualTo(rounds));
                var changed=a.Selection;changed.upper.color=(changed.upper.color+1)%catalog.Find(changed.upper.id).materials.Length;a.Apply(changed);
                Assert.That(weapons.State.Rounds,Is.EqualTo(rounds));
            }
            finally{Object.DestroyImmediate(baked);}
        }
    }
}
