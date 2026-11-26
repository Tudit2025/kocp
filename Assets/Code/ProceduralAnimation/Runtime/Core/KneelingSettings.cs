using System;
using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    [Serializable]
    public sealed class KneelingSettings
    {
        public bool Enabled = true;
        public bool LeftKneeDown;
        public float SettleTime = .12f, EnterTime = .65f, ExitTime = .26f;
        [Tooltip("Distances at reference skeleton size; contact clearance is the knee joint centre height.")]
        public float KneeClearance = .065f, KneeBack = .12f, FrontFootForward = .34f;
        public float StanceWidth = .035f, HipsBack = .045f, StepLift = .065f;
        [Range(0, 80)] public float RearFootPitch = 65;
        public KneelingSettings CopyValidated()
        {
            foreach (var field in typeof(KneelingSettings).GetFields())
                if (field.FieldType == typeof(float) && (!float.IsFinite((float)field.GetValue(this)) || (float)field.GetValue(this) < 0))
                    throw new ArgumentException("Invalid kneeling setting: " + field.Name);
            if (EnterTime <= 0 || ExitTime <= 0 || KneeClearance <= 0 || RearFootPitch > 80)
                throw new ArgumentException("Invalid kneeling timing or contact geometry.");
            return (KneelingSettings)MemberwiseClone();
        }
    }
}
