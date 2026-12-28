using System;
using System.Linq;
using Kocp.Combat;
using Kocp.Health;
using Kocp.Spatial;
using UnityEngine;

namespace Kocp.Skills.Characters
{
    [DisallowMultipleComponent]
    public sealed class SkillActor : MonoBehaviour
    {
        public SkillDefinition[] Definitions;
        public DamageableTarget Owner;
        public LayerMask WorldMask = ~0;
        public Material BeamMaterial;
        public SkillSession Session { get; } = new SkillSession();
        public SkillDefinition Definition => Definitions != null && Index < Definitions.Length ? Definitions[Index] : null;
        public int Index { get; private set; }
        public SkillDelivery Mode { get; private set; }
        public GameObject Device { get; private set; }
        public event Action<GameObject> DeviceCreated;
        public DamageableTarget DeviceHealth { get; private set; }
        public string Notice { get; private set; } = "Choose a skill with 4-9; press J to prepare.";
        public bool HandsBusy => Session.Phase == SkillPhase.Prepared || (Session.Phase == SkillPhase.Active && Mode == SkillDelivery.HandService);
        public bool HoldingShield => Session.Phase == SkillPhase.Active && Mode == SkillDelivery.Attach && Definition && Definition.RestrictToSidearm;
        public float RemainingFraction => DeviceHealth ? Mathf.Clamp01(DeviceHealth.Health / DeviceHealth.MaximumHealth) : 0;
        public Vector3 AimPoint { get; private set; }
        GameObject preview;
        DamageableTarget priority, follow;
        Vector3 stationPoint;
        float nextEffect, beamTime;
        LineRenderer beam;
        bool bound;

        public void Initialize()
        {
            if (bound) return;
            if (!Owner) Owner = GetComponent<DamageableTarget>();
            if (!Owner) return;
            Owner.Incapacitated += Died; Owner.Reset += ResetLife; bound = true;
        }
        void Start() => Initialize();
        public bool Select(int index)
        {
            if (!HasSimulationAuthority) return RequestRemote?.Invoke(SkillCommand.Select, index) ?? false;
            if (Definitions == null || index < 0 || index >= Definitions.Length || Session.Phase == SkillPhase.Active) return false;
            Cancel(); Index = index; Notice = Definition.Label; return true;
        }
        public bool Prepare()
        {
            if (!HasSimulationAuthority) return RequestRemote?.Invoke(SkillCommand.Prepare, 0) ?? false;
            Initialize(); if (!Owner || !Owner.Alive || !Definition || !Session.Prepare()) return false;
            try
            {
                Definition.Validate(); preview = Instantiate(Definition.Prefab);
                foreach (var c in preview.GetComponentsInChildren<Collider>()) c.enabled = false;
                foreach (var t in preview.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2;
                Notice = "LMB: primary | RMB: secondary | J: cancel"; UpdatePreview(); return true;
            }
            catch { Session.Cancel(); ClearPreview(); throw; }
        }
        public void Cancel() { if (!HasSimulationAuthority) { RequestRemote?.Invoke(SkillCommand.Cancel, 0); return; } Session.Cancel(); ClearPreview(); }
        static void Dispose(GameObject go) { if(!go)return;go.SetActive(false);if(Application.isPlaying)Destroy(go);else DestroyImmediate(go); }
        void ClearPreview() { Dispose(preview); preview = null; }
        public void SetAim(Vector3 point) { if (float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z)) AimPoint = point; }
        public bool Use(bool secondary)
        {
            if (!HasSimulationAuthority) return RequestRemote?.Invoke(SkillCommand.Use, secondary ? 1 : 0) ?? false;
            if (!Owner || !Owner.Alive || !Definition) return false;
            if (Session.Phase == SkillPhase.Active && Mode == SkillDelivery.HandService) return Service();
            if (Session.Phase != SkillPhase.Prepared) return false;
            var mode = secondary ? Definition.Secondary : Definition.Primary;
            if (mode == SkillDelivery.Strike) return Strike(secondary);
            Vector3 point = transform.position;
            if ((mode == SkillDelivery.Ground || mode == SkillDelivery.Station) && !Placement(out point))
            { Notice = "Invalid placement: range, ground, space or obstruction."; return false; }
            if (mode == SkillDelivery.HandService && !ChooseTarget(transform.position, true, true))
            { Notice = "Aim at an injured ally (or your feet to heal yourself)."; return false; }
            bool ok = Session.Activate(Definition.Deposit, () => CreateDevice(mode, point));
            if (!ok) { Notice = "Not enough battery for deployment."; return false; }
            ClearPreview(); nextEffect = 0; Notice = "Active. Tap J to command; hold J for 1 second to recall.";
            if (mode == SkillDelivery.HandService) Service();
            return true;
        }
        public bool Placement(out Vector3 point)
        {
            point = WorldSpace.Nearest(transform, AimPoint);
            if ((point-transform.position).sqrMagnitude > Definition.DeployRange*Definition.DeployRange) return false;
            var hits = WorldSpace.RaycastAll(transform, point+Vector3.up*.4f, Vector3.down, 1.2f, WorldMask).OrderBy(h => h.distance);
            bool found = false;
            foreach (var h in hits)
            {
                if (WorldSpace.BelongsTo(h.collider.transform, transform) || WorldSpace.Component<DamageableTarget>(h.collider.transform) != null) continue;
                if (h.normal.y < .7f) return false;
                point = h.point+Vector3.up*.025f; found = true; break;
            }
            if (!found || !ClearLine(transform.position+Vector3.up, point+Vector3.up*.4f, null)) return false;
            // Preserve the authored deployment box, including translated geometry across seams.
            var bounds = PrefabBounds();
            var volume = new Bounds(point+bounds.center, bounds.size*.95f);
            foreach (var hit in WorldSpace.OverlapBox(transform, volume.center, volume.extents, WorldMask, QueryTriggerInteraction.Ignore))
                if (!WorldSpace.BelongsTo(hit.Collider.transform, transform)) return false;
            return true;
        }
        Bounds PrefabBounds()
        {
            var rs = Definition.Prefab.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }
        bool CreateDevice(SkillDelivery mode, Vector3 point)
        {
            GameObject created = null;
            try
            {
                created = Instantiate(Definition.Prefab); created.name = "Skill " + Definition.Id;
                Mode = mode; stationPoint = point; follow = Owner; priority = null;
                created.transform.position = mode == SkillDelivery.Ground ? point : mode == SkillDelivery.Station ? point+Vector3.up*1.7f : AttachedPosition(mode);
                created.transform.rotation = mode == SkillDelivery.Ground ? Quaternion.identity : transform.rotation;
                var b = PrefabBounds(); var col = created.AddComponent<BoxCollider>(); col.center = b.center; col.size = b.size;
                created.AddComponent<CombatAffiliation>().Team = Team(Owner);
                var health = created.AddComponent<DamageableTarget>();
                health.HealthConfiguration = new HealthSettings { MaximumHealth = Definition.Durability, MaximumArmor = 0, ArmorGrade = 0, RegenerationPerSecond = 0, CombatRestorationPerSecond = 0 };
                // Existing Combat currently requires four zones. All share one durability pool,
                // use multiplier 1, and sample successive vertical quarters of the device.
                health.Zones = Enumerable.Range(0,4).Select(i => new HitZoneSettings {
                    LocalCenter = b.center + Vector3.up * b.size.y * (.375f-i*.25f),
                    SphereRadius = Mathf.Max(.045f,b.size.y*.125f), InnerRadius = 0,
                    OuterRadius = Mathf.Max(.065f,Mathf.Min(b.extents.x,b.extents.z)) }).ToArray();
                health.ResetTarget();
                foreach (var own in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(col,own,true);
                Device = created; DeviceHealth = health;
                DeviceCreated?.Invoke(created); return true;
            }
            catch { Dispose(created); Device = null; DeviceHealth = null; throw; }
        }
        Vector3 AttachedPosition(SkillDelivery mode)
        {
            if (mode == SkillDelivery.Follow) return (follow ? follow.transform.position : transform.position)+transform.right*1.2f+Vector3.up*1.8f;
            return transform.TransformPoint(Definition.AttachOffset);
        }
        bool Strike(bool atFeet)
        {
            Vector3 point = atFeet ? transform.position+transform.forward*1.3f : WorldSpace.Nearest(transform, AimPoint);
            if (Vector3.ProjectOnPlane(point-transform.position,Vector3.up).magnitude > Definition.Range || !ClearLine(transform.position+Vector3.up,point+Vector3.up*.15f,null))
            { Notice = "Strike is out of reach or obstructed."; return false; }
            bool success = Session.UseOnce(Definition.Cost, () =>
            {
                foreach (var target in DamageableTarget.Active.ToArray())
                    if (Enemy(target) && Vector3.Distance(WorldSpace.Nearest(transform,point,target.transform.position),point)<1.8f && ClearLine(point+Vector3.up*.4f,target.ZoneCenter(0),target))
                        target.ApplyHit(HitZone.UpperChest,Definition.Amount,3,(WorldSpace.Nearest(transform,point,target.transform.position)-point).normalized);
                ShowBeam(transform.position+Vector3.up,point+Vector3.up*.12f); return true;
            });
            if (success) { ClearPreview(); Notice = "Hammer discharged."; } else Notice = "Not enough battery.";
            return success;
        }
        public void Command()
        {
            if (!HasSimulationAuthority) { RequestRemote?.Invoke(SkillCommand.Command, 0); return; }
            if (Session.Phase != SkillPhase.Active) return;
            if (Mode == SkillDelivery.HandService) { Recall(); return; }
            if (Mode == SkillDelivery.Station)
            { if (Placement(out var p)) { stationPoint = p; Notice = "Station point updated."; } return; }
            if (Mode == SkillDelivery.Follow)
            { follow = Pointed(true) ?? Owner; Notice = "Follow target updated."; return; }
            priority = Pointed(Definition.Effect == SkillEffect.Heal); Notice = priority ? "Priority target set." : "Automatic targeting.";
        }
        public void Recall()
        {
            if (!HasSimulationAuthority) { RequestRemote?.Invoke(SkillCommand.Recall, 0); return; }
            if (Session.Phase != SkillPhase.Active) { Cancel(); return; }
            float refund = Session.Recall(RemainingFraction); RemoveDevice(); Notice = $"Recalled: +{refund:F1} battery.";
        }
        void RemoveDevice()
        { Dispose(Device); Device = null; DeviceHealth = null; priority = follow = null; }
        public void Advance(float dt)
        {
            if (!HasSimulationAuthority) return;
            Initialize(); Session.Advance(dt);
            if (!Owner || !Owner.Alive) { Cancel(); Recall(); return; }
            UpdatePreview();
            if (beam) { beamTime-=dt; beam.enabled=beamTime>0; }
            if (Session.Phase != SkillPhase.Active) return;
            if (!DeviceHealth || !DeviceHealth.Alive) { Recall(); return; }
            if (Mode == SkillDelivery.Attach || Mode == SkillDelivery.HandService)
                Device.transform.SetPositionAndRotation(AttachedPosition(Mode),transform.rotation);
            else if (Mode == SkillDelivery.Follow || Mode == SkillDelivery.Station)
            {
                Vector3 destination = Mode == SkillDelivery.Follow ? AttachedPosition(Mode) : stationPoint+Vector3.up*1.7f;
                destination = WorldSpace.Nearest(transform, Device.transform.position, destination);
                Vector3 step = Vector3.MoveTowards(Device.transform.position,destination,5*dt);
                if (ClearLine(Device.transform.position,step,null)) Device.transform.position=step;
                foreach(var rotor in Device.GetComponentsInChildren<Transform>()) if(rotor.name.StartsWith("Rotor_")) rotor.Rotate(Vector3.up,1200*dt);
            }
            nextEffect-=dt;
            if (Definition.Effect == SkillEffect.Barrier || Mode == SkillDelivery.HandService || nextEffect>0) return;
            var target=ChooseTarget(Device.transform.position,Definition.Effect==SkillEffect.Heal,false);
            if (!target) return; // Idle devices do not auto-recall merely because the battery is empty.
            FireEffect(target); nextEffect=Definition.Interval;
        }
        void Update() => Advance(Time.deltaTime);
        void UpdatePreview()
        { if(preview) preview.transform.SetPositionAndRotation(transform.TransformPoint(new Vector3(.45f,.75f,.5f)),transform.rotation); }
        bool Service()
        {
            if(nextEffect>0) return false;
            var target=ChooseTarget(transform.position,true,true); if(!target) return false;
            bool ok=FireEffect(target); nextEffect=Definition.Interval; return ok;
        }
        bool FireEffect(DamageableTarget target)
        {
            bool healing=Definition.Effect==SkillEffect.Heal;
            float amount=healing?Mathf.Min(Definition.Amount,target.MaximumHealth-target.Health):Definition.Amount;
            float cost=healing?Definition.Cost*amount/Definition.Amount:Definition.Cost;
            if(amount<=0) return false;
            Vector3 origin=Device.transform.position+Vector3.up*.3f;
            bool ok=Session.Effect(cost,()=>
            {
                if(healing) { if(target.Heal(amount,Owner.GetInstanceID())<=0) return false; }
                else target.ApplyHit(HitZone.UpperChest,amount,3,(WorldSpace.Nearest(transform,origin,target.transform.position)-origin).normalized);
                ShowBeam(origin,WorldSpace.Nearest(transform,origin,target.ZoneCenter(0))); return true;
            });
            if(!ok && Session.Battery+ .00001f<cost) Recall();
            return ok;
        }
        DamageableTarget ChooseTarget(Vector3 origin,bool friendly,bool manual)
        {
            bool Valid(DamageableTarget t)=>t && t.Alive && t!=DeviceHealth && (friendly?Friendly(t)&&t.Health<t.MaximumHealth:Enemy(t)) &&
                Vector3.Distance(origin,WorldSpace.Nearest(transform,origin,t.transform.position))<=Definition.Range && ClearLine(origin+Vector3.up*.4f,t.ZoneCenter(0),t);
            if(manual) { var selected=Pointed(friendly); return Valid(selected)?selected:Vector3.Distance(WorldSpace.Nearest(transform,AimPoint),transform.position)<1.5f&&Valid(Owner)?Owner:null; }
            if(Valid(priority)) return priority;
            DamageableTarget best=null; float distance=float.MaxValue;
            foreach(var t in DamageableTarget.Active) if(Valid(t))
            { float d=(origin-WorldSpace.Nearest(transform,origin,t.transform.position)).sqrMagnitude; if(d<distance) {distance=d;best=t;} }
            return best;
        }
        DamageableTarget Pointed(bool friendly)
        {
            DamageableTarget best=null; float distance=1.5f;
            foreach(var t in DamageableTarget.Active)
            {
                if(!t || !t.Alive || t==DeviceHealth || !(friendly?Friendly(t):Enemy(t))) continue;
                float d=Vector3.ProjectOnPlane(WorldSpace.Nearest(transform,AimPoint,t.transform.position)-AimPoint,Vector3.up).magnitude;
                if(d<distance) {distance=d;best=t;}
            }
            return best;
        }
        static int Team(DamageableTarget t)=>t?t.GetComponent<ICombatAffiliation>()?.Team??-1:-1;
        bool Friendly(DamageableTarget t)=>t && WorldSpace.SharesSpace(transform,t.transform) && (t==Owner || (Team(Owner)>=0 && Team(t)==Team(Owner)));
        bool Enemy(DamageableTarget t)=>t && WorldSpace.SharesSpace(transform,t.transform) && t.Alive && t!=Owner && t!=DeviceHealth && Team(t)>=0 && Team(Owner)>=0 && Team(t)!=Team(Owner);
        public bool ClearLine(Vector3 from,Vector3 to,DamageableTarget target)
        {
            to = WorldSpace.Nearest(transform,from,to);
            Vector3 delta=to-from; if(delta.sqrMagnitude<.0001f) return true;
            foreach(var hit in WorldSpace.RaycastAll(transform,from,delta.normalized,delta.magnitude,WorldMask).OrderBy(h=>h.distance))
            {
                if(WorldSpace.BelongsTo(hit.collider.transform,transform) || (Device && WorldSpace.BelongsTo(hit.collider.transform,Device.transform))) continue;
                if(target && WorldSpace.Component<DamageableTarget>(hit.collider.transform)==target) return true;
                return false;
            }
            return true;
        }
        void ShowBeam(Vector3 start,Vector3 end)
        {
            if(!BeamMaterial) return;
            if(!beam) { var go=new GameObject("Skill feedback"); go.transform.SetParent(transform,false); beam=go.AddComponent<LineRenderer>(); beam.sharedMaterial=BeamMaterial; beam.positionCount=2; beam.startWidth=beam.endWidth=.035f; }
            beam.SetPosition(0,start); beam.SetPosition(1,end); beam.enabled=true; beamTime=.12f;
        }
        void Died(TargetHit hit) { Cancel(); Recall(); }
        public void TranslateOwner(Vector3 delta)
        {
            AimPoint += delta;
            if (preview) preview.transform.position += delta;
            if (Device && (Mode == SkillDelivery.Attach || Mode == SkillDelivery.HandService)) Device.transform.position += delta;
        }
        void ResetLife() { Cancel(); Recall(); }
        void OnDisable()
        {
            if (HasSimulationAuthority) { Cancel(); Recall(); }
            else { ClearPreview(); RemoveDevice(); }
            if (beam) beam.enabled = false;
        }
        void OnDestroy()
        { ClearPreview(); RemoveDevice(); if(bound && Owner) {Owner.Incapacitated-=Died;Owner.Reset-=ResetLife;} if(beam) Dispose(beam.gameObject); }
    
        public bool HasSimulationAuthority { get; set; } = true;
        public Func<SkillCommand, int, bool> RequestRemote;
        public SkillReplicaState CaptureReplica() => new SkillReplicaState { Index = Index, Mode = Mode,
            Phase = Session.Phase, Battery = Session.Battery, Deposit = Session.Deposit, Cooldown = Session.Cooldown,
            HasDevice = Device, HasPreview = preview, Position = Device ? Device.transform.position : default,
            Rotation = Device ? Device.transform.rotation : Quaternion.identity, Health = DeviceHealth ? DeviceHealth.CaptureReplica() : null,
            RotorRotations = Device ? Device.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Rotor_")).Select(t => t.localRotation).ToArray() : null,
            Beam = beam && beam.enabled, BeamStart = beam ? beam.GetPosition(0) : default, BeamEnd = beam ? beam.GetPosition(1) : default };
        public void ApplyReplica(SkillReplicaState s)
        {
            if (HasSimulationAuthority) throw new InvalidOperationException("Cannot overwrite an authoritative skill.");
            if (s == null || Definitions == null || s.Index < 0 || s.Index >= Definitions.Length) throw new ArgumentException("Invalid skill index.");
            bool changed = Index != s.Index || Mode != s.Mode;
            if (changed || !s.HasDevice) RemoveDevice();
            if (changed || !s.HasPreview) ClearPreview();
            Index = s.Index; Mode = s.Mode; Session.ApplyReplica(s.Phase, s.Battery, s.Deposit, s.Cooldown);
            if (s.HasDevice && !Device) CreateDevice(s.Mode, s.Position);
            if (Device)
            {
                Device.transform.SetPositionAndRotation(s.Position, s.Rotation);
                DeviceHealth.AutomaticSimulation = DeviceHealth.HasSimulationAuthority = false;
                if (s.Health != null) DeviceHealth.ApplyReplica(s.Health);
                var rotors = Device.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Rotor_")).ToArray();
                if (s.RotorRotations != null && s.RotorRotations.Length == rotors.Length)
                    for (int i = 0; i < rotors.Length; i++) rotors[i].localRotation = s.RotorRotations[i];
            }
            if (s.HasPreview && !preview)
            { preview = Instantiate(Definition.Prefab); foreach (var c in preview.GetComponentsInChildren<Collider>()) c.enabled = false; }
            UpdatePreview();
            if (s.Beam) ShowBeam(s.BeamStart, s.BeamEnd); else if (beam) beam.enabled = false;
        }
    
    }
}
