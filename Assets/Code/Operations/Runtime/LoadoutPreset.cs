using System;
using System.Collections.Generic;
using System.Linq;

namespace Kocp.Operations
{
    // Persistent configuration only. No ammunition, health or match progression is saved here.
    [Serializable]
    public sealed class LoadoutPreset
    {
        public int ClassId, PrimaryId, SecondaryId, HeavyRoundId, SkillId;
        public int[] Modules=Array.Empty<int>();
        public int[][] PrimaryAttachments={Array.Empty<int>(),Array.Empty<int>(),Array.Empty<int>()};
        public int[][] SecondaryAttachments={Array.Empty<int>(),Array.Empty<int>(),Array.Empty<int>()};
        public LoadoutPreset Copy() => new LoadoutPreset {ClassId=ClassId,PrimaryId=PrimaryId,SecondaryId=SecondaryId,
            HeavyRoundId=HeavyRoundId,SkillId=SkillId,Modules=(int[])Modules.Clone(),
            PrimaryAttachments=PrimaryAttachments.Select(a=>(int[])a.Clone()).ToArray(),
            SecondaryAttachments=SecondaryAttachments.Select(a=>(int[])a.Clone()).ToArray()};
        public string[] Validate(Catalog catalog)
        {
            var errors=new List<string>();
            try
            {
                var c=catalog.Row("ClassRule",ClassId);
                if(!c.Ids("primaryIds").Contains(PrimaryId)) errors.Add("Primary weapon is not allowed for this class.");
                if(c.Int("secondaryId")!=SecondaryId) errors.Add("Secondary weapon is not allowed for this class.");
                if(catalog.Row("HeavyRound",HeavyRoundId).Int("heavyId")!=c.Int("heavyId")) errors.Add("Heavy ammunition does not belong to this class.");
                if(!c.Ids("skillIds").Contains(SkillId)) errors.Add("Skill is not allowed for this class.");
                int capacity=catalog.Row("CharacterBase",c.Int("baseId")).Int("moduleCap");
                if(Modules==null||Modules.Length!=capacity||Modules.Distinct().Count()!=capacity) errors.Add("Fill every module slot with a distinct module.");
                else if(Modules.Any(m=>catalog.Row("SkillModule",m).Int("skillId")!=SkillId)) errors.Add("Modules must belong to the selected skill.");
                ValidateStages(catalog,1,PrimaryId,PrimaryAttachments,errors);
                ValidateStages(catalog,2,SecondaryId,SecondaryAttachments,errors);
            }
            catch(Exception e) when(e is KeyNotFoundException || e is NullReferenceException) { errors.Add("Unknown or missing configuration identity."); }
            return errors.ToArray();
        }
        static void ValidateStages(Catalog c,int slot,int gun,int[][] sets,List<string> errors)
        {
            var stages=c.Row("ProgressSlot",slot).Ids("stageIds");
            if(sets==null||sets.Length!=stages.Length) {errors.Add("Every weapon stage needs a saved attachment set.");return;}
            for(int i=0;i<sets.Length;i++)
            {
                if(sets[i]==null) {errors.Add("Missing attachment stage.");continue;}
                var parts=new HashSet<int>();var groups=new HashSet<int>();int points=0;
                foreach(int id in sets[i])
                {
                    var a=c.Row("Attachment",id);points+=a.Int("points");
                    if(!a.Ids("gunIds").Contains(gun)||!parts.Add(a.Int("part")) || (a.Has("exclusive")&&!groups.Add(a.Int("exclusive"))))
                        errors.Add($"Slot {slot}, stage {i+1}: incompatible or conflicting attachment {id}.");
                }
                if(points>c.Row("GrowthStage",stages[i]).Int("pointCap")) errors.Add($"Slot {slot}, stage {i+1}: point budget exceeded.");
            }
        }
    }
    public sealed class PresetBook
    {
        readonly Catalog catalog;
        readonly Dictionary<(int,int),LoadoutPreset> saved=new Dictionary<(int,int),LoadoutPreset>();
        public PresetBook(Catalog catalog) {this.catalog=catalog;}
        public string[] Save(int slot,LoadoutPreset preset)
        {
            if(preset==null)return new[]{"Missing preset."};
            var errors=preset.Validate(catalog);
            if(errors.Length!=0)return errors;
            if(slot<0||slot>=catalog.Row("ClassRule",preset.ClassId).Int("presetCap"))return new[]{"Invalid preset slot."};
            saved[(preset.ClassId,slot)]=preset.Copy();return Array.Empty<string>();
        }
        public LoadoutPreset Get(int classId,int slot) => saved.TryGetValue((classId,slot),out var p)?p.Copy():null;
    }
    public sealed class MatchProgress
    {
        readonly Catalog catalog;
        readonly Dictionary<int,int> stages=new Dictionary<int,int>();
        public MatchProgress(Catalog catalog) {this.catalog=catalog;foreach(var r in catalog.Rows("ProgressSlot")) stages.Add(r.Id,r.Int("start"));}
        public int Stage(int slot) => stages[slot];
        public RuleRow Current(int slot) => catalog.Row("GrowthStage",catalog.Row("ProgressSlot",slot).Ids("stageIds")[Stage(slot)-1]);
        public bool CanUpgrade(int slot) => stages.ContainsKey(slot)&&Stage(slot)<catalog.Row("ProgressSlot",slot).Ids("stageIds").Length;
        public bool UpgradeFromReward(int slot) {if(slot==3||!CanUpgrade(slot))return false;stages[slot]++;return true;}
        public bool UpgradeAtSite(int slot,ref int siteComponents)
        {
            if(slot==3||!CanUpgrade(slot))return false;
            int cost=catalog.Row("GrowthStage",catalog.Row("ProgressSlot",slot).Ids("stageIds")[Stage(slot)]).Int("cost");
            if(siteComponents<cost)return false;siteComponents-=cost;stages[slot]++;return true;
        }
        public bool EnhanceHeavy(bool bossDead) {if(!bossDead||!CanUpgrade(3))return false;stages[3]++;return true;}
        public int[] ActiveModules(LoadoutPreset preset) => preset.Modules.Take(Current(4).Int("moduleCount")).ToArray();
        public int[] Attachments(LoadoutPreset preset,int slot) => (int[])(slot==1?preset.PrimaryAttachments[Stage(1)-1]:preset.SecondaryAttachments[Stage(2)-1]).Clone();
    }
}
