using System.Linq;
using System.Globalization;
using Kocp.Inventory;
using Kocp.Operations;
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
        BackpackController backpack;
        int dragging=-1,dropIndex=-1;
        long dragId,dropId;
        Vector2 dragStart,dragOffset;
        bool dragged;
        string dropAmount="1";
        float Cell=54;
        string notice;
        float noticeUntil;
        bool suppressConfirm, pointerWasEnabled;
        GUIStyle label, small;
        Texture2D batteryIcon,ammoIcon;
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
            backpack=BackpackController.Attach(gameObject,Actor.HasSimulationAuthority);
            hud = FindFirstObjectByType<PlayerCombatHud>();
            Actor.Finished += Finished;
            if (!Actor.Sounds) Actor.Sounds = ConsumableAudioWorld.Ensure().Sounds;
        }
        void Finished(ConsumableDefinition item, bool success)
        { Notice(success ? item.Label + " · 已使用" : "使用未完成，物品保留"); suppressConfirm = true; }
        void Notice(string value) { notice = value; noticeUntil = Time.unscaledTime + 2.5f; }
        void Update()
        {
            if (!Actor || !Player || !Player.isActiveAndEnabled || !Player.ControlsAvailable || !Actor.Target || !Actor.Target.Alive)
            { if (InventoryOpen) CloseInventory(); if (Actor && Actor.Prepared) Request(ConsumableCommand.Cancel); if (Player) Player.SetActionBlock(this, false); return; }
            var k = Keyboard.current; var m = Mouse.current; if (k == null || m == null) return;
            if (!m.leftButton.isPressed) suppressConfirm = false;
            if (k.bKey.wasPressedThisFrame) { if (InventoryOpen) CloseInventory(); else if (!Actor.Busy) OpenInventory(); }
            if (Actor.HasSimulationAuthority && AllowTrainingSupply && Player.TrainingCommandsAllowed && k.f7Key.wasPressedThisFrame)
            { foreach (var item in Actor.Catalog.Items) Actor.Inventory.Add(item, Mathf.Max(0, 2 - Actor.Inventory.Count(item))); Notice("训练补给已领取（仅训练场）"); }
            if (k.vKey.wasPressedThisFrame && !InventoryOpen && !Actor.Busy)
            {
                bool requested=backpack.Request(new BackpackCommand {Action=BackpackAction.Pickup});
                Notice(requested ? "拾取请求已处理" : "附近无可容纳的物资");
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
            if(!backpack||!backpack.CanOperate)return;
            Request(ConsumableCommand.Cancel);
            var point = Player.PointerCaptured ? Player.CrosshairScreenPosition : Mouse.current.position.ReadValue();
            pointerWasEnabled = Player.PointerCaptureEnabled; Player.SetPointerCaptureEnabled(false);
            Mouse.current.WarpCursorPosition(point);
            Cell=Mathf.Max(16,Mathf.Min(54,(Screen.width-52f)/backpack.Bag.Width,(Screen.height-224f)/backpack.Bag.Height));
            float width = backpack.Bag.Width*Cell+36, height = backpack.Bag.Height*Cell+146;
            bag = new Rect(Mathf.Clamp(point.x - width / 2, 8, Mathf.Max(8, Screen.width - width - 8)),
                Mathf.Clamp(Screen.height - point.y - height / 2, 70, Mathf.Max(70, Screen.height - height - 8)), width, height);
            InventoryOpen = true; Player.SetActionBlock(this, true);
        }
        void CloseInventory()
        {
            if (!InventoryOpen) return;
            if (Mouse.current != null) Player.UpdateAimPoint(Mouse.current.position.ReadValue());
            InventoryOpen = false; dragging=dropIndex=-1; Player.SetPointerCaptureEnabled(pointerWasEnabled);
            Player.SetActionBlock(this, Actor && (Actor.Prepared || Actor.Busy));
            suppressConfirm = true;
        }
        void LateUpdate()
        {
            if (!Actor || !Player) return;
            bool visible = Player.isActiveAndEnabled && Player.ControlsAvailable && Actor.Target && Actor.Target.Alive;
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
            var bolt=new[]{new Vector2(35,2),new Vector2(14,28),new Vector2(27,28),new Vector2(19,50),new Vector2(43,21),new Vector2(30,21)};
            batteryIcon=HudDrawing.Texture(56,52,(x,y)=>HudDrawing.Inside(new Vector2(x,y),bolt)?1:0);
            ammoIcon=HudDrawing.Texture(56,52,(x,y)=>x>=20&&x<=36&&y>=6&&y<=46&&
                (y>=19||Mathf.Abs(x-28)<=(y-6)*8/13)?1:0);
        }
        void OnGUI()
        {
            if (!Actor || !Player || !Player.isActiveAndEnabled || !Player.ControlsAvailable || !Actor.Target || !Actor.Target.Alive) return;
            EnsureStyles();
            if (InventoryOpen) DrawBag();
            if(!InventoryOpen&&backpack)
            {
                var nearby=ResourcePickup.Active.Where(p=>p&&p.Distance(transform)<=2).OrderBy(p=>p.Distance(transform)).Take(3);
                int row=0;foreach(var p in nearby)GUI.Label(new Rect(Screen.width/2f-200,Screen.height/2f+60+row++*25,400,25),$"V 拾取 · {backpack.Label(p.Item)} × {backpack.Format(p.Item,p.Amount)}",small);
            }
            if (Time.unscaledTime < noticeUntil) GUI.Label(new Rect(Screen.width / 2f - 240, Screen.height - 218, 480, 27), notice, label);
        }

        void DrawBag()
        {
            if(!backpack)return;
            var inventory=backpack.Bag;var stacks=inventory.Snapshot();var e=Event.current;
            var background=GUI.color;GUI.color=new Color(.07f,.09f,.12f,.97f);
            GUI.DrawTexture(bag,Texture2D.whiteTexture);GUI.color=background;
            GUI.Label(new Rect(bag.x+12,bag.y+10,bag.width-24,28),$"背包  /  {inventory.Width} × {inventory.Height}",label);
            float x=bag.x+18,y=bag.y+46;
            for(int row=0;row<inventory.Height;row++)for(int col=0;col<inventory.Width;col++)
            {
                GUI.color=new Color(.18f,.22f,.27f);GUI.DrawTexture(new Rect(x+col*Cell,y+row*Cell,Cell-3,Cell-3),Texture2D.whiteTexture);
            }
            GUI.color=background;
            int hovered=-1;
            for(int i=0;i<stacks.Length;i++)
            {
                var stack=stacks[i];var spec=inventory.Specification(stack.Item);
                var r=new Rect(x+stack.X*Cell,y+stack.Y*Cell,spec.Int("width")*Cell-3,spec.Int("height")*Cell-3);
                var item=ConsumableItems.Find(Actor.Catalog,stack.Item);
                var color=GUI.color;
                GUI.color=item?item.Color:stack.Item.Id==6?new Color(1,.8f,.12f):stack.Item.Id==5?new Color(.7f,.4f,1):new Color(.4f,.85f,.75f);
                if(item&&item.Icon)GUI.DrawTexture(new Rect(r.x+6,r.y+4,r.width-12,r.height-23),item.Icon,ScaleMode.ScaleToFit,true);
                else GUI.DrawTexture(new Rect(r.x+6,r.y+3,r.width-12,r.height-22),stack.Item.Id==6?batteryIcon:ammoIcon,ScaleMode.ScaleToFit,true);
                GUI.color=color;
                GUI.Label(new Rect(r.x+4,r.yMax-22,r.width-5,20),backpack.Format(stack.Item,stack.Amount),small);
                if(r.Contains(e.mousePosition))hovered=i;
            }
            if(hovered>=0&&dropIndex<0)
            {
                var stack=stacks[hovered];var spec=inventory.Specification(stack.Item);
                GUI.Label(new Rect(bag.x+12,bag.yMax-91,bag.width-24,60),backpack.Label(stack.Item)+$" · {spec.Int("width")}×{spec.Int("height")}\n"+backpack.Tip(stack.Item),small);
                if(e.type==EventType.MouseDown&&e.button==1)
                {dropIndex=hovered;dropId=stack.Id;dropAmount=stack.Amount.ToString(CultureInfo.InvariantCulture);dragging=-1;e.Use();}
                else if(e.type==EventType.MouseDown&&e.button==0)
                {
                    dragging=hovered;dragId=stack.Id;dragStart=e.mousePosition;dragged=false;
                    dragOffset=e.mousePosition-new Vector2(x+stack.X*Cell,y+stack.Y*Cell);e.Use();
                }
            }
            if(dragging>=0)
            {
                dragging=System.Array.FindIndex(stacks,s=>s.Id==dragId);
                if(dragging>=0)
                {
                    if((e.mousePosition-dragStart).sqrMagnitude>25)dragged=true;
                    int col=Mathf.FloorToInt((e.mousePosition.x-dragOffset.x-x+Cell/2)/Cell);
                    int row=Mathf.FloorToInt((e.mousePosition.y-dragOffset.y-y+Cell/2)/Cell);
                    var spec=inventory.Specification(stacks[dragging].Item);
                    if(dragged)
                    {
                        var color=GUI.color;GUI.color=inventory.CanPlace(dragging,col,row)?new Color(.3f,1,.5f,.5f):new Color(1,.25f,.2f,.5f);
                        GUI.DrawTexture(new Rect(x+col*Cell,y+row*Cell,spec.Int("width")*Cell-3,spec.Int("height")*Cell-3),Texture2D.whiteTexture);GUI.color=color;
                    }
                    if(e.type==EventType.MouseUp&&e.button==0)
                    {
                        if(dragged)
                        {
                            if(!backpack.Request(new BackpackCommand {Action=BackpackAction.Move,StackId=dragId,X=col,Y=row}))Notice("无法放置，物资保留在原处");
                        }
                        else
                        {
                            var item=ConsumableItems.Find(Actor.Catalog,stacks[dragging].Item);
                            if(item){Ready(item);CloseInventory();}
                        }
                        dragging=-1;e.Use();
                    }
                }
            }
            if(dropIndex>=0)
            {
                dropIndex=System.Array.FindIndex(stacks,s=>s.Id==dropId);
                if(dropIndex<0){dropIndex=-1;Notice("库存已变化，请重新选择");}
                else
                {
                    var r=new Rect(bag.x+20,bag.y+80,bag.width-40,150);GUI.Box(r,GUIContent.none);
                    GUI.Label(new Rect(r.x+12,r.y+12,r.width-24,28),"丢弃 "+backpack.Label(stacks[dropIndex].Item),label);
                    dropAmount=GUI.TextField(new Rect(r.x+12,r.y+50,r.width-24,28),dropAmount,24);
                    if(GUI.Button(new Rect(r.x+12,r.y+96,100,30),"确认丢弃"))
                    {
                        bool ok=backpack.Request(new BackpackCommand {Action=BackpackAction.Drop,StackId=dropId,Amount=dropAmount});
                        Notice(ok?"丢弃请求已提交":"数量无效或库存已变化");dropIndex=-1;
                    }
                    if(GUI.Button(new Rect(r.xMax-112,r.y+96,100,30),"取消"))dropIndex=-1;
                }
            }
            GUI.Label(new Rect(bag.x+12,bag.yMax-28,bag.width-24,24),"拖动整理 · 点击取出 · 右键丢弃 · B 关闭",small);
        }
        void OnDisable()
        {
            if (InventoryOpen && Player) CloseInventory();
            if (Player) Player.SetActionBlock(this, false);
            if (Actor) Request(ConsumableCommand.Cancel); if (Preview) Preview.Hide();
        }
        void OnDestroy()
        { if (Actor) Actor.Finished -= Finished; if (font) Destroy(font); if(batteryIcon)Destroy(batteryIcon);if(ammoIcon)Destroy(ammoIcon); }
    }
}
