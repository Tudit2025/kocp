using System;
using System.Collections.Generic;
using System.Linq;

namespace Kocp.Operations
{
    // An authority adapter prepares effects against current targets, then commits them together.
    // Preparation must be side-effect free. Commit must be synchronous and non-throwing.
    public interface IModuleEffectBatch
    {
        decimal ActualRestoration {get;}
        void Commit();
    }
    public readonly struct ModuleExecution
    {
        public readonly int Applied,Unaffordable;
        public readonly bool Recall;
        public ModuleExecution(int applied,int unaffordable,bool recall){Applied=applied;Unaffordable=unaffordable;Recall=recall;}
    }
    public sealed class ModuleBilling
    {
        readonly Catalog catalog;
        readonly ResourceBag battery;
        readonly Dictionary<int,long> next=new Dictionary<int,long>();
        readonly Dictionary<int,decimal> fractions=new Dictionary<int,decimal>();
        static readonly ItemKey Battery=new ItemKey("Resource",6);
        bool executing;
        public ModuleBilling(Catalog catalog,ResourceBag inventory){this.catalog=catalog;battery=inventory;}
        decimal Cost(RuleRow module,decimal seconds,IModuleEffectBatch effect)
        {
            switch(module.Int("billing"))
            {
                case 0:return 0;
                case 1:return module.Number("cost");
                case 2:return module.Number("cost")*seconds;
                case 3:
                    if(effect.ActualRestoration<0||module.Number("perAmount")<=0)throw new InvalidOperationException("Invalid restoration quote.");
                    return effect.ActualRestoration/module.Number("perAmount")*module.Number("cost");
                default:throw new InvalidOperationException("Unknown billing type.");
            }
        }
        public ModuleExecution Execute(int skillId,IEnumerable<int> orderedModules,bool active,long now,decimal seconds,Func<int,IModuleEffectBatch> prepare)
        {
            if(now<0||seconds<0)throw new ArgumentOutOfRangeException();
            if(executing)throw new InvalidOperationException("Reentrant module execution.");
            executing=true;
            try
            {
                var work=new List<(RuleRow Rule,IModuleEffectBatch Effect,decimal Cost,decimal Fraction)>();
                foreach(int id in orderedModules)
                {
                    var m=catalog.Row("SkillModule",id);if(m.Int("skillId")!=skillId)throw new ArgumentException("Module belongs to another body.");
                    if(next.TryGetValue(id,out long at)&&now<at)continue;
                    var effect=prepare(id);if(effect==null)continue;
                    if((m.Int("billing")==2&&seconds==0)||(m.Int("billing")==3&&effect.ActualRestoration==0))continue;
                    fractions.TryGetValue(id,out decimal prior);
                    decimal raw=Cost(m,seconds,effect)+prior, charge=battery.Quantize(Battery,raw);
                    work.Add((m,effect,charge,raw-charge));
                }
                if(work.Select(w=>w.Rule.Id).Distinct().Count()!=work.Count)throw new ArgumentException("Duplicate modules.");
                int applied=0,unaffordable=0;
                if(active)
                {
                    decimal total=work.Sum(w=>w.Cost);
                    if(work.Count>0&&battery.Spend(Battery,total,()=>{foreach(var w in work)w.Effect.Commit();return true;}))
                    {applied=work.Count;foreach(var w in work){next[w.Rule.Id]=now+(long)(w.Rule.Number("interval")*1000);fractions[w.Rule.Id]=w.Fraction;}}
                    else unaffordable=work.Count;
                }
                else foreach(var w in work)
                {
                    if(battery.Spend(Battery,w.Cost,()=>{w.Effect.Commit();return true;}))
                    {applied++;next[w.Rule.Id]=now+(long)(w.Rule.Number("interval")*1000);fractions[w.Rule.Id]=w.Fraction;}
                    else unaffordable++;
                }
                return new ModuleExecution(applied,unaffordable,work.Count>0&&applied==0&&unaffordable==work.Count&&catalog.Row("SkillBody",skillId).Int("autoRecall")==1);
            }
            finally{executing=false;}
        }
    }
}
