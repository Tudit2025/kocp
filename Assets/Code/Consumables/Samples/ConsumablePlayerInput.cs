using System.Linq;
using Kocp.Spatial;
using System.Collections.Generic;
using Kocp.Consumables.Characters;
using Kocp.PlayerControl;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Trajectory;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.Consumables.Samples
{
    [DefaultExecutionOrder(-350)]
    public sealed class ConsumablePlayerInput : MonoBehaviour
    {
        public ConsumableController Actor;
        public WeaponGameInput Player;
        public PlayerThrowPreviewHint Preview;
        public bool AllowTrainingSupply;
        public bool InventoryOpen { get; private set; }
        PlayerCombatHud hud;
        Rect bag;
        string notice;
        float noticeUntil;
        bool suppressConfirm, pointerWasEnabled;
        GUIStyle label, small;
        Font font;

        bool Request(ConsumableCommand command, string item = null)
        {
            if (Actor.RequestRemote != null) return Actor.RequestRemote(command, item);
            switch (command)
            {
                case ConsumableCommand.Prepare: return Actor.Prepare(Actor.Catalog.Find(item));
                case ConsumableCommand.Confirm: return Actor.Confirm();
                case ConsumableCommand.Cancel: Actor.Cancel(); return true;
                default: return false;
            }
        }
        void Start()
        {
            if (!Actor) Actor = GetComponent<ConsumableController>();
            if (!Player) Player = GetComponent<WeaponGameInput>();
            Actor.Initialize();
            hud = FindFirstObjectByType<PlayerCombatHud>();
            Actor.Finished += Finished;
            if (!Actor.Sounds) Actor.Sounds = ConsumableAudioWorld.Ensure().Sounds;
        }
        void Finished(ConsumableDefinition item, bool success)
        { Notice(success ? item.Label + " · 已使用" : "使用未完成，物品保留"); suppressConfirm = true; }
        void Notice(string value) { notice = value; noticeUntil = Time.unscaledTime + 2.5f; }
        void Update()
        {
            if (!Actor || !Player || !Player.ControlsEnabled || !Actor.Target || !Actor.Target.Alive)
            { if (InventoryOpen) CloseInventory(); if (Actor && Actor.Prepared) Request(ConsumableCommand.Cancel); if (Player) Player.SetActionBlock(this, false); return; }
            var k = Keyboard.current; var m = Mouse.current; if (k == null || m == null) return;
            if (!m.leftButton.isPressed) suppressConfirm = false;
            if (k.bKey.wasPressedThisFrame) { if (InventoryOpen) CloseInventory(); else if (!Actor.Busy) OpenInventory(); }
            if (Actor.HasSimulationAuthority && AllowTrainingSupply && k.f7Key.wasPressedThisFrame)
            { foreach (var item in Actor.Catalog.Items) Actor.Inventory.Add(item, Mathf.Max(0, 2 - Actor.Inventory.Count(item))); Notice("训练补给已领取（仅训练场）"); }
            if (k.vKey.wasPressedThisFrame && !InventoryOpen && !Actor.Busy)
            {
                int n = 0;
                if (Actor.RequestRemote != null) Actor.RequestRemote.Invoke(ConsumableCommand.Pickup, null);
                else foreach (var pickup in new List<ConsumablePickup>(ConsumablePickup.Active)) if (pickup) n += pickup.TryTake(Actor);
                Notice(n > 0 ? "拾取 " + n + " 件" : "附近无可容纳的消耗品");
            }
            if (!InventoryOpen && Player.PointerCaptured)
            {
                if (k.gKey.wasPressedThisFrame) Ready(ConsumableSelection.Throwable(Actor.Catalog, Actor.Inventory));
                if (k.hKey.wasPressedThisFrame) Ready(ConsumableSelection.Medical(Actor.Catalog, Actor.Inventory, Actor.Target.Vitals));
                if (Actor.Prepared && Player.Camera)
                {
                    var ray = Player.Camera.ScreenPointToRay(Player.CrosshairScreenPosition);
                    var hits = WorldSpace.RaycastAll(transform, ray.origin, ray.direction, 1000, ~0)
                        .Where(h => !WorldSpace.BelongsTo(h.collider.transform, transform)).OrderBy(h => h.distance).ToArray();
                    if (hits.Length > 0) Actor.SetAimPoint(hits[0].point);
                    else
                    {
                        var floor = new Plane(Vector3.up, transform.position);
                        if (floor.Raycast(ray, out float distance)) Actor.SetAimPoint(ray.GetPoint(distance));
                    }
                    if (m.rightButton.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame) { Request(ConsumableCommand.Cancel); suppressConfirm = true; }
                    else if (!suppressConfirm && m.leftButton.wasPressedThisFrame)
                    { if (!Request(ConsumableCommand.Confirm)) Notice("当前无法使用"); suppressConfirm = true; }
                }
            }
            if (InventoryOpen && k.escapeKey.wasPressedThisFrame) CloseInventory();
            Player.SetActionBlock(this, InventoryOpen || Actor.Prepared || Actor.Busy);
        }
        void Ready(ConsumableDefinition item)
        {
            if (!item || !Request(ConsumableCommand.Prepare,item ? item.Id : null)) { Notice("没有符合当前需求的可用物品"); return; }
            suppressConfirm = true;
        }
        void OpenInventory()
        {
            Request(ConsumableCommand.Cancel);
            var point = Player.PointerCaptured ? Player.CrosshairScreenPosition : Mouse.current.position.ReadValue();
            pointerWasEnabled = Player.PointerCaptureEnabled; Player.SetPointerCaptureEnabled(false);
            Mouse.current.WarpCursorPosition(point);
            float width = 420, height = 422;
            bag = new Rect(Mathf.Clamp(point.x - width / 2, 8, Mathf.Max(8, Screen.width - width - 8)),
                Mathf.Clamp(Screen.height - point.y - height / 2, 8, Mathf.Max(8, Screen.height - height - 8)), width, height);
            InventoryOpen = true; Player.SetActionBlock(this, true);
        }
        void CloseInventory()
        {
            if (!InventoryOpen) return;
            if (Mouse.current != null) Player.UpdateAimPoint(Mouse.current.position.ReadValue());
            InventoryOpen = false; Player.SetPointerCaptureEnabled(pointerWasEnabled);
            Player.SetActionBlock(this, Actor && (Actor.Prepared || Actor.Busy));
            suppressConfirm = true;
        }
        void LateUpdate()
        {
            if (!Actor || !Player) return;
            bool visible = Player.isActiveAndEnabled && Player.ControlsEnabled && Actor.Target && Actor.Target.Alive;
            if (!hud) hud = FindFirstObjectByType<PlayerCombatHud>();
            if (hud && Player.isActiveAndEnabled && Actor.Target)
            {
                var grenade = Actor.Prepared && Actor.Prepared.IsThrowable ? Actor.Prepared : ConsumableSelection.Throwable(Actor.Catalog, Actor.Inventory);
                var medical = Actor.Prepared && !Actor.Prepared.IsThrowable ? Actor.Prepared : ConsumableSelection.Medical(Actor.Catalog, Actor.Inventory, Actor.Target.Vitals);
                hud.SetConsumable(0, Snapshot(grenade ? grenade : DisplayFallback(true))); hud.SetConsumable(1, Snapshot(medical ? medical : DisplayFallback(false)));
            }
            if (!Preview) return;
            if (!visible || InventoryOpen || !Actor.Prepared || !Actor.Prepared.IsThrowable || Actor.Busy || !Actor.Spawner.TryGetLaunchParameters(out var launch))
            { Preview.Hide(); return; }
            var origin = Actor.Animation.ReadThrowPose(Actor.ThrowAnimation.Hand).position;
            var anchor = transform.position; anchor.y = origin.y;
            var trajectory = new PlayerThrowPreviewState(origin, Actor.Launcher.PreviewVelocity(origin, default, default), launch.Gravity,
                launch.Radius, launch.Lifetime, anchor, launch.CollisionMask, launch.ReleaseMask,
                Actor.ThrowRange, transform.position);
            Preview.CurveColor = Preview.LandingColor = Actor.Prepared.Color;
            Preview.Present(new PlayerVisualState(transform.position, throwPreview: trajectory));
        }
        ConsumableDefinition DisplayFallback(bool throwable)
        {
            if (!Actor.Catalog) return null;
            ConsumableDefinition fallback = null;
            foreach (var item in Actor.Catalog.Items)
            {
                if (!item || item.IsThrowable != throwable) continue;
                if (!fallback) fallback = item;
                if (Actor.Inventory.Count(item) > 0) return item;
            }
            return fallback;
        }
        CombatHudConsumable Snapshot(ConsumableDefinition item) => item
            ? new CombatHudConsumable(item.Icon, item.Color, Actor.Inventory.Count(item), Actor.Prepared == item) : default;
        void EnsureStyles()
        {
            if (label != null) return;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "Arial" }, 16);
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 16, wordWrap = true };
            small = new GUIStyle(label) { fontSize = 12 };
        }
        void OnGUI()
        {
            if (!Actor || !Player || !Player.ControlsEnabled || !Actor.Target || !Actor.Target.Alive) return;
            EnsureStyles();
            if (InventoryOpen) DrawBag();
            if (Time.unscaledTime < noticeUntil) GUI.Label(new Rect(Screen.width / 2f - 240, Screen.height - 218, 480, 27), notice, label);
        }

        void DrawBag()
        {
            GUI.Box(bag, GUIContent.none);
            GUI.Label(new Rect(bag.x + 12, bag.y + 10, 390, 28), "消耗品  /  6 × 5", label);
            const float cell = 64;
            float x = bag.x + 18, y = bag.y + 46;
            for (int row = 0; row < 5; row++) for (int col = 0; col < 6; col++) GUI.Box(new Rect(x + col * cell, y + row * cell, cell - 3, cell - 3), GUIContent.none);
            foreach (var stack in Actor.Inventory.Stacks)
            {
                var r = new Rect(x + stack.X * cell, y + stack.Y * cell, stack.Item.Width * cell - 3, stack.Item.Height * cell - 3);
                var saved = GUI.color; GUI.color = stack.Item.Color;
                GUI.DrawTexture(new Rect(r.x + 9, r.y + 6, r.width - 18, r.height - 26), stack.Item.Icon, ScaleMode.ScaleToFit, true); GUI.color = saved;
                GUI.Label(new Rect(r.x + 5, r.yMax - 21, r.width - 6, 20), "×" + stack.Count, small);
                if (r.Contains(Event.current.mousePosition))
                {
                    GUI.Label(new Rect(bag.x + 12, bag.yMax - 48, 395, 23), stack.Item.Label + " · " + stack.Item.Width + "×" + stack.Item.Height, small);
                    if (Event.current.type == EventType.MouseDown && Event.current.button == 1)
                    {
                        if (Actor.RequestRemote != null) Actor.RequestRemote.Invoke(ConsumableCommand.Drop, stack.Item.Id);
                        else if (Actor.Inventory.Remove(stack.Item, 1) > 0) ConsumablePickup.Create(stack.Item, 1, transform.position + transform.forward * .7f + Vector3.up * .1f, transform);
                        Event.current.Use(); break;
                    }
                }
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { Ready(stack.Item); CloseInventory(); break; }
            }
            GUI.Label(new Rect(bag.x + 12, bag.yMax - 25, 395, 22), "左键准备 · 右键丢出一件 · B 关闭", small);
        }
        void OnDisable()
        {
            if (InventoryOpen && Player) CloseInventory();
            if (Player) Player.SetActionBlock(this, false);
            if (Actor) Request(ConsumableCommand.Cancel); if (Preview) Preview.Hide();
        }
        void OnDestroy()
        { if (Actor) Actor.Finished -= Finished; if (font) Destroy(font); }
    }
}
