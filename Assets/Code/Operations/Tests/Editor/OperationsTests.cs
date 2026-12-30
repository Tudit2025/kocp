using NUnit.Framework;
using System.Linq;

namespace Kocp.Operations.Tests
{
    public sealed class OperationsTests
    {
        static LoadoutPreset Preset()=>new LoadoutPreset{ClassId=1,PrimaryId=1,SecondaryId=3,HeavyRoundId=1,SkillId=1,Modules=new[]{1,2,3}};
        [Test] public void SavedPresetRoundTripsEveryStageAndRejectsCorruption()
        {
            var c=PlanningCatalog.Create();var p=Preset();p.PrimaryAttachments[1]=new[]{1,2};
            Assert.That(PresetCodec.TryDecode(PresetCodec.Encode(p),c,out var read),Is.True);
            Assert.That(read.PrimaryAttachments[1],Is.EqualTo(new[]{1,2}));
            Assert.That(PresetCodec.TryDecode("1|bad",c,out _),Is.False);
            p.Modules=new[]{1,1,3};Assert.That(PresetCodec.TryDecode(PresetCodec.Encode(p),c,out _),Is.False);
        }
        [Test] public void FailedRewardDoesNotTakeTheTeamClaim()
        {
            var c=PlanningCatalog.Create();var board=new ContractBoard(c,()=>0,id=>1,(id,team,score)=>true);
            board.Publish("delivery",1,1,new[]{"cargo"},0);board.PickCargo("delivery",1);board.Deliver("delivery",1);
            var full=new ResourceBag(c,1,1);full.Add(new ItemKey("Resource",1),24);
            Assert.That(board.Claim("delivery",1,full,new MatchProgress(c)),Is.False);
            var roomy=new ResourceBag(c);Assert.That(board.Claim("delivery",2,roomy,new MatchProgress(c)),Is.True);
            Assert.That(roomy.Count(new ItemKey("Resource",6)),Is.EqualTo(25));
        }
        [Test] public void SupportCannotSpendFreeAllocationAndFailedEmissionKeepsPurchasedStock()
        {
            var c=PlanningCatalog.Create();var s=new ReinforcementSupplies(c,60,25000,()=>0);s.SelectPreset(Preset());
            var ammo=new ItemKey("Resource",1);Assert.That(s.Support(2,ammo,1,()=>true),Is.False);
            Assert.That(s.Buy(1,ammo,1),Is.True);Assert.That(s.Support(2,ammo,12,()=>false),Is.False);
            Assert.That(s.Purchased(ammo),Is.EqualTo(12));Assert.That(s.Refund(ammo,1),Is.True);Assert.That(s.Budget,Is.EqualTo(60));
        }
        [Test] public void InteractionsRevalidateAtCompletionAndNeverBypassQuiz()
        {
            var i=new WorldInteraction(PlanningCatalog.Create());bool eligible=true;int calls=0;
            i.Begin(5,0,()=>eligible,()=>{calls++;return true;});eligible=false;i.Advance(3000,false);
            Assert.That(calls,Is.Zero);Assert.That(i.Outcome,Is.EqualTo(InteractionOutcome.Cancelled));
            Assert.That(i.Begin(1,3000,()=>true,()=>true),Is.False);Assert.That(i.Outcome,Is.EqualTo(InteractionOutcome.QuizRequired));
        }
        [Test] public void CatalogContainsEveryModuleAndAllClassPresetsValidate()
        {
            var c=PlanningCatalog.Create();Assert.That(c.Rows("SkillModule").Count(),Is.EqualTo(24));
            foreach(var row in c.Rows("ClassRule"))
            {
                int skill=row.Ids("skillIds")[0];var p=new LoadoutPreset{ClassId=row.Id,PrimaryId=row.Ids("primaryIds")[0],SecondaryId=row.Int("secondaryId"),SkillId=skill,
                    HeavyRoundId=c.Rows("HeavyRound").First(r=>r.Int("heavyId")==row.Int("heavyId")).Id,
                    Modules=c.Rows("SkillModule").Where(r=>r.Int("skillId")==skill).Take(3).Select(r=>r.Id).ToArray()};
                Assert.That(p.Validate(c),Is.Empty);
            }
        }
    }
}
