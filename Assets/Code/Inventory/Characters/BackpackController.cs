using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Kocp.Combat;
using Kocp.Consumables;
using Kocp.Consumables.Characters;
using Kocp.Operations;
using Kocp.PlayerControl;
using Kocp.Skills.Characters;
using Kocp.WeaponGameplay;
using UnityEngine;

namespace Kocp.Inventory
{
    public enum BackpackAction { Move, Drop, Pickup }
    [Serializable] public struct BackpackCommand
    { public BackpackAction Action; public long StackId; public int X,Y; public string Amount; }
    [Serializable] public struct BackpackStack
    { public string Table,Amount; public int Id,X,Y; public long StackId; }
    [Serializable] public sealed class BackpackSnapshot
    { public long Revision; public BackpackStack[] Stacks; }

    // Composes existing state owners. Only ResourceBag owns carried quantities and placement.
    [DisallowMultipleComponent]
    public sealed class BackpackController : MonoBehaviour
    {
        public ResourceBag Bag { get; private set; }
        public Catalog Rules { get; private set; }
        public ConsumableCatalog Items { get; private set; }
        public bool HasSimulationAuthority { get; set; } = true;
        public Func<BackpackCommand,bool> RequestRemote;
        public event Action DeathSettled;
        DamageableTarget target;
        WeaponGameInput input;
        GameWeaponController weapons;
        ConsumableController consumables;
        SkillActor skill;
        bool initialized,deathPending,settled,settling;
        readonly Dictionary<ItemKey,decimal> deathOverflow=new Dictionary<ItemKey,decimal>();
        decimal chargeFraction;
        public bool CanOperate => initialized && isActiveAndEnabled && target && target.Alive &&
            (!input || input.GroundCommandsAllowed) && (!consumables || !consumables.Busy) && (!skill || !skill.HandsBusy);
        public static BackpackController Attach(GameObject owner,bool authority=true)
        {
            var bag=owner.GetComponent<BackpackController>();if(!bag)bag=owner.AddComponent<BackpackController>();
            bag.HasSimulationAuthority=authority;bag.Initialize();return bag;
        }
        public void Initialize()
        {
            if(initialized)return;
            target=GetComponent<DamageableTarget>();input=GetComponent<WeaponGameInput>();
            consumables=GetComponent<ConsumableController>();weapons=GetComponent<GameWeaponController>();skill=GetComponent<SkillActor>();
            Rules=PlanningCatalog.Create();Items=ConsumableCatalog.Load();
            Bag=consumables?consumables.Inventory.Bag:new ResourceBag(Rules);
            if(consumables){consumables.Inventory.Register(Items);consumables.ExternalDeathSettlement=true;}
            if(weapons)
            {
                weapons.Initialize();var grants=new Dictionary<int,int>();
                for(int slot=0;slot<3;slot++)
                {
                    int i=weapons.SlotIndex(slot);if(i<0)continue;
                    var state=weapons.Runtime.StateAt(i);int id=AmmoId(state.Definition);
                    grants.TryGetValue(id,out int current);grants[id]=Math.Max(current,state.Reserve);
                }
                for(int i=0;i<weapons.Runtime.Count;i++)
                {
                    var state=weapons.Runtime.StateAt(i);state.BindInventory(Bag,AmmoId(state.Definition));
                }
                if(HasSimulationAuthority)foreach(var grant in grants)Bag.Add(new ItemKey("Resource",grant.Key),grant.Value);
            }
            if(skill)
            {
                float initial=skill.Session.Battery;
                skill.Session.BindInventory(Bag,amount=>Spawn(new ItemKey("Resource",6),amount));
                if(HasSimulationAuthority)Bag.Add(new ItemKey("Resource",6),(decimal)initial);
            }
            if(target){target.Incapacitated+=Died;target.Reset+=ResetLife;}
            initialized=true;
        }
        public static int AmmoId(WeaponDefinition weapon)
        {
            if(weapon.slot==WeaponSlot.Heavy||weapon.delivery!=WeaponDelivery.Bullet)return 5;
            if(weapon.pellets>1)return 1;
            switch(weapon.id)
            {
                case "hks":case "hkt":case "glock18":case "m9a3":case "sw686":return 2;
                case "gali":case "rambo":case "sscm":case "sr25sr93j1":return 4;
                case "hka":case "bcar":case "sbar":case "300ss":return 3;
                default:throw new ArgumentException("Weapon has no ammunition mapping: "+weapon.id);
            }
        }
        public bool Request(BackpackCommand command)
        {if(RequestRemote!=null)return RequestRemote(command);return Execute(command);}
        public bool Execute(BackpackCommand command)
        {
            if(!HasSimulationAuthority||!CanOperate)return false;
            switch(command.Action)
            {
                case BackpackAction.Move:return Bag.MoveStack(command.StackId,command.X,command.Y);
                case BackpackAction.Drop:
                    if(!decimal.TryParse(command.Amount,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount))return false;
                    if(consumables&&consumables.Prepared)consumables.Cancel();
                    return Bag.DropStack(command.StackId,amount,Spawn);
                case BackpackAction.Pickup:
                    decimal accepted=0;
                    foreach(var pickup in ResourcePickup.Active.ToArray())if(pickup)accepted+=pickup.TryTake(this);
                    if(consumables)foreach(var pickup in ConsumablePickup.Active.ToArray())if(pickup)accepted+=pickup.TryTake(consumables);
                    return accepted>0;
                default:return false;
            }
        }
        public string Label(ItemKey key)=>Rules.Row(key.Table,key.Id).Text("name",key.ToString());
        public string Format(ItemKey key,decimal amount)=>amount.ToString("F"+Bag.Specification(key).Int("digits"),CultureInfo.InvariantCulture);
        public string Tip(ItemKey key)=>Rules.Row(key.Table,key.Id).Text("tip",key.Table=="Resource"&&key.Id==6?"技能展开、工作与收回共用的电池。":"同弹种武器共用备弹，换弹时扣除。");
        public bool Spawn(ItemKey key,decimal amount)
        {
            if(!HasSimulationAuthority||amount<=0)return false;
            if(target&&target.Health<=0&&!settled)
            {Accumulate(deathOverflow,key,amount);deathPending=true;return true;}
            ResourcePickup.Create(key,amount,transform.position+Vector3.up*.12f,transform,Items);return true;
        }
        static void Accumulate(Dictionary<ItemKey,decimal> manifest,ItemKey key,decimal amount)
        {if(amount<=0)return;manifest.TryGetValue(key,out var current);manifest[key]=current+amount;}
        // Charging deliberately discards capacity overflow; recall uses the separate overflow callback.
        public decimal Charge(decimal amount)
        {
            if(amount<0)throw new ArgumentOutOfRangeException(nameof(amount));
            if(!HasSimulationAuthority||!target||!target.Alive)return 0;
            var key=new ItemKey("Resource",6);var raw=amount+chargeFraction;var quantity=Bag.Quantize(key,raw);
            var accepted=Bag.Add(key,quantity);chargeFraction=accepted<quantity?0:raw-quantity;return accepted;
        }
        void Died(TargetHit hit){if(HasSimulationAuthority){deathPending=true;SettleDeath();}}
        void LateUpdate(){if(deathPending)SettleDeath();}
        public bool SettleDeath()
        {
            if(!initialized||!HasSimulationAuthority||!target||target.Health>0||settled||settling||Bag.IsCommitting)return false;
            settling=true;
            try
            {
                if(consumables)consumables.Cancel();
                if(skill){skill.Cancel();skill.Recall();}
                var manifest=new Dictionary<ItemKey,decimal>(deathOverflow);
                foreach(var stack in Bag.Snapshot())Accumulate(manifest,stack.Item,stack.Amount);
                if(weapons)
                {
                    weapons.Runtime.ClearCommand();weapons.Runtime.Reload.Cancel(true);
                    var carried=new HashSet<int>();
                    for(int slot=0;slot<3;slot++)
                    {
                        int i=weapons.SlotIndex(slot);if(i<0||!carried.Add(i))continue;
                        var state=weapons.Runtime.StateAt(i);
                        Accumulate(manifest,new ItemKey("Resource",AmmoId(state.Definition)),state.Rounds);
                    }
                }
                // Prepare the complete world grant before removing any carried or loaded quantities.
                var created=new List<ResourcePickup>();
                try
                {
                    int index=0;
                    foreach(var entry in manifest)
                    {
                        float angle=index++*2.399963f;
                        var offset=new Vector3(Mathf.Cos(angle)*.35f,.12f,Mathf.Sin(angle)*.35f);
                        created.Add(ResourcePickup.Create(entry.Key,entry.Value,transform.position+offset,transform,Items));
                    }
                }
                catch
                {
                    foreach(var pickup in created)if(pickup)
                    {pickup.gameObject.SetActive(false);if(Application.isPlaying)Destroy(pickup.gameObject);else DestroyImmediate(pickup.gameObject);}
                    throw;
                }
                if(weapons)for(int i=0;i<weapons.Runtime.Count;i++)weapons.Runtime.StateAt(i).DrainMagazine();
                Bag.Drain();deathOverflow.Clear();settled=true;deathPending=false;
                if(DeathSettled!=null)foreach(Action observer in DeathSettled.GetInvocationList())
                    try{observer();}catch(Exception error){Debug.LogException(error);}
                return true;
            }
            finally{settling=false;}
        }
        void ResetLife(){settled=deathPending=false;chargeFraction=0;deathOverflow.Clear();}
        public BackpackSnapshot Capture()=>new BackpackSnapshot {Revision=Bag.Revision,Stacks=Bag.Snapshot().Select(s=>new BackpackStack
            {Table=s.Item.Table,Id=s.Item.Id,StackId=s.Id,Amount=s.Amount.ToString(CultureInfo.InvariantCulture),X=s.X,Y=s.Y}).ToArray()};
        public void Apply(BackpackSnapshot snapshot)
        {
            if(HasSimulationAuthority||snapshot==null||snapshot.Stacks==null)throw new ArgumentException("Invalid bag projection.");
            Bag.Restore(snapshot.Stacks.Select(s=>new StockStack(new ItemKey(s.Table,s.Id),decimal.Parse(s.Amount,CultureInfo.InvariantCulture),s.X,s.Y,s.StackId)).ToArray(),snapshot.Revision);
        }
        void OnDestroy(){if(target){target.Incapacitated-=Died;target.Reset-=ResetLife;}}
    }
}
