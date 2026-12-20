using System;
using System.IO;
using System.Linq;
using Kocp.Combat;
using Kocp.Health;
using Kocp.PlayerControl;
using Kocp.Skills.Characters;
using Kocp.Skills.Samples;
using Kocp.WeaponGameplay.Samples;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kocp.Skills.Editor
{
    public static class SkillRuntimeBuilder
    {
        const string Root="Assets/Game/Skills";
        [MenuItem("Tools/KOCP/Skills/Build Playable Training Scene")]
        public static void Build()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Directory.CreateDirectory(Root+"/Definitions");AssetDatabase.Refresh();
            string[] ids={"shield","hammer","station","turret","drone","hive"};
            string[] labels={"Shield Generator","Breaching Hammer","Supply Station","Auto Turret","Field Drone","Micro Hive"};
            var definitions=new SkillDefinition[6];
            for(int i=0;i<6;i++)
            {
                string path=Root+"/Definitions/SD_"+ids[i]+".asset";
                var d=AssetDatabase.LoadAssetAtPath<SkillDefinition>(path);
                if(!d)
                {
                    d=ScriptableObject.CreateInstance<SkillDefinition>();d.Id=ids[i];d.Label=labels[i];
                    d.Prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Skills/Prefabs/SK_"+ids[i]+".prefab");
                    d.Primary=SkillDelivery.Attach;d.Secondary=SkillDelivery.Ground;d.Effect=SkillEffect.Damage;
                    switch(i)
                    {
                        case 0:d.Effect=SkillEffect.Barrier;d.Durability=250;d.Deposit=50;d.AttachOffset=new Vector3(0,0,.55f);d.RestrictToSidearm=true;break;
                        case 1:d.Primary=d.Secondary=SkillDelivery.Strike;d.Cost=12;d.Amount=45;d.Range=2.8f;break;
                        case 2:d.Primary=SkillDelivery.HandService;d.Effect=SkillEffect.Heal;d.Durability=120;d.Amount=20;d.Cost=10;d.Interval=1;d.Range=5;d.AttachOffset=new Vector3(.4f,.75f,.4f);break;
                        case 3:d.Amount=10;d.Cost=2;d.Range=15;d.Interval=.5f;d.AttachOffset=new Vector3(.45f,1.25f,0);break;
                        case 4:d.Primary=SkillDelivery.Follow;d.Secondary=SkillDelivery.Station;d.Durability=80;d.Amount=8;d.Cost=2;d.Range=12;d.Interval=.6f;break;
                        case 5:d.Amount=12;d.Cost=3;d.Range=5;d.Interval=1;d.AttachOffset=new Vector3(-.35f,.7f,-.15f);break;
                    }
                    AssetDatabase.CreateAsset(d,path);
                }
                d.Validate();definitions[i]=d;
            }
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/CharacterDemo.unity");
            foreach(var demo in UnityEngine.Object.FindObjectsByType<WeaponInteractionDemo>(FindObjectsSortMode.None))
            {demo.InitialView=0;demo.ShowInterface=false;demo.KeyboardControls=false;}
            var players=UnityEngine.Object.FindObjectsByType<WeaponGameInput>(FindObjectsSortMode.None);
            if(players.Length!=1)throw new InvalidOperationException("Expected one training player, got "+players.Length);
            var p=players[0];p.ControlsEnabled=true;
            var actor=p.gameObject.GetComponent<SkillActor>()??p.gameObject.AddComponent<SkillActor>();
            actor.Definitions=definitions;actor.Owner=p.Weapons.Combatant;
            actor.BeamMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Props/M_Emissive_Green.mat");
            var input=p.gameObject.GetComponent<SkillPlayerInput>()??p.gameObject.AddComponent<SkillPlayerInput>();input.Actor=actor;input.Player=p;input.TrainingSupply=true;
            CombatAffiliation.AssignIfMissing(p.gameObject,0);
            var friend=GameObject.CreatePrimitive(PrimitiveType.Capsule);friend.name="Injured ally - platform target";friend.transform.position=p.transform.position+new Vector3(-3,1,2);
            friend.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/PixelMaterials/Materials/Props/M_PaintedMetal_Blue.mat");
            friend.AddComponent<CombatAffiliation>().Team=0;
            var target=friend.AddComponent<DamageableTarget>();target.HealthConfiguration=new HealthSettings{MaximumHealth=100,RegenerationPerSecond=0,CombatRestorationPerSecond=0};target.ResetTarget();
            var practice=friend.AddComponent<SkillPracticeTarget>();practice.Target=target;
            EditorSceneManager.SaveScene(scene,Root+"/SkillTraining.unity");AssetDatabase.SaveAssets();
        }
        public static void BuildBatch()
        {try{Build();Debug.Log("SKILL_RUNTIME_BUILD_OK");EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    }
}
