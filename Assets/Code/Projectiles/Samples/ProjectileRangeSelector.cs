using Kocp.Throwables;
using Kocp.Throwables.Samples;
using Kocp.PlayerControl;
using Kocp.WeaponGameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.Projectiles.Samples
{
    // Training composition; selection never modifies a shared profile or an already released round.
    [DefaultExecutionOrder(-500)]
    public sealed class ProjectileRangeSelector : MonoBehaviour
    {
        public bool Open;
        public System.Func<string, bool> RequestRemote;
        public System.Func<bool> RequestTrigger;
        RigidbodyThrowableSpawner spawner;
        ThrowableSampleInput throwing;
        WeaponGameInput weaponInput;
        GameWeaponController weapons;
        bool restoreControls;
        string selected;
        void Awake()
        { throwing=GetComponent<ThrowableSampleInput>(); spawner=throwing?GetComponent<RigidbodyThrowableSpawner>():null; weaponInput=GetComponent<WeaponGameInput>(); weapons=GetComponent<GameWeaponController>(); }
        void Update()
        { if(weaponInput && weaponInput.ExternalActionActive && !Open)return; if(Keyboard.current!=null && Keyboard.current.f6Key.wasPressedThisFrame) SetOpen(!Open); }
        public void SetOpen(bool value)
        {
            if(value==Open)return;
            if(value)
            {
                restoreControls = throwing ? throwing.ControlsEnabled : weaponInput && weaponInput.ControlsEnabled;
                if(throwing)throwing.ControlsEnabled=false;
                if(weaponInput)weaponInput.SetControlsEnabled(false);
                if(weapons)weapons.ClearCommand();
            }
            else
            { if(throwing)throwing.ControlsEnabled=restoreControls;if(weaponInput)weaponInput.SetControlsEnabled(restoreControls); }
            Open=value;
        }
        void OnDisable(){if(Open)SetOpen(false);}
        public bool Select(ProjectileRecipe recipe)
        {
            if(recipe==null||!recipe.Profile)return false;
            if (RequestRemote != null) return RequestRemote(recipe.Id);
            if(spawner && recipe.Profile.Family==ProjectileFamily.HandGrenade)
            {
                if(throwing && throwing.AnimatedThrow && throwing.AnimatedThrow.Busy)return false;
                var prefab=Resources.Load<ThrowableProjectile>("Projectiles/Throwables/"+recipe.Id);
                if(!prefab)return false;
                spawner.Prefab=prefab;spawner.NextTriggerSettings=null;selected=recipe.Profile.Label;return true;
            }
            if(!weapons||!weapons.Catalog)return false;
            var family=recipe.Profile.Family;
            var delivery=family==ProjectileFamily.Rocket?WeaponDelivery.Rocket:family==ProjectileFamily.LauncherRound?WeaponDelivery.Grenade:WeaponDelivery.Bolt;
            if(family!=ProjectileFamily.Rocket&&family!=ProjectileFamily.LauncherRound&&family!=ProjectileFamily.Bolt)return false;
            for(int i=0;i<weapons.Catalog.weapons.Length;i++)
                if(weapons.Catalog.weapons[i].delivery==delivery)
                {weapons.RequestEquip(i);weapons.SelectedProjectileId=recipe.Id;selected=recipe.Profile.Label;return true;}
            return false;
        }
        void OnGUI()
        {
            if(!Open)return;
            var catalog=ProjectileCatalog.Load();if(!catalog)return;
            float x=Screen.width-340;
            GUI.Box(new Rect(x,48,324,680),"PROJECTILE ARMORY  /  F6 CLOSE");
            float y=80;
            GUI.Label(new Rect(x+14,y,300,22),spawner?"HAND GRENADES  /  F4 WEAPON RANGE":"HEAVY AMMO  /  F4 THROW RANGE");y+=30;
            foreach(var entry in catalog.Entries)
            {
                var p=entry.Profile;
                if(spawner?p.Family!=ProjectileFamily.HandGrenade:p.Family!=ProjectileFamily.Rocket&&p.Family!=ProjectileFamily.LauncherRound&&p.Family!=ProjectileFamily.Bolt)continue;
                var previous=GUI.color;GUI.color=p.WarningColor;
                if(p.HudIcon)GUI.DrawTexture(new Rect(x+16,y+3,28,28),p.HudIcon);
                GUI.color=previous;
                if(GUI.Button(new Rect(x+52,y,255,34),p.Label+"  /  "+p.EffectLabel))Select(entry);
                y+=39;
            }
            GUI.Label(new Rect(x+15,y+6,295,24),"Selected: "+selected);
            if(spawner)
            {
                var settings=spawner.NextTriggerSettings??spawner.Prefab.LaunchSettings;
                if(GUI.Button(new Rect(x+16,y+38,290,32),"INSTANCE TRIGGER: "+settings.Trigger+"  /  V"))
                { if (RequestTrigger != null) RequestTrigger(); else spawner.NextTriggerSettings=settings.Trigger==ProjectileTrigger.Timer?ProjectileLaunchSettings.Contact():ProjectileLaunchSettings.Timed(); }
                GUI.Label(new Rect(x+16,y+78,290,42),"Design default: timed fuse at hand release.\nTrigger changes affect the next throw only.");
            }
        }
        public void PresentSelection(string id)
        {
            var recipe = ProjectileCatalog.Load()?.Find(id); if (recipe == null || !recipe.Profile) return;
            selected = recipe.Profile.Label;
            if (weapons) weapons.SelectedProjectileId = id;
            if (spawner && recipe.Profile.Family == ProjectileFamily.HandGrenade)
            { var prefab = Resources.Load<ThrowableProjectile>("Projectiles/Throwables/" + id); if (prefab) spawner.Prefab = prefab; }
        }
    }
}
