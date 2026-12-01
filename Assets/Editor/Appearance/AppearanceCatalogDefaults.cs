using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace Kocp.Appearance.Editor
{
    // Stable style IDs and palettes belong to authoring data, not an obsolete body catalog.
    static class AppearanceCatalogDefaults
    {
        const string MaterialRoot = "Assets/Art/PixelMaterials";
        public static AppearanceCatalog Create()
        {
            var catalog = ScriptableObject.CreateInstance<AppearanceCatalog>();
            catalog.skinMaterials = Mats("Skin_Light", "Skin_Medium", "Skin_Dark");
            catalog.hairMaterials = Mats("Hair_Black", "Hair_Brown", "Hair_Grey");
            int Mask(params SurfaceRegion[] regions) => regions.Aggregate(0,(mask,region)=>mask | (1 << (int)region));
            var cloth = Mats("Cloth_Ivory","Cloth_Grey","Cloth_Navy","Cloth_PlaidRedBlack","Cloth_PlaidBlueWhite");
            var nylon = Mats("Tactical_Olive","Tactical_Sand","Tactical_Charcoal");
            var shoes = Mats("Leather_Black","Leather_Brown","Rubber_HardBlack");
            int torso = Mask(SurfaceRegion.Torso), shortSleeve = Mask(SurfaceRegion.ShortSleeve), longSleeve = Mask(SurfaceRegion.LongSleeve);
            int upperLegs = Mask(SurfaceRegion.Waist,SurfaceRegion.Thigh), lowerLegs = Mask(SurfaceRegion.Calf,SurfaceRegion.Ankle);
            catalog.items = new[]
            {
                new AppearanceItem { id="upper_vest",displayName="贴身背心",category=AppearanceCategory.UpperFitted,coloredRegions=torso,materials=cloth },
                new AppearanceItem { id="upper_short",displayName="贴身短袖",category=AppearanceCategory.UpperFitted,coloredRegions=torso|shortSleeve,materials=cloth },
                new AppearanceItem { id="upper_long",displayName="贴身长袖",category=AppearanceCategory.UpperFitted,coloredRegions=torso|shortSleeve|longSleeve,materials=cloth },
                new AppearanceItem { id="lower_jeans",displayName="长裤与低帮鞋",category=AppearanceCategory.LowerBody,coloredRegions=upperLegs|lowerLegs,footwearRegions=Mask(SurfaceRegion.Foot),materials=Mats("Denim_DarkBlue","Denim_LightBlue","Denim_Black"),footwearMaterials=shoes },
                new AppearanceItem { id="lower_shorts",displayName="短裤与低帮鞋",category=AppearanceCategory.LowerBody,coloredRegions=upperLegs,footwearRegions=Mask(SurfaceRegion.Foot),materials=nylon,footwearMaterials=shoes },
                new AppearanceItem { id="lower_cargo",displayName="工装裤与短靴",category=AppearanceCategory.LowerBody,coloredRegions=upperLegs|Mask(SurfaceRegion.Calf),footwearRegions=Mask(SurfaceRegion.Ankle,SurfaceRegion.Foot),materials=nylon,footwearMaterials=shoes },
                new AppearanceItem { id="head_none",displayName="无头饰",category=AppearanceCategory.Headwear,materials=nylon },
                new AppearanceItem { id="head_cap",displayName="棒球帽",category=AppearanceCategory.Headwear,hiddenRegions=Mask(SurfaceRegion.Hair),materials=nylon },
                new AppearanceItem { id="head_helmet",displayName="头盔",category=AppearanceCategory.Headwear,hiddenRegions=Mask(SurfaceRegion.Hair),materials=nylon },
                new AppearanceItem { id="torso_vest_light",displayName="轻型护具",category=AppearanceCategory.TorsoAddon,occupies=AttachmentLocation.Front,materials=nylon },
                new AppearanceItem { id="torso_vest",displayName="中型护具",category=AppearanceCategory.TorsoAddon,occupies=AttachmentLocation.Front,materials=nylon },
                new AppearanceItem { id="torso_vest_heavy",displayName="重型护具",category=AppearanceCategory.TorsoAddon,occupies=AttachmentLocation.Front,materials=nylon },
                new AppearanceItem { id="torso_pack",displayName="背包",category=AppearanceCategory.TorsoAddon,occupies=AttachmentLocation.Back,materials=nylon }
            };
            ItemSelection Pick(string id,int color=0,int footwear=0) => new ItemSelection { id=id,color=color,footwearColor=footwear };
            catalog.defaults = new AppearanceSelection { upper=Pick("upper_short"),lower=Pick("lower_jeans"),head=Pick("head_none") };
            catalog.presets = new[]
            {
                catalog.defaults.Copy(),
                new AppearanceSelection { skin=1,upper=Pick("upper_long",3),lower=Pick("lower_jeans",2,1),head=Pick("head_cap",2),additions=new[]{Pick("torso_pack",1)} },
                new AppearanceSelection { skin=1,upper=Pick("upper_long",1),lower=Pick("lower_cargo",0),head=Pick("head_helmet"),additions=new[]{Pick("torso_vest"),Pick("torso_pack")} }
            };
            catalog.presetNames = new[] { "便装", "野外", "战术" };
            return catalog;
        }
        static Material[] Mats(params string[] names)=>names.Select(Shared).ToArray();
        static Material Shared(string name)
        {
            foreach(var group in new[]{"Character","Scene","Props"})
            {var material=AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot+"/Materials/"+group+"/M_"+name+".mat");if(material)return material;}
            throw new InvalidOperationException("Required existing material is missing: "+name);
        }
    }
}
