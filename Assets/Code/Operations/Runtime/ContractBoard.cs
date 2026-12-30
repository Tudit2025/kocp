using System;
using System.Collections.Generic;
using System.Linq;

namespace Kocp.Operations
{
    public enum ContractPhase { Available, Completed, Failed, Expired }
    public readonly struct ContractView
    {
        public readonly string Id;
        public readonly int Definition,Winner,Carrier,Progress,Required;
        public readonly decimal Score;
        public readonly long ClaimEndsAt;
        public readonly bool Claimed,PublicMarker;
        public readonly ContractPhase Phase;
        internal ContractView(string id,int definition,int winner,int carrier,int progress,int required,decimal score,long claimEndsAt,bool claimed,bool marker,ContractPhase phase)
        {Id=id;Definition=definition;Winner=winner;Carrier=carrier;Progress=progress;Required=required;Score=score;ClaimEndsAt=claimEndsAt;Claimed=claimed;PublicMarker=marker;Phase=phase;}
    }
    public sealed class ContractBoard
    {
        sealed class Instance
        {
            public string Id;public RuleRow Rule;public int Owner,TargetSquad,Carrier,Winner;
            public HashSet<string> Targets;public HashSet<string> Killed=new HashSet<string>();
            public Dictionary<int,HashSet<string>> Surveys=new Dictionary<int,HashSet<string>>();
            public decimal Score;public ContractPhase Phase;public long ClaimEndsAt;public bool Claimed,Committing;
        }
        readonly Catalog catalog;
        readonly Func<long> now;
        readonly Func<int,int> squad;
        readonly Func<string,int,decimal,bool> award;
        readonly Dictionary<string,Instance> instances=new Dictionary<string,Instance>();
        readonly Dictionary<int,string> tracked=new Dictionary<int,string>();
        bool ended,bossDead;
        public ContractBoard(Catalog catalog,Func<long> now,Func<int,int> participantSquad,Func<string,int,decimal,bool> awardScore)
        {this.catalog=catalog;this.now=now; squad=participantSquad;award=awardScore;}
        public bool Publish(string id,int definition,int ownerSquad,IEnumerable<string> targetIds,decimal difficulty,int targetSquad=0)
        {
            if(ended||bossDead||string.IsNullOrWhiteSpace(id)||instances.ContainsKey(id)||difficulty<0||difficulty>1)return false;
            var targets=new HashSet<string>(targetIds??Array.Empty<string>());if(targets.Count==0||targets.Any(string.IsNullOrWhiteSpace))return false;
            var rule=catalog.Row("Contract",definition);
            instances.Add(id,new Instance{Id=id,Rule=rule,Owner=ownerSquad,TargetSquad=targetSquad,Targets=targets,Score=rule.Number("minScore")+(rule.Number("maxScore")-rule.Number("minScore"))*difficulty});return true;
        }
        bool Available(string id,out Instance i)=>instances.TryGetValue(id,out i)&&!ended&&!i.Committing&&i.Phase==ContractPhase.Available;
        bool Finish(Instance i,int winner)
        {
            if(winner<=0)return false;i.Committing=true;
            try
            {
                if(!award(i.Id,winner,i.Score))return false;
                i.Winner=winner;i.Phase=ContractPhase.Completed;i.Carrier=0;i.ClaimEndsAt=checked(now()+i.Rule.Int("claimSec")*1000L);return true;
            }
            finally{i.Committing=false;}
        }
        public bool Track(int squadId,string id,bool isLeader)
        {if(!isLeader||!Available(id,out _))return false;tracked[squadId]=id;return true;}
        public string Tracked(int squadId)=>tracked.TryGetValue(squadId,out var id)?id:null;
        public bool PickCargo(string id,int player)
        {
            if(!Available(id,out var i)||squad(player)<=0||i.Carrier!=0||(i.Rule.Id!=1&&i.Rule.Id!=6))return false;
            i.Carrier=player;return true;
        }
        public void PlayerDied(int player)
        {foreach(var i in instances.Values)if(i.Carrier==player)i.Carrier=0;}
        public bool Deliver(string id,int player)
        {return Available(id,out var i)&&i.Carrier==player&&Finish(i,squad(player));}
        public bool EnemyKilled(string id,string target,int killerSquad)
        {
            if(!Available(id,out var i)||(i.Rule.Id!=2&&i.Rule.Id!=3)||!i.Targets.Contains(target)||!i.Killed.Add(target))return false;
            if(i.Rule.Id==3)
            {if(killerSquad!=i.Owner){i.Phase=ContractPhase.Failed;return true;}return Finish(i,killerSquad);}
            return i.Rule.Id==2;
        }
        public bool ConfirmClearance(string id,int player)
        {return Available(id,out var i)&&i.Rule.Id==2&&i.Killed.SetEquals(i.Targets)&&Finish(i,squad(player));}
        public bool Survey(string id,string location,int player)
        {
            if(!Available(id,out var i)||i.Rule.Id!=5||i.Rule.Int("surveyQuiz")!=0||!i.Targets.Contains(location))return false;
            int team=squad(player);if(team<=0)return false;
            if(!i.Surveys.TryGetValue(team,out var progress))i.Surveys.Add(team,progress=new HashSet<string>());
            if(!progress.Add(location))return false;
            return !progress.SetEquals(i.Targets)||Finish(i,team);
        }
        public bool BountyKill(string id,int victimSquad,int killerSquad)
        {return Available(id,out var i)&&i.Rule.Id==7&&victimSquad==i.TargetSquad&&killerSquad==i.Owner&&Finish(i,killerSquad);}
        public bool EscortArrived(string id,bool alive)
        {
            if(!Available(id,out var i)||i.Rule.Id!=8)return false;
            if(!alive){i.Phase=ContractPhase.Failed;return true;}return Finish(i,i.Owner);
        }
        public bool Claim(string id,int player,ResourceBag bag,MatchProgress progress)
        {
            if(ended||!instances.TryGetValue(id,out var i)||i.Committing||i.Phase!=ContractPhase.Completed||i.Claimed||now()>=i.ClaimEndsAt||squad(player)!=i.Winner)return false;
            bool ok=i.Rule.Has("resourceId")?bag.AddWhole(new ItemKey("Resource",i.Rule.Int("resourceId")),i.Rule.Number("quantity")):progress.UpgradeFromReward(i.Rule.Int("slotId"));
            if(ok)i.Claimed=true;return ok;
        }
        public ContractView View(string id,int viewerSquad)
        {
            var i=instances[id];int progress=i.Rule.Id==5?(i.Surveys.TryGetValue(viewerSquad,out var p)?p.Count:0):i.Killed.Count;
            return new ContractView(id,i.Rule.Id,i.Winner,i.Carrier,progress,i.Targets.Count,i.Score,i.ClaimEndsAt,i.Claimed,i.Rule.Int("publicMarker")==1,i.Phase);
        }
        public void BossDefeated(){bossDead=true;}
        public void EndMatch(){ended=true;foreach(var i in instances.Values)if(i.Phase==ContractPhase.Available)i.Phase=ContractPhase.Expired;}
    }
}
