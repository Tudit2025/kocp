using System;
using System.Collections.Generic;
using System.Linq;

namespace Kocp.Operations
{
    public readonly struct ItemKey : IEquatable<ItemKey>
    {
        // Resource 7/8/9 are size specifications, not item identities.
        public readonly string Table;
        public readonly int Id;
        public ItemKey(string table,int id) {Table=table;Id=id;}
        public bool Equals(ItemKey other)=>Table==other.Table&&Id==other.Id;
        public override bool Equals(object obj)=>obj is ItemKey other&&Equals(other);
        public override int GetHashCode()=>((Table??"").GetHashCode()*397)^Id;
        public override string ToString()=>Table+":"+Id;
    }
    public readonly struct StockStack
    {
        public readonly ItemKey Item;
        public readonly decimal Amount;
        public readonly int X,Y;
        public readonly long Id;
        public StockStack(ItemKey item,decimal amount,int x,int y,long id=0) {Item=item;Amount=amount;X=x;Y=y;Id=id;}
    }
    public sealed class ResourceBag
    {
        readonly Catalog catalog;
        List<StockStack> stock=new List<StockStack>();
        bool committing;
        long nextStackId;
        public bool IsCommitting => committing;
        public long Revision { get; private set; }
        public int Width {get;}
        public int Height {get;}
        public ResourceBag(Catalog catalog,int width=0,int height=0)
        {
            this.catalog=catalog??throw new ArgumentNullException(nameof(catalog));
            if(width==0)width=catalog.Row("CharacterBase",1).Int("bagColumns");
            if(height==0)height=catalog.Row("CharacterBase",1).Int("bagRows");
            if(width<1||height<1)throw new ArgumentOutOfRangeException();Width=width;Height=height;
        }
        public StockStack[] Snapshot()=>stock.ToArray();
        public decimal Count(ItemKey item)=>stock.Where(s=>s.Item.Equals(item)).Sum(s=>s.Amount);
        public RuleRow Specification(ItemKey item)
        {
            if(item.Table=="Resource"&&item.Id>=1&&item.Id<=6)return catalog.Row("Resource",item.Id);
            if(item.Table!="Throwable"&&item.Table!="MedicalItem")throw new ArgumentException("Not a carryable item.");
            return catalog.Row("Resource",catalog.Row(item.Table,item.Id).Int("resourceId"));
        }
        public decimal Quantize(ItemKey item,decimal amount)
        {
            if(amount<0)throw new ArgumentOutOfRangeException(nameof(amount));
            decimal factor=1;for(int i=0;i<Specification(item).Int("digits");i++)factor*=10;
            return decimal.Floor(amount*factor)/factor;
        }
        bool Fits(List<StockStack> list,ItemKey item,int x,int y,int skip=-1)
        {
            var spec=Specification(item);int w=spec.Int("width"),h=spec.Int("height");
            if(x<0||y<0||x>Width-w||y>Height-h)return false;
            for(int i=0;i<list.Count;i++)
            {
                if(i==skip)continue;var s=list[i];var other=Specification(s.Item);
                if(x<s.X+other.Int("width")&&x+w>s.X&&y<s.Y+other.Int("height")&&y+h>s.Y)return false;
            }
            return true;
        }
        decimal AddTo(List<StockStack> list,ItemKey item,decimal requested)
        {
            var spec=Specification(item);decimal amount=Quantize(item,requested),limit=spec.Number("stack");
            if(spec.Has("cap"))amount=Math.Min(amount,Math.Max(0,spec.Number("cap")-list.Where(s=>s.Item.Equals(item)).Sum(s=>s.Amount)));
            decimal left=amount;
            for(int i=0;i<list.Count&&left>0;i++)if(list[i].Item.Equals(item))
            {var s=list[i];decimal n=Math.Min(left,limit-s.Amount);list[i]=new StockStack(item,s.Amount+n,s.X,s.Y,s.Id);left-=n;}
            for(int y=0;y<Height&&left>0;y++)for(int x=0;x<Width&&left>0;x++)if(Fits(list,item,x,y))
            {decimal n=Math.Min(left,limit);list.Add(new StockStack(item,n,x,y));left-=n;}
            return amount-left;
        }
        public decimal Add(ItemKey item,decimal amount)
        {if(committing)return 0;var added=AddTo(stock,item,amount);if(added>0){Stamp();Revision++;}return added;}
        void Stamp()
        {nextStackId=Math.Max(nextStackId,stock.Count==0?0:stock.Max(s=>s.Id));for(int i=0;i<stock.Count;i++){var s=stock[i];if(s.Id==0)stock[i]=new StockStack(s.Item,s.Amount,s.X,s.Y,++nextStackId);else nextStackId=Math.Max(nextStackId,s.Id);}}
        public bool AddWhole(ItemKey item,decimal amount)
        {
            if(committing||amount<=0||Quantize(item,amount)!=amount)return false;
            var next=new List<StockStack>(stock);if(AddTo(next,item,amount)!=amount)return false;stock=next;Stamp();Revision++;return true;
        }
        public bool CanAddWhole(ItemKey item,decimal amount)=>amount>0&&Quantize(item,amount)==amount&&AddTo(new List<StockStack>(stock),item,amount)==amount;
        void RemoveCore(ItemKey item,decimal amount)
        {
            for(int i=stock.Count-1;i>=0&&amount>0;i--)if(stock[i].Item.Equals(item))
            {var s=stock[i];decimal n=Math.Min(amount,s.Amount);amount-=n;if(n==s.Amount)stock.RemoveAt(i);else stock[i]=new StockStack(item,s.Amount-n,s.X,s.Y,s.Id);}
        }
        public bool Spend(ItemKey item,decimal amount,Func<bool> effect)
        {
            if(effect==null)throw new ArgumentNullException(nameof(effect));
            if(committing||amount<0||Quantize(item,amount)!=amount||Count(item)<amount)return false;
            committing=true;
            try {if(!effect())return false;RemoveCore(item,amount);if(amount>0)Revision++;return true;}finally{committing=false;}
        }
        public bool Move(int index,int x,int y)
        {
            if(committing||index<0||index>=stock.Count)return false;
            var s=stock[index];
            for(int i=0;i<stock.Count;i++)if(i!=index&&stock[i].X==x&&stock[i].Y==y&&stock[i].Item.Equals(s.Item))
            {
                var t=stock[i];decimal n=Math.Min(s.Amount,Specification(s.Item).Number("stack")-t.Amount);
                if(n<=0)return false;stock[i]=new StockStack(t.Item,t.Amount+n,t.X,t.Y,t.Id);
                if(n==s.Amount)stock.RemoveAt(index);else stock[index]=new StockStack(s.Item,s.Amount-n,s.X,s.Y,s.Id);Revision++;return true;
            }
            if(!Fits(stock,s.Item,x,y,index))return false;stock[index]=new StockStack(s.Item,s.Amount,x,y,s.Id);Revision++;return true;
        }
        public bool CanPlace(int index,int x,int y)
        {
            if(index<0||index>=stock.Count)return false;
            var s=stock[index];
            return Fits(stock,s.Item,x,y,index)||stock.Where((t,i)=>i!=index).Any(t=>t.X==x&&t.Y==y&&t.Item.Equals(s.Item)&&t.Amount<Specification(s.Item).Number("stack"));
        }
        // An expected revision prevents delayed UI/network commands from affecting a different stack.
        public bool Move(long revision,int index,int x,int y)=>revision==Revision&&Move(index,x,y);
        public bool MoveStack(long id,int x,int y)=>id>0&&Move(stock.FindIndex(s=>s.Id==id),x,y);
        public bool DropStack(long id,decimal amount,Func<ItemKey,decimal,bool> spawn)=>id>0&&Drop(Revision,stock.FindIndex(s=>s.Id==id),amount,spawn);
        public bool Drop(long revision,int index,decimal amount,Func<ItemKey,decimal,bool> spawn)
        {
            if(spawn==null)throw new ArgumentNullException(nameof(spawn));
            if(committing||revision!=Revision||index<0||index>=stock.Count||amount<=0)return false;
            var s=stock[index];if(amount>s.Amount||Quantize(s.Item,amount)!=amount)return false;
            committing=true;
            try
            {
                if(!spawn(s.Item,amount))return false;
                if(amount==s.Amount)stock.RemoveAt(index);else stock[index]=new StockStack(s.Item,s.Amount-amount,s.X,s.Y,s.Id);
                Revision++;return true;
            }
            finally{committing=false;}
        }
        public StockStack[] Drain() {if(committing)throw new InvalidOperationException("Transaction in progress.");var result=Snapshot();stock.Clear();if(result.Length>0)Revision++;return result;}
        // Validate the whole projection before replacing state; applying a snapshot never runs effects.
        public void Restore(StockStack[] value,long revision)
        {
            if(committing||value==null||value.Length>Width*Height||revision<0)throw new ArgumentException("Invalid bag snapshot.");
            var next=new List<StockStack>();var identities=new HashSet<long>();
            foreach(var s in value)
            {
                var spec=Specification(s.Item);
                if(s.Id<0||(s.Id>0&&!identities.Add(s.Id)))throw new ArgumentException("Invalid stack identity.");
                if(s.Amount<=0||Quantize(s.Item,s.Amount)!=s.Amount||s.Amount>spec.Number("stack")||!Fits(next,s.Item,s.X,s.Y)||
                    (spec.Has("cap")&&next.Where(t=>t.Item.Equals(s.Item)).Sum(t=>t.Amount)+s.Amount>spec.Number("cap")))
                    throw new ArgumentException("Invalid bag stack.");
                next.Add(s);
            }
            stock=next;Stamp();Revision=revision;
        }
        internal ResourceBag Copy() {var b=new ResourceBag(catalog,Width,Height);b.stock=new List<StockStack>(stock);b.nextStackId=nextStackId;return b;}
    }
}
