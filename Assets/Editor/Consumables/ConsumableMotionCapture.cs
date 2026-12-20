using System.IO;
using Kocp.Consumables.Characters;
using Kocp.ProceduralAnimation;
using Kocp.Throwables;
using Kocp.Throwables.Animation;
using Kocp.WeaponGameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kocp.Consumables.Editor
{
    public static class ConsumableMotionCapture
    {
        sealed class Ground : IGroundProbe
        { public bool Sample(Vector3 p, Vector3 up, float a, float b, out GroundContact hit) { hit = new GroundContact(new Vector3(p.x, 0, p.z), Vector3.up); return true; } }
        [MenuItem("Tools/KOCP/Consumables/Capture Medical Actions")]
        public static void Capture()
        {
            var scene = EditorSceneManager.NewPreviewScene(); var root = new GameObject("Medical actions"); SceneManager.MoveGameObjectToScene(root, scene);
            var previous = RenderTexture.active; var target = RenderTexture.GetTemporary(1600, 900, 24);
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                var camera = new GameObject("Camera").AddComponent<Camera>(); camera.transform.SetParent(root.transform); camera.scene = scene;
                camera.orthographic = true; camera.orthographicSize = 1.6f; camera.targetTexture = target;
                camera.transform.position = new Vector3(0, 2.6f, 6); camera.transform.LookAt(new Vector3(0, .95f, 0));
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.03f, .045f, .065f);
                var light = new GameObject("Key").AddComponent<Light>(); light.transform.SetParent(root.transform);
                light.type = LightType.Directional; light.intensity = 2; light.transform.rotation = Quaternion.Euler(45, 145, 0);
                var catalog = ConsumableCatalog.Load(); string[] ids = { "armor_repair", "first_aid", "recovery", "healing_spray" };
                for (int i = 0; i < ids.Length; i++)
                {
                    var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Appearance03/Player_Appearance.prefab"), root.transform);
                    actor.transform.position = new Vector3((1.5f - i) * 1.2f, 0, 0); actor.transform.rotation = Quaternion.Euler(0, -15, 0);
                    var animation = actor.GetComponent<ProceduralAnimator>(); animation.StateSource = null; animation.AutomaticEvaluation = false; animation.Initialize(new Ground());
                    var weapons = actor.GetComponent<GameWeaponController>(); weapons.Initialize();
                    weapons.Combatant.HealthConfiguration = Kocp.Health.HealthSettings.ForArmor(Kocp.Health.ArmorClass.Medium); weapons.Combatant.ResetTarget();
                    weapons.Combatant.ApplyHit(Kocp.Combat.HitZone.UpperChest, 80, 5);
                    var launcher = actor.AddComponent<ThrowableLauncher>(); launcher.Definition = catalog.ThrowSettings;
                    actor.AddComponent<RigidbodyThrowableSpawner>(); actor.AddComponent<ProceduralThrowAdapter>();
                    var controller = actor.AddComponent<ConsumableController>(); controller.Catalog = catalog; controller.Initialize();
                    var input = new AnimationInput { Grounded = true, Weapon = 1, AimPoint = actor.transform.position + Vector3.forward * 10 + Vector3.up };
                    for (int f = 0; f < 60; f++) { weapons.Tick(1f / 60); animation.Evaluate(input, 1f / 60); }
                    var item = catalog.Find(ids[i]); controller.Inventory.Add(item, 1);
                    if (!controller.Prepare(item) || !controller.Confirm()) throw new System.InvalidOperationException("Cannot preview " + ids[i]);
                    for (int f = 0; f < Mathf.RoundToInt(item.UseSeconds * 30); f++) { weapons.Tick(1f / 60); animation.Evaluate(input, 1f / 60); }
                    controller.SyncHeld();
                    var palm = animation.ReadThrowPose(controller.ThrowAnimation.Hand);
                    Debug.Log("MEDICAL_POSE " + item.Id + " hand=" + controller.ThrowAnimation.Hand +
                        " localPalm=" + actor.transform.InverseTransformPoint(palm.position) + " contact=" + item.ContactLocal);
                }
                camera.Render(); RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); image.Apply();
                Directory.CreateDirectory("output/consumables"); File.WriteAllBytes("output/consumables/actions.png", image.EncodeToPNG()); camera.targetTexture = null;
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(image); Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene); }
        }
        public static void Batch() { try { Capture(); EditorApplication.Exit(0); } catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); } }
    }
}
