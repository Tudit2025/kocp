using UnityEngine;

namespace Kocp.Skills.Characters
{
    public enum SkillDelivery { Attach, Ground, Follow, Station, Strike, HandService }
    public enum SkillEffect { Barrier, Damage, Heal }
    [CreateAssetMenu(menuName="KOCP/Skill Definition")]
    public sealed class SkillDefinition : ScriptableObject
    {
        public string Id, Label;
        public GameObject Prefab;
        public SkillDelivery Primary, Secondary;
        public SkillEffect Effect;
        public float Durability = 100, Deposit = 20, Cost = 2, Amount = 12, Interval = .5f, Range = 12, DeployRange = 12;
        public Vector3 AttachOffset = new Vector3(.4f, 1.3f, 0);
        public bool RestrictToSidearm;
        public void Validate()
        {
            if (!Prefab || string.IsNullOrWhiteSpace(Id)) throw new System.InvalidOperationException("Incomplete skill definition");
            foreach (float v in new[] {Durability,Deposit,Cost,Amount,Interval,Range,DeployRange})
                if (!float.IsFinite(v) || v <= 0) throw new System.InvalidOperationException("Invalid skill parameter: " + Id);
        }
    }
}
