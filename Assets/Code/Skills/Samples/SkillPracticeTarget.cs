using Kocp.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kocp.Skills.Samples
{
    public sealed class SkillPracticeTarget:MonoBehaviour
    {
        public DamageableTarget Target;
        void Start()=>Injure();
        void Injure(){Target.ResetTarget();Target.ApplyDamage(65);}
        void Update(){if(Keyboard.current!=null&&Keyboard.current.f10Key.wasPressedThisFrame)Injure();}
        void OnGUI()
        {
            if(!Target||!Camera.main)return;
            var p=Camera.main.WorldToScreenPoint(transform.position+Vector3.up*1.3f);if(p.z<0)return;
            GUI.Label(new Rect(p.x-95,Screen.height-p.y,220,45),$"ALLY {Target.Health:F0}/{Target.MaximumHealth:F0}\nF10: injure again");
        }
    }
}
