using UnityEngine;

namespace Kocp.Combat
{
    public static class CombatMath
    {
        public static float Suppress(float current,float efficiency,float threat)=>Mathf.Clamp(current*(1-efficiency*threat),.3f,1);
    }
}
