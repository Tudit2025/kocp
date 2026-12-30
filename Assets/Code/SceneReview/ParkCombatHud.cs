using System;
using System.Collections.Generic;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.WeaponGameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.SceneReview
{
    /// <summary>Park composition adapter. Reads existing systems and delegates equip commands.</summary>
    [DefaultExecutionOrder(1250)]
    public sealed class ParkCombatHud : MonoBehaviour
    {
        [Min(0)] public float HudSessionDuration = 25 * 60;
        double clockStarted;
        // The composition supplies a read-only clock; this remains the only writer of the HUD timer.
        public Func<float> RemainingSecondsSource { get; set; }
        public ParkVisualReview Review { get; private set; }
        public PlayerCombatHud View { get; private set; }
        readonly int[] indices = { -1, -1, -1 };
        readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        readonly WeaponAttachmentHudCache attachmentHud = new WeaponAttachmentHudCache();
        static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            {"300ss","MCX"}, {"bcar","SCAR 17"}, {"bm4","M4"}, {"gali","GALIL ARM"},
            {"hka","HK416"}, {"hks","MP5"}, {"hkt","MP7"}, {"m500","M500"},
            {"rambo","M60"}, {"sbar","SARB-15"}, {"sr25sr93j1","SR-25"}, {"sscm","CROSS"}
        };
        public int IndexAt(int slot) => slot >= 0 && slot < indices.Length ? indices[slot] : -1;

        public void Bind(ParkVisualReview review, PlayerCombatHud view)
        {
            if (View) View.WeaponSlotRequested -= SelectSlot;
            Review = review; View = view; clockStarted = Time.timeAsDouble; attachmentHud.Clear();
            for (int i = 0; i < indices.Length; i++) indices[i] = Review.Player.Weapons.SlotIndex(i);
            View.WeaponSlotRequested += SelectSlot;
            Synchronize();
        }

        public void SelectSlot(int slot)
        {
            if (!Review || !Review.isActiveAndEnabled || !Review.Player || !Review.FollowPlayer || Review.InspectPlayer || !Review.Player.ControlsAvailable) return;
            var weapons = Review.Player.Weapons;
            if (!weapons || !weapons.isActiveAndEnabled || (weapons.Combatant && !weapons.Combatant.Alive)) return;
            int index = IndexAt(slot);
            if (index >= 0 && index < weapons.Catalog.weapons.Length) Review.Player.CommandSink.Request(Kocp.PlayerControl.PlayerAction.EquipWeapon, index);
            Synchronize();
        }

        void Update()
        {
            if (!View || !Review || !Review.Player) return;
            var keyboard = Keyboard.current;
            if (keyboard == null || keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed || !Review.Player.PointerCaptured) return;
            if (keyboard.digit1Key.wasPressedThisFrame) SelectSlot(0);
            if (keyboard.digit2Key.wasPressedThisFrame) SelectSlot(1);
            if (keyboard.digit3Key.wasPressedThisFrame) SelectSlot(2);
        }

        void LateUpdate() => Synchronize();

        public void Synchronize()
        {
            if (!View || !Review || !Review.Player || !Review.Player.Weapons || Review.Player.Weapons.State == null) return;
            var weapons = Review.Player.Weapons;
            for (int i = 0; i < indices.Length; i++) indices[i] = weapons.SlotIndex(i);
            View.RemainingSeconds = Mathf.Max(0, RemainingSecondsSource != null ? RemainingSecondsSource() : HudSessionDuration - (float)(Time.timeAsDouble - clockStarted));
            View.Heading = Review.View ? Review.View.transform.eulerAngles.y : 0;
            View.CanInteract = Review.isActiveAndEnabled && Review.FollowPlayer && !Review.InspectPlayer && Review.Player.ControlsAvailable &&
                !Review.Player.PointerCaptured && (!weapons.Combatant || weapons.Combatant.Alive);
            View.ShowWeapon = !weapons.Holstered;
            View.SetWeapon(Read(weapons.State, true));
            for (int i = 0; i < indices.Length; i++)
                View.SetSlot(i, indices[i] >= 0 && indices[i] < weapons.Catalog.weapons.Length
                    ? Read(weapons.StateAt(indices[i]), indices[i] == weapons.CurrentIndex) : default);
            View.WeaponStatus = weapons.IsReloading ? "换弹中" : weapons.State.NeedsCycle ? "上膛中" :
                !weapons.State.MagazineInstalled || weapons.State.CoverOpen || weapons.State.Rounds == 0 ? "R  换弹" : "";
        }

        CombatHudWeapon Read(WeaponState state, bool selected)
        {
            string id = state.Definition.id;
            if (!icons.TryGetValue(id, out var icon)) { icon = state.Definition.hudIcon ? state.Definition.hudIcon : Resources.Load<Texture2D>("CombatHud/Weapons/" + id); icons[id] = icon; }
            return new CombatHudWeapon(id, Labels.TryGetValue(id, out var label) ? label : state.Definition.displayName, icon, state.Rounds, state.Reserve, selected, state.Definition.capacity, attachmentHud.Read(state.Definition));
        }

        void OnDisable() { if (View) View.Hide(); }
        void OnDestroy() { if (View) View.WeaponSlotRequested -= SelectSlot; }
    }
}
