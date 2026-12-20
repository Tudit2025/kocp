using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Kocp.ProceduralAnimation;

namespace Kocp.Appearance.Tests
{
    public sealed class Body05SceneTests
    {
        [UnityTest] public IEnumerator CharacterDemoUsesBody05InPlay() => Check("Assets/Scenes/CharacterDemo.unity");
        [UnityTest] public IEnumerator ParkUsesBody05InPlay() => Check("Assets/Scenes/ParkPrototype03.unity");
        static IEnumerator Check(string path)
        {
            EditorSceneManager.OpenScene(path);
            var authored=Object.FindObjectsByType<CharacterAppearance>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            Assert.That(authored.Length,Is.GreaterThan(0));
            foreach(var a in authored){Assert.That(a.Catalog.bodyProfile.bodyId,Is.EqualTo("Body05"));a.Catalog.bodyProfile.CheckMesh(a.Target.sharedMesh);}
            yield return new EnterPlayMode();
            for(int i=0;i<40;i++)yield return null;
            foreach(var a in Object.FindObjectsByType<CharacterAppearance>(FindObjectsSortMode.None))
            {
                Assert.That(a.Catalog.bodyProfile.bodyId,Is.EqualTo("Body05"));
                Assert.That(a.Target.sharedMaterials.Length,Is.EqualTo(1));
                var mesh=new Mesh();a.Target.BakeMesh(mesh);
                Assert.That(mesh.vertices.All(p=>float.IsFinite(p.x)&&float.IsFinite(p.y)&&float.IsFinite(p.z)),Is.True);
                Assert.That(mesh.bounds.size.magnitude,Is.InRange(.5f,5f));Object.Destroy(mesh);
                Assert.That(a.GetComponent<HumanoidRigBinding>(),Is.Not.Null);
            }
            LogAssert.NoUnexpectedReceived();yield return new ExitPlayMode();
        }
    }
}
