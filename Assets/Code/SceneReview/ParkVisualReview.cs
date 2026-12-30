using Kocp.PlayerControl;
using Kocp.Audio;
using Kocp.Audio.Footsteps;
using Kocp.Audio.Animation;
using Kocp.Combat;
using Kocp.Combat.Presentation;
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
        public float ViewPitch = 65, ViewYaw = 30;
        public Color VisionFogColor = new Color(.30f, .34f, .38f, 1);
        public Color VisionHatchColor = new Color(.8f, .8f, .8f, .05f);
        public GameObject PlayerPrefab;
        public WeaponGameInput ScenePlayer;
        public Transform PlayerPreview;
        public Transform SelectionMarker;
        public Transform PlayerActionPoints;
        public GameObject PreviewRoute;
        public DynamicGrassController Grass;
        public ParkGrassField GrassField;
        public bool FollowPlayer = true;
        [Range(PerspectiveCameraBoom.MinimumLength, PerspectiveCameraBoom.MaximumLength)]
        public float CameraArmLength = 15f;
        [Range(PerspectiveCameraBoom.MinimumLength, PerspectiveCameraBoom.MaximumLength)]
        public float InspectionArmLength = 10f;
        public float ScrollMetersPerNotch = 1f;
        [Min(0)] public float OrbitDegreesPerSecond = 90f;
        [Min(.001f)] public float OrbitDampingTime = .15f;
        float orbitVelocity;
        public Vector3 FollowOffset = new Vector3(0, .9f, 0);
        public bool InspectPlayer { get; private set; }
        public float CurrentArmLength => !FollowPlayer ? overviewArmLength : InspectPlayer ? InspectionArmLength : CameraArmLength;
        float overviewArmLength;
        Vector3 viewTarget;
        public AppearanceSelection PlayerOutfit;
        public float PlayerYaw = 48;
        public string StartingWeaponId = "hka";
        public bool ShowHelp = true;
        public WeaponGameInput Player { get; private set; }
        public PlayerVisualHintSystem VisualHints { get; private set; }
        public PlayerCombatHud CombatHud { get; private set; }
        public ParkCombatHud CombatHudAdapter { get; private set; }
        public SoundPlaybackSystem Sounds { get; private set; }
        public CharacterAudioListener Hearing { get; private set; }
        WeaponPlayerVisualSource weaponVisualSource;
        ScreenSpaceVisionHint visionHint;
        Vector3 spawnPosition, actionPointsPosition;
        Quaternion spawnRotation;

        void Start() => Initialize();

        public void Initialize()
        {
            if (Player) return;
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
            if (PlayerOutfit != null) appearance.Apply(appearance.Catalog.MigrateSelection(PlayerOutfit));
            foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.enabled = true;
            if (PlayerPreview) PlayerPreview.gameObject.SetActive(false);
            if (PreviewRoute) PreviewRoute.SetActive(false);
            CreateVisualHints();
            ShowHelp = false;
            SetView(0);
            CreateCharacterAudio();
        }

        void CreateCharacterAudio()
        {
            var root = new GameObject("Gameplay Audio"); root.transform.SetParent(transform, false);
            Sounds = root.AddComponent<SoundPlaybackSystem>();
            CharacterFootstepSetup.Attach(Player.gameObject, Sounds);
            DamageFeedbackWorld.AttachScene(root, Sounds, Player.Weapons.Combatant);
            // This scene's paving is visual-only; the baked map classifies the existing ground collider.
            var ground = GameObject.Find("ParkGround");
            if (ground)
            {
                var surface = ground.GetComponent<FootstepSurface>(); if (!surface) surface = ground.AddComponent<FootstepSurface>();
                surface.Kind = FootstepSurfaceKind.Grass;
                surface.Map = Resources.Load<FootstepSurfaceMap>("Audio/Footsteps/ParkSurfaceMap");
            }
            Hearing = root.AddComponent<CharacterAudioListener>();
            Hearing.Target = Player.transform; Hearing.CameraListener = View.GetComponent<AudioListener>();
            Hearing.ListeningYaw = ViewYaw; Hearing.Follow();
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
            VisualHints.Register(root.AddComponent<PlayerAimObstructionHint>());
            if (Markers) Markers.SetActive(false);
            if (SelectionMarker) SelectionMarker.gameObject.SetActive(false);
            if (PlayerActionPoints) PlayerActionPoints.gameObject.SetActive(false);
            var ring = root.AddComponent<PlayerVitalsRingHint>();
            ring.ViewCamera = View;
            VisualHints.Register(ring);
            CombatHud = root.AddComponent<PlayerCombatHud>();
            VisualHints.Register(CombatHud);
            CombatHudAdapter = root.AddComponent<ParkCombatHud>();
            CombatHudAdapter.Bind(this, CombatHud);
            var vision = root.AddComponent<ScreenSpaceVisionHint>();
            visionHint = vision;
            vision.FogColor = VisionFogColor;
            vision.HatchColor = VisionHatchColor;
            vision.ViewCamera = View;
            vision.IgnoreRoot = Player.transform;
            var characters = root.AddComponent<CombatVisionPresentation>(); characters.Bind(vision);
            weaponVisualSource.TargetVisibility = characters.CanSeeNow;
            var enemyMarker = root.AddComponent<EnemyMarkerHint>();
            enemyMarker.ShowAllies = true;
            enemyMarker.Observer = Player.Weapons.Combatant; enemyMarker.ViewCamera = View; enemyMarker.Visibility = characters;
            VisualHints.Register(enemyMarker);
            VisualHints.Register(vision);
            VisualHints.Tick();
        }

        public void SetView(int index)
        {
            if (!View || index < 0 || index >= ViewTargets.Length || index >= ViewSizes.Length) return;
            FollowPlayer = index == 0;
            InspectPlayer = false;
            var input = Player ? Player : ScenePlayer;
            if (input) input.SetPointerCaptureEnabled(FollowPlayer);
            viewTarget = ViewTargets[index];
            if (!FollowPlayer) overviewArmLength = ViewSizes[index] / Mathf.Tan(View.fieldOfView * Mathf.Deg2Rad * .5f);
            ApplyCamera();
            FaceMarkers();
        }

        public void SetInspectionView(bool value)
        {
            SetView(0);
            InspectPlayer = value;
            var input = Player ? Player : ScenePlayer;
            if (input) input.SetPointerCaptureEnabled(!value);
            ApplyCamera();
        }

        public void ScrollCamera(float delta)
        {
            if (!View) return;
            if (!FollowPlayer) PerspectiveCameraBoom.Scroll(ref overviewArmLength, delta, ScrollMetersPerNotch, this);
            else if (InspectPlayer) PerspectiveCameraBoom.Scroll(ref InspectionArmLength, delta, ScrollMetersPerNotch, this);
            else PerspectiveCameraBoom.Scroll(ref CameraArmLength, delta, ScrollMetersPerNotch, this);
            ApplyCamera();
        }

        void ApplyCamera()
        {
            if (!View) return;
            CameraArmLength = PerspectiveCameraBoom.ClampLength(CameraArmLength);
            InspectionArmLength = PerspectiveCameraBoom.ClampLength(InspectionArmLength);
            overviewArmLength = PerspectiveCameraBoom.ClampLength(overviewArmLength);
            var actor = Player ? Player : ScenePlayer;
            Vector3 target = FollowPlayer && actor ? actor.transform.position + FollowOffset : viewTarget;
            if (FollowPlayer && !InspectPlayer) target += WeaponAimView.Offset(actor);
            PerspectiveCameraBoom.Apply(View, target, Quaternion.Euler(InspectPlayer ? 30 : ViewPitch, ViewYaw, 0), CurrentArmLength);
        }

        public void RotateCamera(float input, float deltaTime)
        {
            PerspectiveCameraBoom.StepOrbit(ref ViewYaw, ref orbitVelocity, input, OrbitDegreesPerSecond, OrbitDampingTime, deltaTime);
            ApplyCamera();
        }

        public void FaceMarkers()
        {
            if (!View || Billboards == null) return;
            foreach (var marker in Billboards)
                if (marker) marker.rotation = View.transform.rotation * Quaternion.Euler(-90, 0, 0);
        }

        void Update()
        {
            RotateCamera(PerspectiveCameraBoom.ReadOrbit(), Time.unscaledDeltaTime);
            float scroll = PerspectiveCameraBoom.ReadScroll();
            if (scroll != 0) ScrollCamera(scroll);
            var keyboard = Keyboard.current;
            if (Player)
            {
                Player.SetPointerCaptureEnabled(FollowPlayer && !InspectPlayer);
                if (!Player.PointerCaptured && CombatHud && Mouse.current != null)
                    Player.ExternalPointerOverUI |= CombatHud.ContainsScreenPoint(Mouse.current.position.ReadValue());
            }
            if (keyboard == null) return;
            if (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) SetView(0);
                if (keyboard.digit2Key.wasPressedThisFrame) SetView(1);
                if (keyboard.digit3Key.wasPressedThisFrame) SetView(2);
            }
            if (keyboard.f1Key.wasPressedThisFrame) ShowHelp = !ShowHelp;
            if (keyboard.homeKey.wasPressedThisFrame) ResetPlayer();
            if (keyboard.f6Key.wasPressedThisFrame && Player && Player.TrainingCommandsAllowed && Player.Weapons.Combatant)
            {
                var target = Player.Weapons.Combatant;
                target.ApplyHit(HitZone.UpperChest, target.Health + target.Armor + 1, 5, -target.transform.forward);
            }
        }

        void LateUpdate()
        {
            ApplyCamera();
            FaceMarkers();
            if (!Player) return;
            Player.CameraFeedbackEnabled = FollowPlayer;
            if (weaponVisualSource) weaponVisualSource.ShowCrosshair = FollowPlayer && Player.CrosshairVisible;
            if (visionHint)
            {
                float multiplier = FollowPlayer && !InspectPlayer ? WeaponAimView.Multiplier(Player) : 1;
                visionHint.DistanceMultiplier = multiplier;
                visionHint.ViewAngle = WeaponAimView.Angle(multiplier);
            }
            Vector3 displacement = Player.transform.position - spawnPosition;
            if (PlayerActionPoints) PlayerActionPoints.position = actionPointsPosition + displacement;
            if (Grass) Grass.UpsertInteractor(new GrassInteractorState(Player.GetInstanceID(),
                Player.transform.position, Player.Motor.Velocity, .65f, 1, .55f));
        }

        void OnDisable()
        {
            orbitVelocity = 0;
            if (Sounds) Sounds.enabled = false;
            if (Hearing) Hearing.enabled = false;
            if (VisualHints) VisualHints.enabled = false;
            if (Grass && Player) Grass.RemoveInteractor(Player.GetInstanceID());
        }

        void OnEnable() { if (VisualHints) VisualHints.enabled = true; if (Sounds) Sounds.enabled = true; if (Hearing) Hearing.enabled = true; }
        void OnDestroy() { if (VisualHints) Destroy(VisualHints.gameObject); if (Sounds) Destroy(Sounds.gameObject); }

        public Action NetworkRespawn;
        public void BindNetworkPlayer(WeaponGameInput value)
        {
            if (!value) return; Player = ScenePlayer = value; value.Camera = View;
            if (Hearing) Hearing.Target = value.transform;
            if (weaponVisualSource) weaponVisualSource.Weapons = value.Weapons;
            if (visionHint) visionHint.IgnoreRoot = value.transform;
        }
        public void ResetPlayer()
        {
            if (Player && !Player.TrainingCommandsAllowed) return;
            if (NetworkRespawn != null) { NetworkRespawn(); return; }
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
            GUI.Box(new Rect(16, Screen.height - 86, 760, 74),
                "WASD Move   Shift Run   Ctrl / C Crouch   RMB Aim   LMB Fire   R Reload\n" +
                "Wheel Zoom (10-15m)   Q/E Orbit   Z Weapon   X Rack\n" +
                "1/2/3 Weapon slots   Alt+1/2/3 Camera   F6 Knock down   Home Reset   M Markers   F1 Help");
        }
    }
}
