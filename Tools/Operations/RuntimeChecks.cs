using System;
using System.Linq;
using Kocp.Operations;

static class RuntimeChecks
{
    static int assertions;
    static void Check(bool result,string message){assertions++;if(!result)throw new Exception(message);}
    static LoadoutPreset Preset()=>new LoadoutPreset{ClassId=1,PrimaryId=1,SecondaryId=3,HeavyRoundId=1,SkillId=1,Modules=new[]{1,2,3}};
    sealed class Effect:IModuleEffectBatch {public decimal ActualRestoration{get;set;}public int Calls;public void Commit(){Calls++;}}
    public static void Main()
    {
        var c=PlanningCatalog.Create();var p=Preset();Check(p.Validate(c).Length==0,"Valid preset");
        p.PrimaryAttachments[0]=new[]{2,6};Check(p.Validate(c).Length>0,"Cross-slot exclusion");
        p=Preset();p.PrimaryAttachments[0]=new[]{1,2,3};Check(p.Validate(c).Length>0,"Stage point cap");
        p=Preset();p.Modules=new[]{1,1,2};Check(p.Validate(c).Length>0,"Duplicate modules");
        p=Preset();var book=new PresetBook(c);Check(book.Save(0,p).Length==0,"Save");p.Modules[0]=24;Check(book.Get(1,0).Modules[0]==1,"Copy on save");
        var returned=book.Get(1,0);returned.Modules[0]=24;Check(book.Get(1,0).Modules[0]==1,"Copy on read");
        var progress=new MatchProgress(c);int components=0;Check(!progress.UpgradeAtSite(1,ref components),"Insufficient site stock");
        components=3;Check(progress.UpgradeAtSite(1,ref components)&&components==2,"First upgrade");
        Check(progress.UpgradeAtSite(1,ref components)&&components==0,"Second upgrade");Check(!progress.UpgradeFromReward(1),"Max tier reward");
        Check(!progress.UpgradeFromReward(3)&&!progress.EnhanceHeavy(false)&&progress.EnhanceHeavy(true),"Boss gate");
        var ammo=new ItemKey("Resource",1);var battery=new ItemKey("Resource",6);var bag=new ResourceBag(c,1,1);
        Check(bag.Add(ammo,30)==24,"Partial pickup");Check(!bag.AddWhole(battery,25)&&bag.Count(ammo)==24,"Atomic whole pickup");
        Check(!bag.Spend(ammo,5,()=>false)&&bag.Count(ammo)==24,"Failed effect refund");
        Check(bag.Spend(ammo,24,()=>{Check(bag.Add(ammo,1)==0,"Reentrant mutation rejected");return true;}),"Spend");
        Check(bag.Add(battery,1.239m)==1.23m,"Battery precision");
        Check(!bag.Spend(battery,.001m,()=>true),"Subprecision spend rejected");
        long now=0;var supplies=new ReinforcementSupplies(c,60,25000,()=>now);
        Check(supplies.SelectPreset(Preset()),"Free allocation");
        var grenade=new ItemKey("Throwable",1);
        Check(supplies.Buy(4,grenade,2)&&supplies.Budget==48,"Purchase");
        Check(!supplies.Support(1,grenade,1,()=>false)&&supplies.Purchased(grenade)==2,"Failed launch");
        Check(supplies.Support(1,grenade,1,()=>true),"Launch");
        Check(!supplies.Refund(grenade,2)&&supplies.Refund(grenade,1)&&supplies.Budget==54,"Only unused goods refundable");
        now=25000;Check(!supplies.Buy(4,grenade,1),"Deadline purchase");Check(supplies.Land().Count(ammo)==24,"Free ammunition lands");
        var interaction=new WorldInteraction(c);int commits=0;now=0;
        Check(interaction.Begin(4,now,()=>true,()=>{commits++;return true;}),"Begin confirmation");
        interaction.Advance(1999,false);Check(commits==0,"Read time");interaction.Advance(2000,false);interaction.Advance(3000,false);Check(commits==1,"One completion");
        Check(!interaction.Begin(1,3000,()=>true,()=>true)&&interaction.Outcome==InteractionOutcome.QuizRequired,"Quiz is not bypassed");
        interaction.Begin(4,3000,()=>true,()=>true);interaction.Advance(3100,true);Check(interaction.Outcome==InteractionOutcome.Cancelled,"Direct hit interruption");
        now=0;decimal score=0;var board=new ContractBoard(c,()=>now,id=>id<=2?1:2,(id,team,amount)=>{score+=amount;return true;});
        Check(board.Publish("clear",2,1,new[]{"a","b"},0),"Publish clearance");
        board.EnemyKilled("clear","a",2);Check(!board.ConfirmClearance("clear",1),"Targets remain");board.EnemyKilled("clear","b",1);
        Check(board.ConfirmClearance("clear",3)&&score==30,"Other team can confirm");Check(!board.ConfirmClearance("clear",1)&&score==30,"No double award");
        Check(!board.Claim("clear",1,new ResourceBag(c),progress),"Wrong team reward");
        var tiny=new ResourceBag(c,1,1);tiny.Add(battery,25);Check(!board.Claim("clear",3,tiny,progress),"Whole reward does not fit");
        Check(board.Claim("clear",3,new ResourceBag(c),progress)&&!board.Claim("clear",3,new ResourceBag(c),progress),"Reward claimed once");
        board.Publish("survey",5,1,new[]{"x","y"},.5m);Check(board.Survey("survey","x",1)&&!board.Survey("survey","x",2),"Shared survey dedup");Check(board.Survey("survey","y",2),"Survey completion");
        now=60000;Check(!board.Claim("survey",1,new ResourceBag(c),progress),"Claim expiry inclusive");
        var stock=new ResourceBag(c);stock.Add(battery,10);var billing=new ModuleBilling(c,stock);var effects=new[]{new Effect(),new Effect()};
        var execution=billing.Execute(1,new[]{2,3},true,0,0,id=>effects[id-2]);
        Check(execution.Applied==0&&stock.Count(battery)==10&&effects.All(e=>e.Calls==0),"Active aggregate payment atomic");
        stock.Add(battery,4);execution=billing.Execute(1,new[]{2,3},true,0,0,id=>effects[id-2]);
        Check(execution.Applied==2&&stock.Count(battery)==0,"Combined active effects");
        stock.Add(battery,1);var continuous=new ModuleBilling(c,stock);var firing=new Effect();
        for(int n=0;n<100;n++)continuous.Execute(4,new[]{14},false,n,.001m,id=>firing);
        Check(stock.Count(battery)==.8m&&firing.Calls==100,"Continuous billing retains fractional costs across ticks");
        Check(PresetCodec.TryDecode(PresetCodec.Encode(Preset()),c,out var restored)&&restored.Modules.SequenceEqual(new[]{1,2,3}),"Preset persistence roundtrip");
        now=0;var contracts=new ContractBoard(c,()=>now,id=>id<3?1:2,(id,team,amount)=>true);
        contracts.Publish("cargo",6,1,new[]{"crate"},1);Check(contracts.PickCargo("cargo",1),"Cargo pickup");contracts.PlayerDied(1);
        Check(contracts.PickCargo("cargo",3)&&contracts.Deliver("cargo",3),"Death drops cargo for another squad");
        contracts.Publish("elite",3,1,new[]{"elite-1"},0);contracts.EnemyKilled("elite","elite-1",2);
        Check(contracts.View("elite",1).Phase==ContractPhase.Failed,"Other squad kills assigned elite");
        contracts.Publish("bounty",7,1,new[]{"enemy-team"},0,2);Check(!contracts.BountyKill("bounty",2,2)&&contracts.BountyKill("bounty",2,1),"Bounty requires assigned target and owner");
        contracts.Publish("escort",8,1,new[]{"civilian"},0);contracts.EscortArrived("escort",false);
        Check(contracts.View("escort",1).Phase==ContractPhase.Failed,"Escort death fails task");
        contracts.BossDefeated();Check(!contracts.Publish("late",1,1,new[]{"new"},0),"Boss death stops new tasks");
        Console.WriteLine("PASS: "+assertions+" operations assertions.");
    }
}
