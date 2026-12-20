using Kocp.PlayerControl;
using System.Collections;
using Kocp.WeaponGameplay.Samples;
using Kocp.ProceduralAnimation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponInteractionDemoTests
    {
        const string Scene="Assets/Scenes/CharacterDemo.unity";
        [Test]
        public void SceneHasFourAutomaticStationsTwelveWeaponsAndSharedAssets()
        {
            EditorSceneManager.OpenScene(Scene);
            var demo=Object.FindFirstObjectByType<WeaponInteractionDemo>();Assert.That(demo,Is.Not.Null);
            Assert.That(demo.Stations.Length,Is.EqualTo(4));Assert.That(demo.Player.Pickups.Length,Is.EqualTo(12));Assert.That(demo.PracticeTargets.Length,Is.EqualTo(3));
            foreach(var station in demo.Stations)
            {
                Assert.That(station.Target,Is.Not.Null);Assert.That(station.Weapons,Is.Not.Null);
                Assert.That(station.Weapons.Animation.StateSource,Is.SameAs(station));
                Assert.That(station.GetComponent<WeaponGameInput>(),Is.Null,"Only the player consumes keyboard input");
                Assert.That(station.Weapons.Catalog,Is.SameAs(demo.Player.Weapons.Catalog));
            }
            foreach(var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))foreach(var material in renderer.sharedMaterials)
            {
                string path=AssetDatabase.GetAssetPath(material);
                bool weapon=renderer.GetComponentInParent<Kocp.WeaponAssets.WeaponAssetBinding>()!=null;
                // The training scene also contains projectile/throwable props; weapon surfaces remain shared-only.
                Assert.That(path.StartsWith("Assets/Art/PixelMaterials/")||(!weapon&&
                    (path.StartsWith("Assets/Art/Characters/")||path.StartsWith("Assets/Game/Projectiles/Materials/"))),Is.True,path);
            }
            Assert.That(WeaponInteractionDemo.PointerOverPanel(new Vector2(500,50),1440,900),Is.True);
            Assert.That(WeaponInteractionDemo.PointerOverPanel(new Vector2(500,850),1440,900),Is.True);
            Assert.That(WeaponInteractionDemo.PointerOverPanel(new Vector2(600,400),1440,900),Is.False);
        }
        [UnityTest]
        public IEnumerator AllStationsShootReloadAndResumeInterruptedMagazine()
        {
            EditorSceneManager.OpenScene(Scene);yield return new EnterPlayMode();Time.captureDeltaTime=1f/60;yield return null;
            var demo=Object.FindFirstObjectByType<WeaponInteractionDemo>();demo.KeyboardControls=false;
            Assert.That(demo.GetComponent<GunplayDemoOverlay>().VisualHints.GetComponent<Kocp.PlayerVisualHints.PlayerAimObstructionHint>(),Is.Not.Null);
            Assert.That(demo.View,Is.EqualTo(0));Assert.That(demo.Player.ControlsEnabled,Is.True);demo.SetView(1);
            bool complete=false;
            for(int frame=0;frame<2400;frame++)
            {
                complete=demo.Stations[0].Interruptions>0;
                foreach(var station in demo.Stations)complete&=station.ReloadCompletions>=2&&station.Hits>0;
                if(complete)break;
                yield return null;
            }
            foreach(var station in demo.Stations)
            {
                Assert.That(station.ReloadCompletions,Is.GreaterThanOrEqualTo(2),station.Title+" reloads");
                Assert.That(station.Hits,Is.GreaterThan(0),station.Title+" actual target hits");
                Assert.That(station.Weapons.State.ShotCount,Is.GreaterThan(0));
                Assert.That(station.Weapons.Animation.CurrentPose,Is.Not.Null);
            }
            Assert.That(complete,Is.True,"All demonstrations must make progress");Assert.That(demo.Stations[0].Interruptions,Is.GreaterThan(0));
            demo.SetView(0);Assert.That(demo.Player.ControlsEnabled,Is.True);
            Assert.That(demo.Camera.orthographic,Is.False);
            Assert.That(Vector3.Distance(demo.Camera.transform.position,demo.Player.transform.position+Vector3.up*.6f+Vector3.forward*1.2f),Is.EqualTo(demo.CameraArmLength).Within(.001f));
            demo.Player.enabled=false;
            for(int f=0;f<5;f++)yield return null;
            foreach(var target in demo.PracticeTargets)
            {
                Vector3 p=demo.Camera.WorldToViewportPoint(target.transform.position+Vector3.up*1.25f);
                Assert.That(p.y,Is.LessThan(.84f),"Practice target must remain below the header");
            }
            demo.TogglePlayerClose();Assert.That(demo.ClosePlayer,Is.True);Assert.That(demo.Camera.orthographic,Is.False);
            Assert.That(Vector3.Distance(demo.Camera.transform.position,demo.Player.transform.position+Vector3.up*1.05f),Is.EqualTo(demo.CloseArmLength).Within(.001f));
            demo.Player.Weapons.SetCommand(true,true,false,Vector3.forward*10);demo.SetView(2);yield return null;
            Assert.That(demo.Player.ControlsEnabled,Is.False);Assert.That(demo.Player.Motor.Velocity.sqrMagnitude,Is.LessThan(.01f));
            demo.SetSlowMotion(true);Assert.That(Time.timeScale,Is.EqualTo(.35f).Within(.001f));
            demo.enabled=false;Assert.That(Time.timeScale,Is.EqualTo(1));
            Time.captureDeltaTime=0;yield return new ExitPlayMode();
        }
        [UnityTearDown]
        public IEnumerator Cleanup(){Time.captureDeltaTime=0;Time.timeScale=1;if(Application.isPlaying)yield return new ExitPlayMode();}
    }
}
