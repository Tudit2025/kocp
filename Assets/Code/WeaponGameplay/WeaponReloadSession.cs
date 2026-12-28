using System;
using System.Collections.Generic;
using Kocp.WeaponAssets;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Deterministic stage clock. Each indexed stage can commit once, even across long frames.
    public sealed class WeaponReloadSession
    {
        readonly WeaponState state;
        readonly List<ReloadStageSetting> plan=new List<ReloadStageSetting>();
        int index;
        float elapsed;
        bool committed,cancelPending;
        public bool Active {get;private set;}
        public ReloadStageSetting Stage=>Active?plan[index]:null;
        public float Progress=>Active?Mathf.Clamp01(elapsed/Stage.seconds):0;
        public int StageIndex=>index;
        public event Action<ReloadStageSetting> StageStarted,EventCommitted;
        public event Action<bool> Finished;
        public WeaponReloadSession(WeaponState state){this.state=state;}
        public bool Begin()
        {
            if(Active)return false;
            var def=state.Definition;var feed=def.animationProfile.feedStyle;
            if(state.Rounds>=def.capacity&&state.MechanismReady)return false;
            if(state.Reserve==0&&state.MechanismReady&&state.Rounds>0)return false;
            if(state.Reserve==0&&state.Rounds==0&&state.MechanismReady)return false;
            plan.Clear();var source=def.animationProfile.reloadStages;
            if(source==null||source.Length==0)throw new InvalidOperationException("No reload profile");
            bool empty=state.Rounds==0;
            bool transfer=state.Rounds<def.capacity&&state.Reserve>0;
            foreach(var s in source)
            {
                if(s==null||!float.IsFinite(s.seconds)||s.seconds<.01f||!float.IsFinite(s.eventTimeNormalized)||s.eventTimeNormalized<0||s.eventTimeNormalized>1)throw new InvalidOperationException("Invalid reload timing");
                if(feed==FeedStyle.Tube&&(s.eventName=="RequestShell"||s.eventName=="InsertShell"))continue;
                if(feed==FeedStyle.Tube&&s.eventName=="CycleAction")
                {
                    var fetch=Array.Find(source,x=>x.eventName=="RequestShell");var insert=Array.Find(source,x=>x.eventName=="InsertShell");
                    if(fetch==null||insert==null)throw new InvalidOperationException("Tube profile needs fetch and insert stages");
                    int count=Math.Min(def.capacity-state.Rounds,state.Reserve);
                    for(int n=0;n<count;n++){plan.Add(fetch);plan.Add(insert);}
                }
                if(s.eventName=="CycleAction"&&!empty&&!state.NeedsCycle)continue;
                if(feed==FeedStyle.Magazine&&!transfer&&state.MagazineInstalled&&
                    (s.name=="ReachMagazine"||s.eventName=="DetachMagazine"||s.eventName=="RequestFreshMagazine"||s.eventName=="InsertMagazine"))continue;
                if(feed==FeedStyle.Belt&&!transfer&&s.eventName=="OpenCover")continue;
                if(feed==FeedStyle.Belt&&!transfer&&!state.CoverOpen&&s.eventName=="CloseCover")continue;
                if((s.name=="ReachMagazine"||s.eventName=="DetachMagazine")&&!state.MagazineInstalled)continue;
                if(s.eventName=="OpenCover"&&state.CoverOpen)continue;
                if((s.eventName=="RequestBelt"||s.eventName=="SeatBelt")&&(state.Rounds>=def.capacity||state.Reserve==0))continue;
                plan.Add(s);
            }
            if(plan.Count==0)return false;
            index=0;elapsed=0;committed=cancelPending=false;Active=state.Reloading=true;
            if(empty)state.NeedsCycle=true;
            StageStarted?.Invoke(Stage);return true;
        }
        public bool Cancel(bool force=false)
        {
            if(!Active)return true;
            if(!force&&!Stage.interruptible){cancelPending=true;return false;}
            End(true);return true;
        }
        public void Tick(float dt)
        {
            if(!float.IsFinite(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));
            int guard=0;
            while(Active&&dt>0)
            {
                if(++guard>2048)throw new InvalidOperationException("Reload plan too long");
                var stage=Stage;float step=Math.Min(dt,stage.seconds-elapsed);elapsed+=step;dt-=step;
                if(!committed&&elapsed+1e-6f>=stage.seconds*stage.eventTimeNormalized)
                {committed=true;Commit(stage.eventName);EventCommitted?.Invoke(stage);if(!Active)break;}
                if(elapsed+1e-6f<stage.seconds)break;
                if(cancelPending){End(true);break;}
                index++;elapsed=0;committed=false;
                if(index>=plan.Count){End(false);break;}
                StageStarted?.Invoke(Stage);
            }
        }
        void Commit(string name)
        {
            switch(name)
            {
                case "DetachMagazine":state.MagazineInstalled=false;break;
                case "InsertMagazine":state.Insert(state.Definition.capacity);state.MagazineInstalled=true;break;
                case "InsertShell":state.Insert(1);break;
                case "OpenCover":state.CoverOpen=true;break;
                case "OpenAction":state.CoverOpen=true;break;
                case "LoadCylinder":state.Insert(state.Definition.capacity);break;
                case "LoadRound":state.Insert(1);break;
                case "SeatBelt":state.Insert(state.Definition.capacity);break;
                case "CloseCover":state.CoverOpen=false;break;
                case "CloseAction":state.CoverOpen=false;break;
                case "CycleAction":state.CompleteCycle();break;
            }
        }
        void End(bool cancelled){Active=state.Reloading=false;cancelPending=false;Finished?.Invoke(cancelled);}
    
        internal void ApplyReplica(WeaponReplicaState s)
        {
            plan.Clear(); var stages = state.Definition.animationProfile.reloadStages;
            int source = Mathf.Clamp(s.ReloadStage, 0, stages.Length - 1);
            if (s.Reloading && stages.Length > 0) plan.Add(stages[source]);
            Active = s.Reloading && plan.Count > 0; index = 0;
            elapsed = Active ? s.ReloadProgress * plan[0].seconds : 0; committed = true;
        }
        internal int AuthoredStageIndex => Active ? Array.IndexOf(state.Definition.animationProfile.reloadStages, Stage) : 0;
    
    }
}
