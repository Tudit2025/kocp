using System;
using System.Linq;
using UnityEngine;

namespace Kocp.Operations.Unity
{
    // An independent out-of-match entry. It never edits a live participant's equipment.
    public sealed class PresetWorkshop : MonoBehaviour
    {
        Catalog catalog;
        PresetBook book;
        LoadoutPreset draft;
        int slot,stage;
        Vector2 scroll;
        string notice="Choose a class and edit its saved presets.";
        const string KeyPrefix="KOCP.Presets.v1.";
        void Awake()
        {
            catalog=PlanningCatalog.Create();book=new PresetBook(catalog);
            foreach(var c in catalog.Rows("ClassRule"))for(int i=0;i<c.Int("presetCap");i++)
            {
                string data=PlayerPrefs.GetString(KeyPrefix+c.Id+"."+i,"");
                if(PresetCodec.TryDecode(data,catalog,out var saved)&&saved.ClassId==c.Id)book.Save(i,saved);
            }
            SelectClass(1);
        }
        LoadoutPreset Default(int id)
        {
            var c=catalog.Row("ClassRule",id);int skill=c.Ids("skillIds")[0];
            return new LoadoutPreset{ClassId=id,PrimaryId=c.Ids("primaryIds")[0],SecondaryId=c.Int("secondaryId"),SkillId=skill,
                HeavyRoundId=catalog.Rows("HeavyRound").First(r=>r.Int("heavyId")==c.Int("heavyId")).Id,
                Modules=catalog.Rows("SkillModule").Where(r=>r.Int("skillId")==skill).Take(3).Select(r=>r.Id).ToArray()};
        }
        void SelectClass(int id){slot=0;stage=0;draft=book.Get(id,slot)??Default(id);}
        void OnGUI()
        {
            if(catalog==null)return;
            GUILayout.BeginArea(new Rect(16,16,Mathf.Min(Screen.width-32,1000),Screen.height-32),GUI.skin.box);
            scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("OUT-OF-MATCH LOADOUT WORKSHOP / 局外出战预设");
            GUILayout.Label("Weapon meshes are placeholders. Saved configuration is independent of match progression.");
            GUILayout.BeginHorizontal();foreach(var c in catalog.Rows("ClassRule"))if(GUILayout.Button(c.Text("name")))SelectClass(c.Id);GUILayout.EndHorizontal();
            var rule=catalog.Row("ClassRule",draft.ClassId);
            GUILayout.Label(rule.Text("role")+" | Armor "+rule.Int("armorMax")+" / Grade "+rule.Int("armorGrade"));
            GUILayout.BeginHorizontal();for(int i=0;i<rule.Int("presetCap");i++)if(GUILayout.Button("Preset "+(i+1)+(slot==i?" *":"")))
            {slot=i;draft=book.Get(draft.ClassId,slot)??Default(draft.ClassId);}GUILayout.EndHorizontal();
            GUILayout.Label("Primary weapon");GUILayout.BeginHorizontal();foreach(int id in rule.Ids("primaryIds"))if(GUILayout.Button(catalog.Row("Firearm",id).Text("name")+(draft.PrimaryId==id?" *":"")))
            {draft.PrimaryId=id;draft.PrimaryAttachments=new[]{Array.Empty<int>(),Array.Empty<int>(),Array.Empty<int>()};}GUILayout.EndHorizontal();
            GUILayout.Label("Secondary: "+catalog.Row("Firearm",draft.SecondaryId).Text("name"));
            GUILayout.BeginHorizontal();for(int i=0;i<3;i++)if(GUILayout.Button("Stage "+(i+1)+(stage==i?" *":"")))stage=i;GUILayout.EndHorizontal();
            Attachments("Primary attachments",draft.PrimaryId,draft.PrimaryAttachments);
            Attachments("Secondary attachments",draft.SecondaryId,draft.SecondaryAttachments);
            GUILayout.Label("Heavy round");GUILayout.BeginHorizontal();foreach(var r in catalog.Rows("HeavyRound").Where(r=>r.Int("heavyId")==rule.Int("heavyId")))
                if(GUILayout.Button(r.Text("name")+(draft.HeavyRoundId==r.Id?" *":"")))draft.HeavyRoundId=r.Id;GUILayout.EndHorizontal();
            GUILayout.Label("Skill");GUILayout.BeginHorizontal();foreach(int id in rule.Ids("skillIds"))if(GUILayout.Button(catalog.Row("SkillBody",id).Text("name")+(draft.SkillId==id?" *":"")))
            {draft.SkillId=id;draft.Modules=catalog.Rows("SkillModule").Where(r=>r.Int("skillId")==id).Take(3).Select(r=>r.Id).ToArray();}GUILayout.EndHorizontal();
            GUILayout.Label("Module unlock order (all three must be distinct)");
            for(int i=0;i<draft.Modules.Length;i++)
            {
                GUILayout.BeginHorizontal();GUILayout.Label("Stage "+(i+1),GUILayout.Width(80));
                foreach(var module in catalog.Rows("SkillModule").Where(r=>r.Int("skillId")==draft.SkillId))
                    if(GUILayout.Button(module.Text("name")+(draft.Modules[i]==module.Id?" *":"")))draft.Modules[i]=module.Id;
                GUILayout.EndHorizontal();
            }
            var errors=draft.Validate(catalog);foreach(string error in errors)GUILayout.Label("! "+error);
            GUI.enabled=errors.Length==0;
            if(GUILayout.Button("Save preset / 保存"))
            {
                var result=book.Save(slot,draft);
                if(result.Length==0){PlayerPrefs.SetString(KeyPrefix+draft.ClassId+"."+slot,PresetCodec.Encode(draft));PlayerPrefs.Save();notice="Saved. This configuration will survive reopening the scene.";}
                else notice=string.Join("\n",result);
            }
            GUI.enabled=true;GUILayout.Label(notice);GUILayout.EndScrollView();GUILayout.EndArea();
        }
        void Attachments(string title,int gun,int[][] stages)
        {
            var row=catalog.Row("Firearm",gun);var installed=stages[stage];
            int points=installed.Sum(id=>catalog.Row("Attachment",id).Int("points"));
            GUILayout.Label(title+" | "+points+" / "+catalog.Row("GrowthStage",stage+1).Int("pointCap")+" points");
            GUILayout.BeginHorizontal();foreach(var a in catalog.Rows("Attachment").Where(a=>a.Ids("gunIds").Contains(gun)))
            {
                bool selected=installed.Contains(a.Id);bool value=GUILayout.Toggle(selected,a.Text("name"));
                if(selected!=value)stages[stage]=value?installed.Concat(new[]{a.Id}).ToArray():installed.Where(id=>id!=a.Id).ToArray();
            }
            GUILayout.EndHorizontal();
            decimal accuracy=row.Number("accuracy"),recoil=row.Number("recoil"),bloom=row.Number("bloom"),recovery=row.Number("recovery"),range=row.Number("rangeM");int magazine=row.Int("magSize");
            foreach(int id in stages[stage]){var a=catalog.Row("Attachment",id);accuracy*=a.Number("accuracyMul",1);recoil*=a.Number("recoilMul",1);bloom*=a.Number("bloomMul",1);recovery*=a.Number("recoveryMul",1);range*=a.Number("rangeMul",1);magazine+=a.Int("magPlus");}
            GUILayout.Label($"Planning preview: accuracy {accuracy:0.###}, recoil {recoil:0.###}, bloom {bloom:0.###}, recovery {recovery:0.###}, range {range:0.##}, magazine {magazine}");
        }
    }
}
