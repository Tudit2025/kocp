using System;
using System.Collections.Generic;
using System.Linq;

namespace Kocp.Operations
{
    // Scoped to one reinforcement. Free stock and refundable purchased stock remain distinct until landing.
    public sealed class ReinforcementSupplies
    {
        sealed class Lot {public ItemKey Item;public decimal Remaining,UnitSize;public int Price;}
        readonly Catalog catalog;
        readonly Func<long> now;
        readonly long deadline;
        readonly List<Lot> purchases=new List<Lot>();
        Dictionary<ItemKey,decimal> free=new Dictionary<ItemKey,decimal>();
        bool busy,closed;
        public int Budget {get;private set;}
        public bool Open=>!closed&&now()<deadline;
        public ReinforcementSupplies(Catalog catalog,int budget,long deadline,Func<long> now)
        {if(budget<0||deadline<0||now==null)throw new ArgumentException();this.catalog=catalog;Budget=budget;this.deadline=deadline;this.now=now;}
        public decimal Purchased(ItemKey item)=>purchases.Where(l=>l.Item.Equals(item)).Sum(l=>l.Remaining);
        ResourceBag Combined(Dictionary<ItemKey,decimal> grants=null)
        {
            var b=new ResourceBag(catalog);foreach(var p in grants??free)if(p.Value>0&&!b.AddWhole(p.Key,p.Value))return null;
            foreach(var l in purchases)if(l.Remaining>0&&!b.AddWhole(l.Item,l.Remaining))return null;return b;
        }
        public bool SelectPreset(LoadoutPreset preset)
        {
            if(!Open||busy||preset==null||preset.Validate(catalog).Length!=0)return false;
            var grants=new Dictionary<ItemKey,decimal>();
            foreach(int gun in new[]{preset.PrimaryId,preset.SecondaryId})
            {
                int ammo=catalog.Row("Firearm",gun).Int("ammoId");var key=new ItemKey("Resource",ammo);
                grants[key]=decimal.Floor(catalog.Row("Resource",ammo).Number("cap")*catalog.Row("MatchRule",1).Number("freeShare"));
            }
            if(Combined(grants)==null)return false;free=grants;return true;
        }
        public bool Buy(int offerId,ItemKey item,int units)
        {
            if(!Open||busy||units<=0||units>10000)return false;
            var offer=catalog.Row("SupplyOffer",offerId);var bag=Combined();if(bag==null)return false;
            var spec=bag.Specification(item);
            if(!offer.Ids("resourceIds").Contains(spec.Id))return false;
            decimal quantity=offer.Has("ratio")?decimal.Floor(spec.Number("cap")*offer.Number("ratio")):offer.Number("count");
            int price=offer.Has("price")?offer.Int("price"):catalog.Row(item.Table,item.Id).Int("price");
            long total=(long)units*price;if(quantity<=0||total>Budget||!bag.CanAddWhole(item,quantity*units))return false;
            purchases.Add(new Lot {Item=item,Remaining=quantity*units,UnitSize=quantity,Price=price});Budget-=(int)total;return true;
        }
        public bool Refund(ItemKey item,int units)
        {
            if(!Open||busy||units<=0)return false;
            var available=purchases.Where(l=>l.Item.Equals(item)).ToArray();
            if(available.Sum(l=>decimal.Floor(l.Remaining/l.UnitSize))<units)return false;
            foreach(var l in available)
            {int n=(int)Math.Min(units,decimal.Floor(l.Remaining/l.UnitSize));l.Remaining-=n*l.UnitSize;Budget+=n*l.Price;units-=n;if(units==0)break;}
            return true;
        }
        public bool Support(int supportId,ItemKey selected,decimal amount,Func<bool> emit)
        {
            if(!Open||busy||emit==null)return false;var r=catalog.Row("AirSupport",supportId);
            if(r.Int("actionType")==1)
            {if(selected.Table!="Throwable"||!r.Ids("throwableIds").Contains(selected.Id))return false;amount=1;}
            else if(r.Int("actionType")==3){selected=new ItemKey("Resource",6);amount=r.Number("batteryCost");}
            var b=new ResourceBag(catalog);
            if(amount<=0||b.Quantize(selected,amount)!=amount||Purchased(selected)<amount)return false;
            busy=true;
            try
            {
                if(!emit())return false;
                foreach(var l in purchases.Where(l=>l.Item.Equals(selected)))
                {decimal n=Math.Min(amount,l.Remaining);l.Remaining-=n;amount-=n;if(amount==0)break;}return true;
            }
            finally{busy=false;}
        }
        public ResourceBag Land()
        {
            if(closed||busy||now()<deadline)throw new InvalidOperationException("Not ready to land.");
            var bag=Combined();if(bag==null)throw new InvalidOperationException("Invalid manifest.");closed=true;return bag;
        }
        public void EndMatch(){closed=true;}
    }
}
