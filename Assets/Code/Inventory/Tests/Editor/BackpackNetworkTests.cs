using System.Linq;
using Kocp.Combat;
using Kocp.Operations;
using Kocp.Networking;
using Kocp.Networking.Scenes;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kocp.Inventory.Tests
{
    public sealed class BackpackNetworkTests
    {
        [Test]public void OwnerReceivesBagWithStableIdentitiesObserversReceiveNoCarriedStock()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab");
            var source=Object.Instantiate(prefab);var target=Object.Instantiate(prefab);
            try
            {
                source.AddComponent<Kocp.Consumables.Characters.ConsumableController>();
                target.AddComponent<Kocp.Consumables.Characters.ConsumableController>();
                var server=new NetworkActor(source,1,0,"player",true,true);
                var client=new NetworkActor(target,1,0,"player",true,false);
                var medical=new ItemKey("MedicalItem",3);server.Backpack.Bag.Add(medical,2);
                var privateState=NetworkWire.Decode<NetworkActorState>(NetworkWire.Encode(server.Capture(true)));
                client.Apply(privateState);
                Assert.That(client.Backpack.Bag.Snapshot().Select(s=>s.Id),Is.EqualTo(server.Backpack.Bag.Snapshot().Select(s=>s.Id)));
                Assert.That(client.Weapons.State.Reserve,Is.EqualTo(server.Weapons.State.Reserve));
                Assert.That(client.Backpack.Bag.Count(medical),Is.EqualTo(2),"Legacy empty consumable projection must not erase the shared snapshot.");
                var publicState=NetworkWire.Decode<NetworkActorState>(NetworkWire.Encode(server.Capture(false)));
                Assert.That(publicState.HasBackpack,Is.False);
                Assert.That(publicState.Backpack==null||publicState.Backpack.Stacks==null||publicState.Backpack.Stacks.Length==0,Is.True);
                Assert.That(publicState.Ammunition,Is.Null.Or.Empty);
                Assert.That(publicState.Weapon.Reserve,Is.Zero);
                if(publicState.Skill!=null)Assert.That(publicState.Skill.Battery,Is.Zero);
            }
            finally{Object.DestroyImmediate(source);Object.DestroyImmediate(target);}
        }
        [Test]public void ServerRejectsInvalidAndStaleStackCommandsAndSettlesLoadedRoundsOnce()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Weapons/Player_Weapons.prefab");
            var source=Object.Instantiate(prefab);
            try
            {
                var server=new NetworkActor(source,1,0,"player",true,true);var bag=server.Backpack.Bag;
                var first=bag.Snapshot()[0];decimal expected=bag.Count(first.Item);
                var command=new BackpackCommand {Action=BackpackAction.Drop,StackId=first.Id,Amount="-1"};
                Assert.That(server.Request(new NetworkAction {Kind=NetworkActionKind.Backpack,Payload=JsonUtility.ToJson(command)}),Is.False);
                Assert.That(bag.Count(first.Item),Is.EqualTo(expected));
                command.Amount="1";command.StackId=long.MaxValue;
                Assert.That(server.Request(new NetworkAction {Kind=NetworkActionKind.Backpack,Payload=JsonUtility.ToJson(command)}),Is.False);
                var resource=new ItemKey("Resource",BackpackController.AmmoId(server.Weapons.State.Definition));
                decimal total=bag.Count(resource);
                foreach(int i in Enumerable.Range(0,3).Select(server.Weapons.SlotIndex).Where(i=>i>=0).Distinct())
                    if(BackpackController.AmmoId(server.Weapons.Runtime.StateAt(i).Definition)==resource.Id)total+=server.Weapons.Runtime.StateAt(i).Rounds;
                server.Health.ApplyDamage(10000);
                Assert.That(server.Backpack.SettleDeath(),Is.False);
                Assert.That(bag.Snapshot(),Is.Empty);
                Assert.That(ResourcePickup.Active.Where(p=>p.Item.Equals(resource)).Sum(p=>p.Amount),Is.EqualTo(total));
                for(int i=0;i<server.Weapons.Runtime.Count;i++)Assert.That(server.Weapons.Runtime.StateAt(i).Rounds,Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(source);
                foreach(var p in ResourcePickup.Active.ToArray())if(p)Object.DestroyImmediate(p.gameObject);
            }
        }
    }
}
