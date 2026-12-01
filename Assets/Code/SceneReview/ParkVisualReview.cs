using Kocp.PlayerControl;
using Kocp.Combat;
using System;
using Kocp.Appearance;
using Kocp.PlayerVisualHints;
using Kocp.PlayerVisualHints.Combat;
using Kocp.PlayerVisualHints.Vision;
using Kocp.PlayerVisualHints.Weapons;
using Kocp.ProceduralAnimation;
using Kocp.WeaponGameplay;
using Kocp.Vegetation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.SceneReview
{
    // The player is authored in the scene; its posed editor preview is hidden in Play mode.
    [DefaultExecutionOrder(-350)]
    public sealed class ParkVisualReview : MonoBehaviour
    {
        public Camera View;
        public GameObject Markers;
        public Transform[] Billboards;
        public Vector3[] ViewTargets;
        public float[] ViewSizes;
        public float ViewPitch = 55, ViewYaw = 30;
        public GameObject PlayerPrefab;
        public WeaponGameInput ScenePlayer;
        public Transform PlayerPreview;
        public Transform SelectionMarker;
        public Transform PlayerActionPoints;
        public GameObject PreviewRoute;
        public DynamicGrassController Grass;
        public ParkGrassField GrassField;
        public bool FollowPlayer = true;
        public Vector3 FollowOffset = new Vector3(0, .9f, 0);
        public AppearanceSelection PlayerOutfit;
        public float PlayerYaw = 48;
        public string StartingWeaponId = "hka";
        public bool ShowHelp = true;
        public WeaponGameInput Player { get; private set; }
        public PlayerVisualHintSystem VisualHints { get; private set; }
        WeaponPlayerVisualSource weaponVisualSource;
        Vector3 spawnPosition, actionPointsPosition;
        Quaternion spawnRotation;

        void Start()
        {
            if ((!ScenePlayer && (!PlayerPrefab || !PlayerPreview)) || !View) return;
            spawnPosition = ScenePlayer ? ScenePlayer.transform.position : PlayerPreview.position;
            spawnRotation = ScenePlayer ? ScenePlayer.transform.rotation : Quaternion.Euler(0, PlayerYaw, 0);
            if (PlayerActionPoints) actionPointsPosition = PlayerActionPoints.position;
            var instance = ScenePlayer ? ScenePlayer.gameObject : Instantiate(PlayerPrefab, spawnPosition, Quaternion.Euler(0, PlayerYaw, 0));
            Player = instance.GetComponent<WeaponGameInput>();
            Player.Camera = View;
            Player.ShowHUD = false;
            Player.ControlsEnabled = true;
            Player.Weapons.StartingWeapon = Array.FindIndex(Player.Weapons.Catalog.weapons, w => w.id == StartingWeaponId);
            if (Player.Weapons.StartingWeapon < 0) throw new InvalidOperationException("Missing park player weapon: " + StartingWeaponId);
            Player.Weapons.Initialize();
            Player.Weapons.RequestEquip(Player.Weapons.StartingWeapon);
            var animation = instance.GetComponent<ProceduralAnimator>();
            animation.StateSource = Player;
            animation.AutomaticEvaluation = true;
            var appearance = instance.GetComponent<CharacterAppearance>();
            if (PlayerOutfit != null) appearance.Apply(PlayerOutfit);
            foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.enabled = true;
            if (PlayerPreview) PlayerPreview.gameObject.SetActive(false);
            if (PreviewRoute) PreviewRoute.SetActive(false);
            CreateVisualHints();
            SetView(0);
        }

        void CreateVisualHints()
        {
            var root = new GameObject("Player Visual Hints");
            root.transform.SetParent(transform, false);
            var source = root.AddComponent<CombatPlayerVisualSource>();
            source.Actor = Player.transform;
            source.Combatant = Player.Weapons.Combatant;
            weaponVisualSource = root.AddComponent<WeaponPlayerVisualSource>();
            weaponVisualSource.PlayerSource = source; weaponVisualSource.Weapons = Player.Weapons; weaponVisualSource.ViewCamera = View;
            VisualHints = root.AddComponent<PlayerVisualHintSystem>();
            VisualHints.Bind(weaponVisualSource);
            VisualHints.Register(root.AddComponent<PlayerCrosshairHint>());
            var ring = root.AddComponent<PlayerSelectionRingHint>();
            ring.Marker = SelectionMarker;
            ring.WorldOffset = SelectionMarker ? SelectionMarker.position - spawnPosition : Vector3.zero;
            VisualHints.Register(ring);
            VisualHints.Register(root.AddComponent<PlayerHealthHint>());
            var vision = root.AddComponent<ScreenSpaceVisionHint>();
            vision.ViewCamera = View;
            vision.IgnoreRoot = Player.transform;
            VisualHints.Register(vision);
            VisualHints.Tick();
        }

        public void SetView(int index)
        {
            if (!View || index < 0 || index >= ViewTargets.Length || index >= ViewSizes.Length) return;
            View.transform.rotation = Quaternion.Euler(ViewPitch, ViewYaw, 0);
            View.orthographicSize = ViewSizes[index];
            FollowPlayer = index == 0;
            var actor = Player ? Player : ScenePlayer;
            Vector3 target = FollowPlayer && actor ? actor.transform.position + FollowOffset : ViewTargets[index];
            View.transform.position = target - View.transform.forward * 34f;
            FaceMarkers();
        }

        public void FaceMarkers()
        {
            if (!View || Billboards == null) return;
            foreach (var marker in Billboards)
                if (marker) marker.rotation = View.transform.rotation * Quaternion.Euler(-90, 0, 0);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.digit1Key.wasPressedThisFrame) SetView(0);
            if (keyboard.digit2Key.wasPressedThisFrame) SetView(1);
            if (keyboard.digit3Key.wasPressedThisFrame) SetView(2);
            if (keyboard.mKey.wasPressedThisFrame && Markers) Markers.SetActive(!Markers.activeSelf);
            if (keyboard.hKey.wasPressedThisFrame) ShowHelp = !ShowHelp;
            if (keyboard.homeKey.wasPressedThisFrame) ResetPlayer();
            if (keyboard.f6Key.wasPressedThisFrame && Player && Player.Weapons.Combatant)
            {
                var target = Player.Weapons.Combatant;
                target.ApplyHit(HitZone.UpperChest, target.Health + target.TorsoArmor + 1, 5, -target.transform.forward);
            }
        }

        void LateUpdate()
        {
            FaceMarkers();
            if (!Player) return;
            if (weaponVisualSource) weaponVisualSource.ShowCrosshair = FollowPlayer && Player.CrosshairVisible;
            if (FollowPlayer) View.transform.position = Player.transform.position + FollowOffset - View.transform.forward*34;
            Vector3 displacement = Player.transform.position - spawnPosition;
            if (PlayerActionPoints) PlayerActionPoints.position = actionPointsPosition + displacement;
            if (Grass) Grass.UpsertInteractor(new GrassInteractorState(Player.GetInstanceID(),
                Player.transform.position, Player.Motor.Velocity, .65f, 1, .55f));
        }

        void OnDisable()
        {
            if (VisualHints) VisualHints.enabled = false;
            if (Grass && Player) Grass.RemoveInteractor(Player.GetInstanceID());
        }

        void OnEnable() { if (VisualHints) VisualHints.enabled = true; }
        void OnDestroy() { if (VisualHints) Destroy(VisualHints.gameObject); }

        public void ResetPlayer()
        {
            if (!Player) return;
            var ragdoll = Player.GetComponent<HumanoidRagdoll>();
            if (ragdoll && ragdoll.IsRagdoll)
            {
                if (Player.Weapons.Combatant) Player.Weapons.Combatant.ResetTarget();
                else ragdoll.ResetToAnimation();
            }
            var capsule = Player.GetComponent<CharacterController>();
            Player.Motor.Stop();
            capsule.enabled = false;
            Player.transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            capsule.enabled = true;
            SetView(0);
        }

        void OnGUI()
        {
            if (!ShowHelp) return;
            GUI.Box(new Rect(16, Screen.height - 66, 760, 54),
                "WASD Move   Shift Run   Ctrl / C Crouch   RMB Aim   LMB Fire   R Reload\n" +
                "1 Follow player   2 Entrance   3 Plaza   F6 Knock down   Home Reset   M Markers   H Help");
        }
    }
}
