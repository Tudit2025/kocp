using System.Collections;
using System.IO;
using System.Linq;
using Kocp.Consumables.Samples;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Kocp.Inventory.Tests
{
    public sealed class BackpackSceneTests
    {
        InputSettings originalSettings,testSettings;
        Keyboard keyboard;Mouse mouse;
        [UnityTearDown]public IEnumerator LeavePlay()
        {
            if(originalSettings)InputSystem.settings=originalSettings;
            if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);
            if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);
            if(testSettings)Object.DestroyImmediate(testSettings);
            if(Application.isPlaying)yield return new ExitPlayMode();EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
        [UnityTest]public IEnumerator DefaultGameplayHasUnifiedBackpackAndKeyboardOverlay()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/RandomLoopMap.unity");
            yield return new EnterPlayMode();
            originalSettings=InputSystem.settings;testSettings=Object.Instantiate(originalSettings);
            testSettings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            testSettings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            testSettings.updateMode=InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;InputSystem.settings=testSettings;
            keyboard=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();
            yield return null;yield return null;
            var inputs=Object.FindObjectsByType<ConsumablePlayerInput>(FindObjectsSortMode.None);
            var ui=inputs.First(p=>p.isActiveAndEnabled&&p.Player&&p.Player.isActiveAndEnabled&&p.Player.ControlsAvailable);
            var backpack=ui.GetComponent<BackpackController>();Assert.That(backpack,Is.Not.Null);
            Assert.That(backpack.Bag,Is.SameAs(ui.Actor.Inventory.Bag));
            foreach(var item in ui.Actor.Catalog.Items)ui.Actor.Inventory.Add(item,1);
            InputSystem.QueueStateEvent(mouse,new MouseState {position=new Vector2(Screen.width*.5f,Screen.height*.5f)});
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.B));yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
            Assert.That(ui.InventoryOpen,Is.True,$"Controls={ui.Player.ControlsAvailable}, bag={backpack.CanOperate}, alive={ui.Actor.Target.Alive}, busy={ui.Actor.Busy}");
            foreach(var other in inputs.Where(p=>p.Player&&!p.Player.isActiveAndEnabled))Assert.That(other.InventoryOpen,Is.False,"Disabled player inputs cannot open an overlay.");
            string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../output/Inventory/backpack.png"));Directory.CreateDirectory(Path.GetDirectoryName(output));
            ScreenCapture.CaptureScreenshot(output);
            yield return null;yield return null;yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.B));yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
            Assert.That(ui.InventoryOpen,Is.False);
            Assert.That(ui.Player.ExternalActionActive,Is.False);
        }
    }
}
