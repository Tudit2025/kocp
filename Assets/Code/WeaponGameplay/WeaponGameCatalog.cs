using System;
using System.Linq;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    [CreateAssetMenu(menuName="KOCP/Game/Weapon Catalog")]
    public sealed class WeaponGameCatalog : ScriptableObject
    {
        public WeaponDefinition[] weapons;
        public Material traceMaterial;
        public void Validate()
        {
            if(weapons==null||weapons.Length==0||weapons.Any(w=>!w))throw new InvalidOperationException("Empty weapon registry");
            foreach(var w in weapons)w.Validate();
            if(weapons.Select(w=>w.id).Distinct().Count()!=weapons.Length)throw new InvalidOperationException("Duplicate weapon IDs");
            if(!traceMaterial)throw new InvalidOperationException("Assign an existing trace material");
        }
    }
}
