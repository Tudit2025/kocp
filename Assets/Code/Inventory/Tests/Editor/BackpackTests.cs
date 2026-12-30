using System;
using System.Collections.Generic;
using System.Linq;
using Kocp.Combat;
using Kocp.Consumables;
using Kocp.Consumables.Characters;
using Kocp.Health;
using Kocp.Operations;
using Kocp.Skills;
using Kocp.WeaponGameplay;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kocp.Inventory.Tests
{
    public sealed class BackpackTests
    {
        readonly List<Object> cleanup=new List<Object>();
        static readonly ItemKey Ammo=new ItemKey("Resource",2),Battery=new ItemKey("Resource",6);
        ResourceBag Bag(int width=0,int height=0)=>new ResourceBag(PlanningCatalog.Create(),width,height);
        [TearDown]public void Cleanup()
        {
            foreach(var p in ResourcePickup.Active.ToArray())if(p)Object.DestroyImmediate(p.gameObject);
            foreach(var o in cleanup)if(o)Object.DestroyImmediate(o);cleanup.Clear();
        }
        BackpackController Actor(bool authority=true)
        {
            var go=new GameObject("Backpack test");cleanup.Add(go);
            var target=go.AddComponent<DamageableTarget>();target.HealthConfiguration=HealthSettings.ForArmor(ArmorClass.None);target.ResetTarget();
            go.AddComponent<ConsumableController>();return BackpackController.Attach(go,authority);
        }
        [Test]public void SharedCapacityAndPartialPickupUseActualEmptyRectangles()
        {
            var bag=Bag(2,2);bag.Add(Battery,100);Assert.That(bag.Add(Ammo,1),Is.Zero);
            bag.Spend(Battery,25,()=>true);Assert.That(bag.Add(Ammo,200),Is.EqualTo(90));
            Assert.That(bag.Count(Ammo),Is.EqualTo(90));
        }
        [Test]public void DistinctMedicalItemsNeverMergeDespiteIdenticalSpecification()
        {
            var bag=Bag();bag.Add(new ItemKey("MedicalItem",3),1);bag.Add(new ItemKey("MedicalItem",4),1);
            Assert.That(bag.Snapshot().Length,Is.EqualTo(2));
        }
        [Test]public void DragMergesOnlyAvailableCapacityAndRetainsRemainder()
        {
            var bag=Bag();bag.Add(Ammo,150);var s=bag.Snapshot();
            Assert.That(bag.Move(bag.Revision,0,s[1].X,s[1].Y),Is.True);
            Assert.That(bag.Snapshot()[0].Amount,Is.EqualTo(60));Assert.That(bag.Snapshot()[1].Amount,Is.EqualTo(90));
            Assert.That(bag.Count(Ammo),Is.EqualTo(150));
        }
        [Test]public void InvalidPlacementAndStaleCommandDoNotMoveOtherItems()
        {
            var bag=Bag();bag.Add(Ammo,90);long revision=bag.Revision;bag.Add(Battery,25);
            Assert.That(bag.Move(revision,0,3,3),Is.False);
            Assert.That(bag.Move(bag.Revision,0,-1,0),Is.False);
            Assert.That(bag.Move(bag.Revision,0,int.MaxValue,int.MaxValue),Is.False);
            Assert.That(bag.Move(bag.Revision,0,1,0),Is.False);
            Assert.That(bag.Snapshot()[0].X,Is.Zero);
        }
        [Test]public void FailedDropAndReentrantCallbacksPreserveStock()
        {
            var bag=Bag();bag.Add(Ammo,90);long revision=bag.Revision;
            Assert.That(bag.Drop(revision,0,10,(k,n)=>false),Is.False);
            Assert.Throws<InvalidOperationException>(()=>bag.Drop(revision,0,10,(k,n)=>throw new InvalidOperationException()));
            Assert.That(bag.Count(Ammo),Is.EqualTo(90));Assert.That(bag.Revision,Is.EqualTo(revision));
            Assert.That(bag.Drop(revision,0,10,(k,n)=>{Assert.That(bag.Spend(k,1,()=>true),Is.False);Assert.That(bag.Move(0,3,3),Is.False);return true;}),Is.True);
            Assert.That(bag.Count(Ammo),Is.EqualTo(80));
            Assert.That(bag.Drop(revision,0,10,(k,n)=>true),Is.False);
        }
        [Test]public void FractionalBatteryDropsAreExactAndFractionalBulletsRejected()
        {
            var bag=Bag();bag.Add(Battery,2.34m);decimal dropped=0;
            Assert.That(bag.Drop(bag.Revision,0,.23m,(k,n)=>{dropped=n;return true;}),Is.True);
            Assert.That(dropped,Is.EqualTo(.23m));Assert.That(bag.Count(Battery),Is.EqualTo(2.11m));
            Assert.That(bag.Drop(bag.Revision,0,.001m,(k,n)=>true),Is.False);
            bag.Add(Ammo,1);Assert.That(bag.Spend(Ammo,.5m,()=>true),Is.False);
        }
        [Test]public void StableStackHandleSurvivesUnrelatedSkillSpendingButNeverReusesDrainedIdentity()
        {
            var bag=Bag();bag.Add(Ammo,90);long id=bag.Snapshot()[0].Id;bag.Add(Battery,10);
            bag.Spend(Battery,1,()=>true);Assert.That(bag.MoveStack(id,4,3),Is.True);
            bag.Drain();bag.Add(Ammo,90);Assert.That(bag.MoveStack(id,0,0),Is.False);
            Assert.That(bag.DropStack(id,1,(k,n)=>true),Is.False);
        }
        [Test]public void ChargingRetainsSubCentPrecisionAndDiscardsOverflow()
        {
            var actor=Actor();for(int i=0;i<20;i++)actor.Charge(.003m);
            Assert.That(actor.Bag.Count(Battery),Is.EqualTo(.06m));actor.Charge(200);
            Assert.That(actor.Bag.Count(Battery),Is.EqualTo(100));Assert.That(ResourcePickup.Active,Is.Empty);
        }
        [Test]public void ReloadCommitsAgainstSharedAmmoAndCanBeCancelledWithoutPayment()
        {
            var definition=UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Game/Weapons/Definitions/WD_hka.asset");
            var bag=Bag();var key=new ItemKey("Resource",3);bag.Add(key,50);
            using var a=new WeaponState(definition,0,0);using var b=new WeaponState(definition,0,0);
            a.BindInventory(bag,3);b.BindInventory(bag,3);
            var reload=new WeaponReloadSession(a);Assert.That(reload.Begin(),Is.True);reload.Cancel(true);
            Assert.That(bag.Count(key),Is.EqualTo(50));
            Assert.That(reload.Begin(),Is.True);reload.Tick(60);
            Assert.That(a.Rounds,Is.EqualTo(definition.capacity));Assert.That(b.Reserve,Is.EqualTo(50-definition.capacity));
        }
        [Test]public void SnapshotValidationIsAtomicAndChecksCarryLimitAndOverlap()
        {
            var bag=Bag();bag.Add(Ammo,5);long revision=bag.Revision;
            Assert.Throws<ArgumentException>(()=>bag.Restore(new[]{new StockStack(Ammo,90,0,0),new StockStack(Battery,1,0,0)},8));
            Assert.Throws<ArgumentException>(()=>bag.Restore(new[]{new StockStack(Ammo,90,0,0),new StockStack(Ammo,90,1,0),new StockStack(Ammo,1,2,0)},8));
            Assert.That(bag.Count(Ammo),Is.EqualTo(5));Assert.That(bag.Revision,Is.EqualTo(revision));
        }
        [Test]public void ConsumableViewSharesInventoryAndRetainsResourceStacks()
        {
            var stock=new ConsumableInventory();var item=ConsumableCatalog.Load().Find("first_aid");
            stock.Bag.Add(Ammo,20);stock.Add(item,2);
            Assert.That(stock.Bag.Count(ConsumableItems.Key(item)),Is.EqualTo(2));
            stock.TryCommit(item,()=>true);Assert.That(stock.Bag.Count(ConsumableItems.Key(item)),Is.EqualTo(1));
            stock.Drain();Assert.That(stock.Bag.Count(Ammo),Is.EqualTo(20));
        }
        WeaponState Weapon(ResourceBag bag)
        {
            var definition=ScriptableObject.CreateInstance<WeaponDefinition>();cleanup.Add(definition);
            definition.capacity=10;definition.initialReserve=100;return new WeaponState(definition,0,0);
        }
        [Test]public void TwoWeaponsReadSameReserveAndReplicaCannotReplaceIt()
        {
            var bag=Bag();bag.Add(Ammo,30);using var a=Weapon(bag);using var b=Weapon(bag);
            a.BindInventory(bag,2);b.BindInventory(bag,2);
            a.RefillReserve(10);Assert.That(b.Reserve,Is.EqualTo(40));
            bag.Spend(Ammo,15,()=>true);Assert.That(a.Reserve,Is.EqualTo(25));
        }
        [Test]public void SkillPaymentsAndRefundOverflowUseBagExactlyOnce()
        {
            var bag=Bag(1,1);bag.Add(Battery,25);decimal overflow=0;
            var session=new SkillSession();session.BindInventory(bag,n=>overflow+=n);session.Prepare();
            Assert.That(session.Activate(10,()=>true),Is.True);Assert.That(bag.Count(Battery),Is.EqualTo(15));
            bag.Add(Battery,10);Assert.That(session.Recall(.5f),Is.EqualTo(5));
            Assert.That(overflow,Is.EqualTo(5));Assert.That(session.Recall(1),Is.Zero);Assert.That(overflow,Is.EqualTo(5));
        }
        [Test]public void FailedSkillPaymentDoesNotLoseBatteryOrFraction()
        {
            var bag=Bag();bag.Add(Battery,10);var s=new SkillSession();s.BindInventory(bag,n=>{});s.Prepare();s.Activate(0,()=>true);
            Assert.That(s.Effect(.003f,()=>false),Is.False);
            for(int i=0;i<10;i++)Assert.That(s.Effect(.003f,()=>true),Is.True);
            Assert.That(bag.Count(Battery),Is.EqualTo(9.97m));
        }
        [Test]public void SkillAffordabilityIncludesAccruedFractions()
        {
            var bag=Bag();bag.Add(Battery,.01m);var s=new SkillSession();s.BindInventory(bag,n=>{});s.Prepare();s.Activate(0,()=>true);
            Assert.That(s.Effect(.006f,()=>true),Is.True);Assert.That(s.CanAfford(.006f),Is.False);
            Assert.That(s.Effect(.006f,()=>true),Is.False);Assert.That(bag.Count(Battery),Is.EqualTo(.01m));
        }
        [Test]public void CompetingPickupsTransferOnlyRemainingWorldStock()
        {
            var a=Actor();var b=Actor();a.Bag.Add(Ammo,170);
            var pickup=ResourcePickup.Create(Ammo,30,Vector3.zero,a.transform,a.Items);
            Assert.That(pickup.TryTake(a),Is.EqualTo(10));Assert.That(pickup.Amount,Is.EqualTo(20));
            Assert.That(pickup.TryTake(b),Is.EqualTo(20));Assert.That(pickup.TryTake(a),Is.Zero);
            Assert.That(a.Bag.Count(Ammo)+b.Bag.Count(Ammo),Is.EqualTo(200));
        }
        [Test]public void PickupRejectsRemoteDeadAndDistantActors()
        {
            var a=Actor();var pickup=ResourcePickup.Create(Ammo,30,Vector3.right*3,a.transform,a.Items);
            Assert.That(pickup.TryTake(a),Is.Zero);a.transform.position=Vector3.right*3;
            pickup.Authority=false;Assert.That(pickup.TryTake(a),Is.Zero);pickup.Authority=true;
            a.GetComponent<DamageableTarget>().ApplyDamage(1000);Assert.That(pickup.TryTake(a),Is.Zero);
        }
        [Test]public void DeathSettlementDropsSharedBagOnceAndRejectsPostDeathCommands()
        {
            var a=Actor();a.Bag.Add(Ammo,37);a.Bag.Add(Battery,12.34m);int events=0;a.DeathSettled+=()=>events++;
            a.GetComponent<DamageableTarget>().ApplyDamage(1000);
            Assert.That(a.Bag.Snapshot(),Is.Empty);Assert.That(a.SettleDeath(),Is.False);Assert.That(events,Is.EqualTo(1));
            Assert.That(ResourcePickup.Active.Where(p=>p.Item.Equals(Ammo)).Sum(p=>p.Amount),Is.EqualTo(37));
            Assert.That(ResourcePickup.Active.Where(p=>p.Item.Equals(Battery)).Sum(p=>p.Amount),Is.EqualTo(12.34m));
            Assert.That(a.Execute(new BackpackCommand{Action=BackpackAction.Pickup}),Is.False);
        }
        [Test]public void DeathDuringSuccessfulPaymentDropsOnlyUnspentStockAfterCommit()
        {
            var a=Actor();a.Bag.Add(Ammo,5);
            Assert.That(a.Bag.Spend(Ammo,1,()=>{a.GetComponent<DamageableTarget>().ApplyDamage(1000);return true;}),Is.True);
            Assert.That(a.Bag.Count(Ammo),Is.EqualTo(4));Assert.That(a.SettleDeath(),Is.True);
            Assert.That(ResourcePickup.Active.Where(p=>p.Item.Equals(Ammo)).Sum(p=>p.Amount),Is.EqualTo(4));
        }
        [Test]public void DeathGroupsSameResourceStacksAndDisableIsNotDeath()
        {
            var a=Actor();a.Bag.Add(Battery,100);var target=a.GetComponent<DamageableTarget>();
            target.enabled=false;Assert.That(a.SettleDeath(),Is.False);target.enabled=true;
            target.ApplyDamage(1000);
            Assert.That(ResourcePickup.Active.Count(p=>p.Item.Equals(Battery)),Is.EqualTo(1));
            Assert.That(ResourcePickup.Active.Single(p=>p.Item.Equals(Battery)).Amount,Is.EqualTo(100));
        }
        [Test]public void ReplicaReplacesBagWithoutSpawningOrReplayingTransactions()
        {
            var server=Actor();var client=Actor(false);server.Bag.Add(Battery,12.34m);
            var snapshot=server.Capture();client.Apply(snapshot);client.Apply(snapshot);
            Assert.That(client.Bag.Count(Battery),Is.EqualTo(12.34m));Assert.That(ResourcePickup.Active,Is.Empty);
            Assert.That(client.Execute(new BackpackCommand{Action=BackpackAction.Pickup}),Is.False);
        }
    }
}
