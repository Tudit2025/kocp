using System;
using System.Collections.Generic;
using System.Linq;
using Kocp.Operations;

namespace Kocp.Consumables
{
    // A typed view of the shared bag. No independent consumable stock or placement rules.
    public sealed class ConsumableInventory
    {
        public sealed class Stack
        {
            public ConsumableDefinition Item { get; internal set; }
            public int Count { get; internal set; }
            public int X { get; internal set; }
            public int Y { get; internal set; }
        }
        readonly Dictionary<ItemKey, ConsumableDefinition> definitions = new Dictionary<ItemKey, ConsumableDefinition>();
        public ResourceBag Bag { get; }
        public int Width => Bag.Width;
        public int Height => Bag.Height;
        public IReadOnlyList<Stack> Stacks => Bag.Snapshot().Where(s => definitions.ContainsKey(s.Item))
            .Select(s => new Stack { Item=definitions[s.Item], Count=(int)s.Amount, X=s.X, Y=s.Y }).ToArray();
        public ConsumableInventory(int width=0,int height=0) { Bag=new ResourceBag(PlanningCatalog.Create(),width,height); }
        public void Register(ConsumableCatalog catalog)
        { if(catalog)foreach(var item in catalog.Items)if(item)Register(item); }
        ItemKey Register(ConsumableDefinition item)
        { if(!item)throw new ArgumentNullException(nameof(item));var key=ConsumableItems.Key(item);definitions[key]=item;return key; }
        public int Count(ConsumableDefinition item)=>item?(int)Bag.Count(Register(item)):0;
        public int Add(ConsumableDefinition item,int count)
        { if(count<0)throw new ArgumentOutOfRangeException(nameof(count));return (int)Bag.Add(Register(item),count); }
        public int Remove(ConsumableDefinition item,int count)
        {
            if(count<0)throw new ArgumentOutOfRangeException(nameof(count));var key=Register(item);
            int n=Math.Min(count,(int)Bag.Count(key));return Bag.Spend(key,n,()=>true)?n:0;
        }
        public bool TryCommit(ConsumableDefinition item,Func<bool> apply)=>Bag.Spend(Register(item),1,apply);
        public Stack[] Drain()
        {
            if(Bag.IsCommitting)throw new InvalidOperationException("Transaction in progress.");
            var result=Stacks.ToArray();
            foreach(var s in result)if(Remove(s.Item,s.Count)!=s.Count)throw new InvalidOperationException("Transaction in progress.");
            return result;
        }
        public ConsumableStackReplica[] CaptureReplica()=>Stacks.Select(s=>new ConsumableStackReplica {Id=s.Item.Id,Count=s.Count,X=s.X,Y=s.Y}).ToArray();
        public void ApplyReplica(ConsumableCatalog catalog,ConsumableStackReplica[] value)
        {
            if(!catalog||value==null)throw new ArgumentException("Invalid inventory replica.");Register(catalog);
            var next=Bag.Snapshot().Where(s=>s.Item.Table=="Resource").ToList();
            foreach(var s in value){var item=catalog.Find(s.Id);if(!item)throw new ArgumentException("Unknown item.");next.Add(new StockStack(Register(item),s.Count,s.X,s.Y));}
            Bag.Restore(next.ToArray(),Bag.Revision+1);
        }
    }
    public static class ConsumableItems
    {
        static readonly string[] throws={"grenade_he","grenade_frag","grenade_emp","grenade_incendiary","grenade_concussion","grenade_gas","grenade_smoke","grenade_pulse"};
        static readonly string[] medical={"armor_repair","armor_plating","first_aid","recovery","healing_spray","cleanse","adrenaline"};
        public static ItemKey Key(ConsumableDefinition item)
        {
            int i=Array.IndexOf(throws,item.Id);if(i>=0)return new ItemKey("Throwable",i+1);
            i=Array.IndexOf(medical,item.Id);if(i>=0)return new ItemKey("MedicalItem",i+1);
            throw new ArgumentException("Consumable has no planning identity: "+item.Id);
        }
        public static ConsumableDefinition Find(ConsumableCatalog catalog,ItemKey key)
        {
            var ids=key.Table=="Throwable"?throws:key.Table=="MedicalItem"?medical:null;
            return catalog&&ids!=null&&key.Id>0&&key.Id<=ids.Length?catalog.Find(ids[key.Id-1]):null;
        }
    }
}
