using System;
using System.Collections.Generic;
using Kocp.Consumables;
using Kocp.Operations;
using Kocp.Spatial;
using Kocp.WorldMap;
using UnityEngine;

namespace Kocp.Inventory
{
    // World stock is distinct from carried stock. Transfer only the amount the bag accepts.
    public sealed class ResourcePickup : MonoBehaviour
    {
        static readonly List<ResourcePickup> active=new List<ResourcePickup>();
        public static IReadOnlyList<ResourcePickup> Active
        {get{active.RemoveAll(p=>!p||!p.isActiveAndEnabled);return active;}}
        public ItemKey Item {get;private set;}
        public decimal Amount {get;private set;}
        public bool Authority {get;set;}=true;
        public IWorldSpace Space {get;private set;}
        bool taking;
        public static ResourcePickup Create(ItemKey key,decimal amount,Vector3 position,Transform source,ConsumableCatalog catalog,bool authority=true)
        {
            if(amount<=0)throw new ArgumentOutOfRangeException(nameof(amount));
            var rules=PlanningCatalog.Create();var validation=new ResourceBag(rules);
            if(validation.Quantize(key,amount)!=amount)throw new ArgumentException("Invalid pickup precision.");
            var go=new GameObject("Resource "+key);go.transform.position=position;
            var pickup=go.AddComponent<ResourcePickup>();pickup.Item=key;pickup.Amount=amount;pickup.Authority=authority;pickup.Space=WorldSpace.Space(source);
            try
            {
            var item=ConsumableItems.Find(catalog,key);
            if(item&&item.HeldPrefab){var model=Instantiate(item.HeldPrefab,go.transform);model.transform.localPosition=Vector3.zero;}
            else
            {
                var model=GameObject.CreatePrimitive(PrimitiveType.Cube);model.name=key.Id==6?"Battery":"Ammunition";
                model.transform.SetParent(go.transform,false);model.transform.localScale=new Vector3(.25f,.12f,.18f);
                var renderer=model.GetComponent<Renderer>();var properties=new MaterialPropertyBlock();
                var color=key.Id==6?new Color(1,.8f,.12f):key.Id==5?new Color(.65f,.25f,1):new Color(.35f,.7f,.65f);
                properties.SetColor("_BaseColor",color);properties.SetColor("_Color",color);renderer.SetPropertyBlock(properties);
            }
            foreach(var collider in go.GetComponentsInChildren<Collider>())collider.enabled=false;
            if(pickup.Space is MapWorld world)go.AddComponent<MapEntity>().Bind(world);
            if(!active.Contains(pickup))active.Add(pickup);
            return pickup;
            }
            catch
            {
                active.Remove(pickup);go.SetActive(false);
                if(Application.isPlaying)Destroy(go);else DestroyImmediate(go);
                throw;
            }
        }
        public float Distance(Transform actor)=>Space==WorldSpace.Space(actor)?Vector3.Distance(actor.position,Space?.Nearest(actor.position,transform.position)??transform.position):float.PositiveInfinity;
        public decimal TryTake(BackpackController actor)
        {
            if(taking||!Authority||!actor||!actor.HasSimulationAuthority||!actor.CanOperate||Amount<=0||Distance(actor.transform)>2)return 0;
            taking=true;
            try{var accepted=actor.Bag.Add(Item,Amount);Amount-=accepted;if(Amount==0){active.Remove(this);gameObject.SetActive(false);if(Application.isPlaying)Destroy(gameObject);else DestroyImmediate(gameObject);}return accepted;}
            finally{taking=false;}
        }
        public void ApplyAmount(decimal amount){if(Authority||amount<=0)throw new InvalidOperationException();Amount=amount;}
        void OnEnable(){if(!active.Contains(this))active.Add(this);}
        void OnDisable()=>active.Remove(this);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetRegistry()=>active.Clear();
    }
}
