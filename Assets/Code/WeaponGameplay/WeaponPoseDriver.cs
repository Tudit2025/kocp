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
        readonly Dictionary<Transform,Pose> rest=new Dictionary<Transform,Pose>();
        WeaponAssetBinding binding;
        Transform magazineParent;
        Pose magazineRest,gripInMagazine,lastHandLocal,lastPrimaryLocal,stageStartLocal,stagePrimaryLocal,recoverMagazine,recoverPrimaryLocal;
        Vector3 recoilPosition,recoilAngles;
        float reloadBlend,holdBlend=1,recovery,stageStartWeight=1,supportWeight=1;
        Quaternion localRotation;
        Vector3 offset;
        bool initialized;
        public float RecoveryRemaining=>recovery;
        public WeaponPoseDriver(GameWeaponController owner,SkeletonMetrics metrics){this.owner=owner;this.metrics=metrics;}
        Transform Root=>owner.Animation.Rig.transform;
        Pose ToLocal(Pose p)=>new Pose(Root.InverseTransformPoint(p.position),Quaternion.Inverse(Root.rotation)*p.rotation);
        Pose ToWorld(Pose p)=>new Pose(Root.TransformPoint(p.position),Root.rotation*p.rotation);
        static Pose World(Transform t)=>new Pose(t.position,t.rotation);
        public void Bind(WeaponAssetBinding value)
        {
            binding=value;rest.Clear();initialized=false;recovery=reloadBlend=0;supportWeight=stageStartWeight=1;recoilAngles=recoilPosition=Vector3.zero;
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
        public void StageStarted(ReloadStageSetting stage){stageStartLocal=stage.hand=="Primary"?lastPrimaryLocal:lastHandLocal;stagePrimaryLocal=lastPrimaryLocal;stageStartWeight=supportWeight;}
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
            recovery=.22f;stageStartLocal=lastHandLocal;recoverPrimaryLocal=lastPrimaryLocal;
            if(binding.Magazine)
            {
                recoverMagazine=World(binding.Magazine);
                if(!owner.State.MagazineInstalled){binding.Magazine.gameObject.SetActive(false);RestoreMagazine();}
            }
        }
        public void Shot()
        {
            var r=binding.profile.recoil;
            recoilPosition=Vector3.ClampMagnitude(recoilPosition+r.positionImpulse,r.maximumDistance);
            recoilAngles=Vector3.ClampMagnitude(recoilAngles+r.rotationImpulse,r.maximumAngle);
        }
        void RestoreMagazine()
        {binding.Magazine.SetParent(magazineParent,true);binding.Magazine.localPosition=magazineRest.position;binding.Magazine.localRotation=magazineRest.rotation;}
        public void Restore()
        {
            if(!binding)return;
            if(binding.Magazine){RestoreMagazine();binding.Magazine.gameObject.SetActive(owner.State.MagazineInstalled);}
            foreach(var pair in rest)if(pair.Key&&pair.Key!=binding.Magazine)pair.Key.SetLocalPositionAndRotation(pair.Value.position,pair.Value.rotation);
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
        Pose Target(ReloadStageSetting stage,float q)
        {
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
                if(part.role=="FeedCover")
                {
                    value=owner.State.CoverOpen?1:0;
                    if(stage?.eventName=="OpenCover")value=q;
                    if(stage?.eventName=="CloseCover")value=1-q;
                }
                else if(part.role=="Bolt"||part.role=="Pump")
                {if(stage?.eventName=="CycleAction")value=Mathf.Sin(q*Mathf.PI);else value=owner.CycleVisual;}
                if(part.angular)part.part.SetLocalPositionAndRotation(original.position,original.rotation*Quaternion.AngleAxis(part.visualTravel*value,part.localAxis));
                else part.part.SetLocalPositionAndRotation(original.position+part.localAxis*(part.visualTravel*value),original.rotation);
            }
        }
        public void Evaluate(CharacterFrame frame,AnimationInput input,float dt,CharacterPose pose)
        {
            if(!binding)return;
            dt=Mathf.Clamp(dt,0,.1f);
            var session=owner.Reload;var stage=session?.Stage;
            var low=PoseNamed("LowReady");var aim=PoseNamed("Aim");var sprint=PoseNamed("Sprint");var reload=PoseNamed("Reload");
            float a=input.Aim,s=input.Sprint*(1-a);reloadBlend=Mathf.MoveTowards(reloadBlend,stage!=null?1:0,dt/Mathf.Max(.05f,reload.transitionSeconds));
            holdBlend=Mathf.MoveTowards(holdBlend,owner.Holstered?0:1,dt*8);
            float torsoYaw=binding.profile.aimingTorsoYaw*(1-.4f*s)*(1-.35f*reloadBlend)*holdBlend;
            pose.ChestRotation*=Quaternion.Euler(0,torsoYaw,0);
            pose.HeadRotation=Quaternion.Euler(0,-torsoYaw,0)*pose.HeadRotation;
            Vector3 targetOffset=Vector3.Lerp(Vector3.Lerp(low.offset,aim.offset,a),sprint.offset,s);
            targetOffset=Vector3.Lerp(targetOffset,reload.offset,reloadBlend);
            Vector3 chest=frame.Point(PoseComposer.UpperPoint(metrics.Chest,metrics,pose));
            Vector3 anchor=chest+frame.Rotation*(targetOffset*metrics.Size*frame.Scale);
            Vector3 direction=input.AimPoint-anchor;
            Quaternion aimRotation=direction.sqrMagnitude>.001f?Quaternion.LookRotation(direction,frame.Up):frame.Rotation;
            Quaternion targetRotation=Quaternion.Slerp(frame.Rotation*Quaternion.Euler(low.euler),aimRotation,a);
            targetRotation=Quaternion.Slerp(targetRotation,frame.Rotation*Quaternion.Euler(sprint.euler),s);
            targetRotation=Quaternion.Slerp(targetRotation,frame.Rotation*Quaternion.Euler(stage!=null?stage.weaponTilt:reload.euler),reloadBlend);
            Quaternion relative=Quaternion.Inverse(frame.Rotation)*targetRotation;
            float transition=stage!=null?reload.transitionSeconds:a>.5f?aim.transitionSeconds:s>.5f?sprint.transitionSeconds:low.transitionSeconds;
            float blend=1-Mathf.Exp(-dt/Mathf.Max(.02f,transition*.35f));
            if(!initialized){offset=targetOffset;localRotation=relative;initialized=true;}
            offset=Vector3.Lerp(offset,targetOffset,blend);localRotation=Quaternion.Slerp(localRotation,relative,blend);
            var recoil=binding.profile.recoil;float decay=Mathf.Exp(-recoil.recoverySpeed*dt);recoilPosition*=decay;recoilAngles*=decay;
            targetRotation=frame.Rotation*localRotation;
            anchor=chest+frame.Rotation*(offset*metrics.Size*frame.Scale);
            if(binding.StockContact&&a>.01f&&reloadBlend<.99f)
            {
                Vector3 stockLocal=binding.transform.InverseTransformPoint(binding.StockContact.position);
                Vector3 shoulder=frame.Point(PoseComposer.ArmOrigin(HandSide.Right,metrics,pose));
                Vector3 distance=anchor+targetRotation*stockLocal-shoulder;
                float maximum=binding.profile.maximumStockDistance*frame.Scale;
                if(distance.magnitude>maximum)anchor-=(distance-Vector3.ClampMagnitude(distance,maximum))*a*(1-reloadBlend);
            }
            pose.WeaponPose=new Pose(anchor+targetRotation*recoilPosition,targetRotation*Quaternion.Euler(recoilAngles));
            // Keep the weapon itself in both arms' reachable workspace; never shorten the mesh
            // or move wrists away from their authored markers to conceal an unreachable hold.
            Vector3 primaryLocal=binding.transform.InverseTransformPoint(binding.PrimaryGrip.position);
            Vector3 supportLocal=binding.transform.InverseTransformPoint(binding.SupportGrip.position);
            Vector3 reachable=pose.WeaponPose.position;
            for(int iteration=0;iteration<4;iteration++)
            {
                Constrain(primaryLocal,HandSide.Right,metrics.RightArmLength);
                Constrain(supportLocal,HandSide.Left,metrics.LeftArmLength);
            }
            void Constrain(Vector3 local,HandSide side,float length)
            {
                Vector3 shoulder=frame.Point(PoseComposer.ArmOrigin(side,metrics,pose));
                Vector3 reach=reachable+pose.WeaponPose.rotation*local-shoulder;
                reachable-=reach-Vector3.ClampMagnitude(reach,length*frame.Scale*.96f);
            }
            pose.WeaponPose.position=reachable;
            pose.WeaponVisible=holdBlend>.01f;
            binding.transform.SetPositionAndRotation(pose.WeaponPose.position,pose.WeaponPose.rotation);
            float q=stage==null?0:Mathf.SmoothStep(0,1,Mathf.Clamp01(session.Progress/Mathf.Max(.05f,stage.eventTimeNormalized)));
            MoveParts(stage,q);
            Pose support=World(binding.SupportGrip),primary=World(binding.PrimaryGrip);
            if(stage!=null)
            {
                Pose target=Target(stage,q),start=ToWorld(stageStartLocal);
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
                    Pose primaryStart=ToWorld(stagePrimaryLocal);primary=new Pose(Vector3.Lerp(primaryStart.position,primary.position,q),Quaternion.Slerp(primaryStart.rotation,primary.rotation,q));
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
                Pose primaryStart=ToWorld(recoverPrimaryLocal);
                primary=new Pose(Vector3.Lerp(primaryStart.position,primary.position,t),Quaternion.Slerp(primaryStart.rotation,primary.rotation,t));
                if(binding.Magazine&&owner.State.MagazineInstalled)
                {Pose restWorld=new Pose(magazineParent.TransformPoint(magazineRest.position),magazineParent.rotation*magazineRest.rotation);binding.Magazine.SetPositionAndRotation(Vector3.Lerp(recoverMagazine.position,restWorld.position,t),Quaternion.Slerp(recoverMagazine.rotation,restWorld.rotation,t));if(recovery==0)RestoreMagazine();}
            }
            else supportWeight=1;
            if(stage==null&&binding.profile.id=="sscm"&&owner.CycleVisual>0&&binding.ActionHandles.Length>0)
            {
                var handle=binding.ActionHandles[0];float weight=Mathf.SmoothStep(0,1,owner.CycleVisual);
                primary=new Pose(Vector3.Lerp(primary.position,handle.position,weight),Quaternion.Slerp(primary.rotation,handle.rotation,weight));
            }
            lastHandLocal=ToLocal(support);lastPrimaryLocal=ToLocal(primary);
            WeaponPoseSetting selected=stage!=null?reload:a>.5f?aim:s>.5f?sprint:low;
            Vector3 Hint(HandSide side,Vector3 authored)
            {Vector3 shoulder=PoseComposer.ArmOrigin(side,metrics,pose);authored.x=Mathf.Abs(authored.x)*Mathf.Sign(side==HandSide.Left?metrics.LeftShoulder.x:metrics.RightShoulder.x);return frame.Point(shoulder+authored*metrics.Size);}
            var left=new LimbTarget(support.position,support.rotation,Hint(HandSide.Left,selected.supportElbow));
            var right=new LimbTarget(primary.position,primary.rotation,Hint(HandSide.Right,selected.primaryElbow));
            pose.LeftHand=AnimationMath.Blend(pose.LeftHand,left,holdBlend*(stage!=null?1:selected.supportWeight));
            pose.RightHand=AnimationMath.Blend(pose.RightHand,right,holdBlend*selected.primaryWeight);
        }
    }
}
