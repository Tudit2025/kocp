using System;
using System.Collections.Generic;
using UnityEngine;
using Kocp.WeaponAssets;
using Kocp.ProceduralAnimation;

namespace Kocp.WeaponGameplay
{
    // Consumes authored poses, wrist markers, reload paths, moving parts and visual recoil.
    public sealed class WeaponPoseDriver
    {
        readonly GameWeaponController owner;
        readonly SkeletonMetrics metrics;
        readonly HandSide primarySide, supportSide;
        readonly Pose equipmentSource;
        readonly Dictionary<Transform,Pose> rest=new Dictionary<Transform,Pose>();
        WeaponAssetBinding binding;
        Transform magazineParent;
        Pose magazineRest,gripInMagazine,lastHandLocal,lastPrimaryLocal,stageStartLocal,stagePrimaryLocal,recoverMagazine,recoverPrimaryLocal;
        float reloadBlend,holdBlend=1,recovery,stageStartWeight=1,supportWeight=1;
        Quaternion localRotation;
        Vector3 offset;
        bool initialized,stageRegripPrimary,recoverRegripPrimary;
        public float RecoveryRemaining=>recovery;
        public WeaponPoseDriver(GameWeaponController owner,SkeletonMetrics metrics)
        {
            this.owner=owner;this.metrics=metrics;primarySide=WeaponHandRoles.PrimaryFor(metrics);supportSide=WeaponHandRoles.SupportFor(metrics);
            // Equipment is authored in the character's rest frame. Legacy markers were on the
            // old trigger-hand side; the ammunition source follows the anatomical support side.
            Vector3 source=owner.Animation.Rig.transform.InverseTransformPoint(owner.AmmunitionSource.position);
            float supportX=supportSide==HandSide.Left?metrics.LeftShoulder.x:metrics.RightShoulder.x;
            source.x=Mathf.Abs(source.x)*Mathf.Sign(supportX);
            equipmentSource=new Pose(source,Quaternion.Inverse(owner.Animation.Rig.transform.rotation)*owner.AmmunitionSource.rotation);
        }
        Transform Root=>owner.Animation.Rig.transform;
        Pose ToLocal(Pose p)=>new Pose(Root.InverseTransformPoint(p.position),Quaternion.Inverse(Root.rotation)*p.rotation);
        Pose ToWorld(Pose p)=>new Pose(Root.TransformPoint(p.position),Root.rotation*p.rotation);
        static Pose World(Transform t)=>new Pose(t.position,t.rotation);
        public void Bind(WeaponAssetBinding value)
        {
            binding=value;rest.Clear();initialized=false;recovery=reloadBlend=0;supportWeight=stageStartWeight=1;
            foreach(var part in binding.movingParts)if(part.part&&!rest.ContainsKey(part.part))rest.Add(part.part,new Pose(part.part.localPosition,part.part.localRotation));
            if(binding.Magazine)
            {
                magazineParent=binding.Magazine.parent;magazineRest=new Pose(binding.Magazine.localPosition,binding.Magazine.localRotation);
                gripInMagazine=new Pose(binding.Magazine.InverseTransformPoint(binding.MagazineGrip.position),Quaternion.Inverse(binding.Magazine.rotation)*binding.MagazineGrip.rotation);
                binding.Magazine.gameObject.SetActive(owner.State.MagazineInstalled);
            }
            lastHandLocal=ToLocal(World(binding.SupportGrip));
            lastPrimaryLocal=ToLocal(World(binding.PrimaryGrip));
        }
        bool PrimaryOffGrip()
        {
            var last=ToWorld(lastPrimaryLocal);
            return Vector3.SqrMagnitude(last.position-binding.PrimaryGrip.position)>.000001f||
                Quaternion.Angle(last.rotation,binding.PrimaryGrip.rotation)>.1f;
        }
        public void StageStarted(ReloadStageSetting stage)
        {
            stageStartLocal=stage.hand=="Primary"?lastPrimaryLocal:lastHandLocal;
            stagePrimaryLocal=lastPrimaryLocal;stageStartWeight=supportWeight;
            stageRegripPrimary=PrimaryOffGrip();
        }
        public void EventCommitted(ReloadStageSetting stage)
        {
            if(!binding.Magazine)return;
            if(stage.eventName=="DetachMagazine")binding.Magazine.SetParent(owner.AmmunitionCarry,true);
            if(stage.eventName=="RequestFreshMagazine")
            {
                // A pooled visual represents the retained/replacement magazine. Ammo ownership stays in WeaponState.
                binding.Magazine.gameObject.SetActive(true);binding.Magazine.SetParent(owner.AmmunitionCarry,true);
            }
            if(stage.eventName=="InsertMagazine")RestoreMagazine();
        }
        public void Finish(bool cancelled)
        {
            recoverRegripPrimary=PrimaryOffGrip();
            recovery=.22f;stageStartLocal=lastHandLocal;recoverPrimaryLocal=lastPrimaryLocal;
            if(binding.Magazine)
            {
                recoverMagazine=World(binding.Magazine);
                if(!owner.State.MagazineInstalled){binding.Magazine.gameObject.SetActive(false);RestoreMagazine();}
            }
        }
        void RestoreMagazine()
        {binding.Magazine.SetParent(magazineParent,true);binding.Magazine.localPosition=magazineRest.position;binding.Magazine.localRotation=magazineRest.rotation;}
        public void Restore()
        {
            if(!binding)return;
            if(binding.Magazine){RestoreMagazine();binding.Magazine.gameObject.SetActive(owner.State.MagazineInstalled);}
            foreach(var pair in rest)if(pair.Key&&pair.Key!=binding.Magazine){pair.Key.SetLocalPositionAndRotation(pair.Value.position,pair.Value.rotation);pair.Key.localScale=Vector3.one;}
        }
        WeaponPoseSetting PoseNamed(string name)=>Array.Find(binding.profile.poses,p=>p.name==name);
        Pose SocketGrip()
        {
            var socket=binding.MagazineSocket;
            return new Pose(socket.TransformPoint(gripInMagazine.position),socket.rotation*gripInMagazine.rotation);
        }
        Transform FindMarker(string name)
        {
            switch(name)
            {
                case "SupportGrip":return binding.SupportGrip;case "PrimaryGrip":return binding.PrimaryGrip;
                case "LoadingPort":return binding.LoadingPort;case "FeedTray":return binding.FeedTray;
                case "Character.Equipment.AmmunitionSource":return owner.AmmunitionSource;
            }
            foreach(var handle in binding.ActionHandles)if(handle&&handle.name==name)return handle;
            return null;
        }
        Pose Target(ReloadStageSetting stage,float q,CharacterFrame frame,CharacterPose pose)
        {
            if(stage.targetMarker=="Character.Equipment.AmmunitionSource")
                return new Pose(frame.Point(PoseComposer.UpperPoint(equipmentSource.position,metrics,pose)),
                    frame.Rotation*PoseComposer.ChestRotation(pose)*equipmentSource.rotation);
            if(stage.targetMarker=="MagazineGrip"||stage.targetMarker=="MagazineSocket")
            {
                Pose p=SocketGrip();
                if(stage.eventName=="DetachMagazine")p.position+=binding.transform.TransformDirection(binding.magazineWithdrawalAxis)*binding.magazineWithdrawalDistance*q;
                return p;
            }
            Transform target=FindMarker(stage.targetMarker);
            if(!target)throw new InvalidOperationException("Unknown reload marker: "+stage.targetMarker);
            return World(target);
        }
        void MoveMagazine(Pose grip)
        {
            Quaternion rotation=grip.rotation*Quaternion.Inverse(gripInMagazine.rotation);
            binding.Magazine.SetPositionAndRotation(grip.position-rotation*gripInMagazine.position,rotation);
        }
        void MoveParts(ReloadStageSetting stage,float q)
        {
            foreach(var part in binding.movingParts)
            {
                if(part.role=="Magazine")continue;
                Pose original=rest[part.part];float value=0;
                if(part.role=="FeedCover"||part.role=="CylinderGate"||part.role=="Breech")
                {
                    value=owner.State.CoverOpen?1:0;
                    if(stage?.eventName=="OpenCover"||stage?.eventName=="OpenAction")value=q;
                    if(stage?.eventName=="CloseCover"||stage?.eventName=="CloseAction")value=1-q;
                }
                else if(part.role=="Bolt"||part.role=="Pump"||part.role=="CockingLever")
                {if(stage?.eventName=="CycleAction")value=Mathf.Sin(q*Mathf.PI);else value=owner.CycleVisual;}
                else if(part.role=="Cylinder")value=owner.State.ShotCount%owner.State.Definition.capacity;
                else if(part.role=="BowString"||part.role=="Cam")
                {
                    value=owner.State.NeedsCycle?1:0;
                    if(stage?.eventName=="CycleAction")value=1-q;
                    else if(owner.State.Definition.manualCycle)value=owner.CycleVisual;
                }
                else if(part.role=="Arrow")part.part.gameObject.SetActive(owner.State.Rounds>0);
                if(part.role=="BowString")
                {
                    // Each half pivots at its cam. Only the nock travels; the endpoints stay attached.
                    Vector3 from=original.rotation*part.handle.localPosition,to=from+part.localAxis*(part.visualTravel*value);
                    part.part.SetLocalPositionAndRotation(original.position,Quaternion.FromToRotation(from,to)*original.rotation);
                    part.part.localScale=Vector3.one*(to.magnitude/Mathf.Max(.001f,from.magnitude));
                }
                else if(part.angular)part.part.SetLocalPositionAndRotation(original.position,original.rotation*Quaternion.AngleAxis(part.visualTravel*value,part.localAxis));
                else part.part.SetLocalPositionAndRotation(original.position+part.localAxis*(part.visualTravel*value),original.rotation);
            }
        }
        float SprintWeight(AnimationInput input,CharacterPose pose)=>input.Sprint*(1-input.Aim)*(1-pose.Crouch)*Mathf.Clamp01(pose.Speed/metrics.Size);
        public void PrepareBody(AnimationInput input,float dt,CharacterPose pose)
        {
            if(!binding)return;
            var reload=PoseNamed("Reload");
            reloadBlend=Mathf.MoveTowards(reloadBlend,owner.IsReloading?1:0,dt/Mathf.Max(.05f,reload.transitionSeconds));
            holdBlend=Mathf.MoveTowards(holdBlend,owner.Holstered?0:1,dt*8);
            // Bladed shouldering advances the support-side shoulder towards the fore-end.
            // Sprint uses the reference running torso orientation and swings about the right stock.
            float torsoYaw=binding.profile.aimingTorsoYaw*(1-SprintWeight(input,pose))*(1-.35f*reloadBlend)*holdBlend*(1-owner.Runtime.SwitchPoseWeight);
            pose.ChestRotation*=Quaternion.Euler(0,torsoYaw,0);
        }
        public void Evaluate(CharacterFrame frame,AnimationInput input,float dt,CharacterPose pose)
        {
            if(!binding)return;
            dt=Mathf.Clamp(dt,0,.1f);
            var session=owner.Reload;var stage=session?.Stage;
            float q=stage==null?0:Mathf.SmoothStep(0,1,Mathf.Clamp01(session.Progress/Mathf.Max(.05f,stage.eventTimeNormalized)));
            var aim=PoseNamed("Aim");var sprint=PoseNamed("Sprint");var reload=PoseNamed("Reload");
            float s=SprintWeight(input,pose);
            Vector3 targetOffset=Vector3.Lerp(aim.offset,sprint.offset,s);
            targetOffset=Vector3.Lerp(targetOffset,reload.offset,reloadBlend);
            Vector3 chest=frame.Point(PoseComposer.UpperPoint(metrics.Chest,metrics,pose));
            Vector3 anchor=chest+frame.Rotation*(targetOffset*metrics.Size*frame.Scale);
            Vector3 direction=input.AimPoint-anchor;
            Quaternion aimRotation=direction.sqrMagnitude>.001f?Quaternion.LookRotation(direction,frame.Up):frame.Rotation;
            float aimWeight=Mathf.Max(input.Aim,owner.Runtime.WantsFire?1:0);
            Quaternion targetRotation=Quaternion.Slerp(WeaponPoseModel.ReadyRotation(frame,owner.Animation.Controller.ReadyPitch,direction),
                aimRotation*Quaternion.Euler(aim.euler),aimWeight);
            targetRotation=Quaternion.Slerp(targetRotation,frame.Rotation*Quaternion.Euler(sprint.euler),s);
            targetRotation=Quaternion.Slerp(targetRotation,frame.Rotation*Quaternion.Euler(stage!=null?stage.weaponTilt:reload.euler),reloadBlend);
            Quaternion relative=Quaternion.Inverse(frame.Rotation)*targetRotation;
            float transition=stage!=null?reload.transitionSeconds:s>.5f?sprint.transitionSeconds:aim.transitionSeconds;
            float blend=1-Mathf.Exp(-dt/Mathf.Max(.02f,transition*.35f));
            if(!initialized){offset=targetOffset;localRotation=relative;initialized=true;}
            offset=Vector3.Lerp(offset,targetOffset,blend);localRotation=Quaternion.Slerp(localRotation,relative,blend);
            // Carry motion is evaluated once by the animation core. Rotate the weapon first,
            // then derive both wrist targets from its markers; never offset hands independently.
            Vector3 carryEuler=pose.WeaponCarryEuler*((1-reloadBlend)*holdBlend);
            targetRotation=frame.Rotation*Quaternion.Euler(carryEuler)*localRotation;
            anchor=chest+frame.Rotation*(offset*metrics.Size*frame.Scale);
            float switchWeight=owner.Runtime.SwitchPoseWeight;
            // Release the shoulder and lower the whole weapon before deriving wrist targets.
            // The same neutral hand pose bridges different weapon lengths at the handoff.
            targetRotation=Quaternion.Slerp(targetRotation,frame.Rotation*Quaternion.Euler(70,0,0),switchWeight);
            anchor+=frame.Rotation*(new Vector3(0,-.22f,-.08f)*metrics.Size*frame.Scale*switchWeight);
            Quaternion recoilRotation=targetRotation*Quaternion.Euler(pose.WeaponRecoilEuler);
            if(binding.StockContact)
            {
                Vector3 stockLocal=binding.transform.InverseTransformPoint(binding.StockContact.position)*frame.Scale;
                Vector3 shouldered=WeaponPoseModel.ShoulderContact(frame,metrics,pose)-recoilRotation*stockLocal;
                // Reload tilt rotates around the same right shoulder. Blending to an absolute
                // chest offset transferred the butt to the opposite shoulder during every reload.
                anchor=Vector3.Lerp(anchor,shouldered,holdBlend*(1-switchWeight));
            }
            // Visual recoil is evaluated once in the animation core; this layer only consumes it.
            pose.WeaponPose=new Pose(anchor+targetRotation*(pose.WeaponRecoilPosition*frame.Scale),recoilRotation);
            // Keep the weapon itself in both arms' reachable workspace; never shorten the mesh
            // or move wrists away from their authored markers to conceal an unreachable hold.
            MoveParts(stage,q);
            Vector3 primaryLocal=binding.transform.InverseTransformPoint(binding.PrimaryGrip.position);
            Vector3 supportLocal=binding.transform.InverseTransformPoint(binding.SupportGrip.position);
            // A released hand may still be reaching a weapon marker (including the
            // fore-end during ReleaseSupport). Constrain that active point, not a
            // stale grip; a body-space pouch target must never pull the weapon.
            bool primaryHeld=true,supportHeld=true;
            if(stage!=null)
            {
                bool attached=stage.targetMarker!="Character.Equipment.AmmunitionSource";
                if(stage.hand=="Primary")
                {
                    primaryHeld=attached;
                    if(attached)primaryLocal=binding.transform.InverseTransformPoint(Target(stage,q,frame,pose).position);
                }
                else
                {
                    supportHeld=attached;
                    if(attached)supportLocal=Vector3.Lerp(binding.transform.InverseTransformPoint(Target(stage,q,frame,pose).position),supportLocal,stage.supportWeight);
                }
            }
            bool primaryLeft=primarySide==HandSide.Left;
            pose.WeaponPose.position=WeaponPoseModel.ReachableAnchor(frame,metrics,pose,
                primaryLeft?primaryLocal:supportLocal,primaryLeft?supportLocal:primaryLocal,
                primaryLeft?primaryHeld:supportHeld,primaryLeft?supportHeld:primaryHeld);
            pose.WeaponVisible=holdBlend>.01f&&switchWeight<.995f;
            binding.transform.SetPositionAndRotation(pose.WeaponPose.position,pose.WeaponPose.rotation);
            Pose support=World(binding.SupportGrip),primary=World(binding.PrimaryGrip);
            if(stage!=null)
            {
                Pose target=Target(stage,q,frame,pose),start=ToWorld(stageStartLocal);
                Pose hand=new Pose(Vector3.Lerp(start.position,target.position,q),Quaternion.Slerp(start.rotation,target.rotation,q));
                Vector3 arc=stage.approachOffset;
                if(stage.handPathOffsets!=null&&stage.handPathOffsets.Length>0)
                {float cursor=q*(stage.handPathOffsets.Length-1);int k=Mathf.FloorToInt(cursor);arc=Vector3.Lerp(stage.handPathOffsets[k],stage.handPathOffsets[Mathf.Min(k+1,stage.handPathOffsets.Length-1)],cursor-k);}
                hand.position+=target.rotation*arc*Mathf.Sin(q*Mathf.PI);
                supportWeight=Mathf.Lerp(stageStartWeight,stage.supportWeight,q);
                if(stage.hand=="Primary")primary=hand;
                else
                {
                    support=new Pose(Vector3.Lerp(hand.position,support.position,supportWeight),Quaternion.Slerp(hand.rotation,support.rotation,supportWeight));
                    // A hand already gripping the weapon follows its moving marker directly.
                    // Only blend back after an action actually released the trigger grip.
                    if(stageRegripPrimary)
                    {Pose primaryStart=ToWorld(stagePrimaryLocal);primary=new Pose(Vector3.Lerp(primaryStart.position,primary.position,q),Quaternion.Slerp(primaryStart.rotation,primary.rotation,q));}
                }
                if(binding.Magazine)
                {
                    bool remove=stage.eventName=="DetachMagazine";
                    if(remove||!owner.State.MagazineInstalled)
                    {if(binding.Magazine.gameObject.activeSelf)MoveMagazine(hand);}
                    else if(stage.eventName=="InsertMagazine")RestoreMagazine();
                }
            }
            else if(recovery>0)
            {
                recovery=Mathf.Max(0,recovery-dt);float t=Mathf.SmoothStep(0,1,1-recovery/.22f);Pose start=ToWorld(stageStartLocal);
                support=new Pose(Vector3.Lerp(start.position,support.position,t),Quaternion.Slerp(start.rotation,support.rotation,t));
                if(recoverRegripPrimary)
                {Pose primaryStart=ToWorld(recoverPrimaryLocal);primary=new Pose(Vector3.Lerp(primaryStart.position,primary.position,t),Quaternion.Slerp(primaryStart.rotation,primary.rotation,t));}
                if(binding.Magazine&&owner.State.MagazineInstalled)
                {Pose restWorld=new Pose(magazineParent.TransformPoint(magazineRest.position),magazineParent.rotation*magazineRest.rotation);binding.Magazine.SetPositionAndRotation(Vector3.Lerp(recoverMagazine.position,restWorld.position,t),Quaternion.Slerp(recoverMagazine.rotation,restWorld.rotation,t));if(recovery==0)RestoreMagazine();}
            }
            else supportWeight=1;
            if(stage==null&&owner.State.Definition.manualCycle&&owner.CycleVisual>0)
            {
                var action=Array.Find(binding.profile.reloadStages,value=>value.eventName=="CycleAction");
                var handle=action==null?null:FindMarker(action.targetMarker);
                if(handle)
                {
                    float weight=Mathf.SmoothStep(0,1,owner.CycleVisual);
                    var from=action.hand=="Primary"?primary:support;
                    var hand=new Pose(Vector3.Lerp(from.position,handle.position,weight),Quaternion.Slerp(from.rotation,handle.rotation,weight));
                    if(action.hand=="Primary")primary=hand;else support=hand;
                }
            }
            lastHandLocal=ToLocal(support);lastPrimaryLocal=ToLocal(primary);
            WeaponPoseSetting selected=stage!=null?reload:s>.5f?sprint:aim;
            Vector3 Hint(HandSide side,Vector3 authored)
            {
                Vector3 shoulder=PoseComposer.ArmOrigin(side,metrics,pose);
                bool right=(side==HandSide.Left?metrics.LeftShoulder.x:metrics.RightShoulder.x)>0;
                authored.x=Mathf.Abs(authored.x)*(right?1:-1);
                float upperLength=side==HandSide.Left?metrics.LeftUpperArmLength:metrics.RightUpperArmLength;
                Vector3 run=RunCycle.ElbowDirection(pose.GaitPhase,right)*upperLength;
                return frame.Point(shoulder+Vector3.Lerp(authored*metrics.Size,run,pose.RunArmSwing*(1-reloadBlend)));
            }
            float primaryCurl=binding.profile.primaryHandCurl,supportCurl=binding.profile.supportHandCurl;
            if(stage!=null)
            {
                if(stage.hand=="Primary")primaryCurl=stage.handCurl;
                else supportCurl=Mathf.Lerp(stage.handCurl,supportCurl,supportWeight);
            }
            var primaryTarget=new LimbTarget(primary.position,primary.rotation,Hint(primarySide,selected.primaryElbow),curl:primaryCurl);
            var supportTarget=new LimbTarget(support.position,support.rotation,Hint(supportSide,selected.supportElbow),curl:supportCurl);
            float primaryWeight=holdBlend*(1-switchWeight)*selected.primaryWeight,supportBlend=holdBlend*(1-switchWeight)*(stage!=null?1:selected.supportWeight);
            bool primaryInLeftSlot=primarySide==HandSide.Left;
            pose.LeftHand=AnimationMath.Blend(pose.LeftHand,primaryInLeftSlot?primaryTarget:supportTarget,primaryInLeftSlot?primaryWeight:supportBlend);
            pose.RightHand=AnimationMath.Blend(pose.RightHand,primaryInLeftSlot?supportTarget:primaryTarget,primaryInLeftSlot?supportBlend:primaryWeight);
        }
    }
}
