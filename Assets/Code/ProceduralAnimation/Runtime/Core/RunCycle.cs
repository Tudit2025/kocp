using UnityEngine;

namespace Kocp.ProceduralAnimation
{
    /// <summary>
    /// Dimensionless running shapes measured from Docs/Rifle Run.fbx (0.667 s / stride).
    /// Contact is phase zero. Distances, heading, contact timing and ground targets remain procedural.
    /// No clip sampling, bone names or reference-skeleton dimensions are used at runtime.
    /// </summary>
    public static class RunCycle
    {
        // The pelvis bottoms out after contact, rises through push-off, then falls before landing.
        public static float Height(float phase) => -.897f * Mathf.Sin(phase * Mathf.PI * 4) + .440f * Mathf.Cos(phase * Mathf.PI * 4);
        public static float PelvisPitch(float phase) => -1.52f * Mathf.Sin(phase * Mathf.PI * 4) - .83f * Mathf.Cos(phase * Mathf.PI * 4);
        public static float ChestPitch(float phase) => .23f * Mathf.Sin(phase * Mathf.PI * 4) - .67f * Mathf.Cos(phase * Mathf.PI * 4);

        // The reference's joined wrists sweep once per stride, with a smaller twice-per-
        // stride lift. Fit the hand-to-hand axis, excluding its mean carry orientation;
        // each weapon still owns its grip spacing and its authored carry angle.
        public static Vector3 CarrySwing(float phase)
        {
            float a=phase*Mathf.PI*2,s=Mathf.Sin(a),c=Mathf.Cos(a),s2=Mathf.Sin(a*2),c2=Mathf.Cos(a*2);
            return new Vector3(5.57f*s-8.71f*c+.21f*s2+.36f*c2,
                6.50f*s-15.91f*c+1.03f*s2+.72f*c2,0);
        }
        // Shoulder-to-elbow directions from the same reference phase, normalized by
        // its upper-arm length. Anatomical sides must not use legacy rig-slot labels.
        public static Vector3 ElbowDirection(float phase,bool anatomicalRight)
        {
            float a=phase*Mathf.PI*2,s=Mathf.Sin(a),c=Mathf.Cos(a),s2=Mathf.Sin(a*2),c2=Mathf.Cos(a*2);
            Vector3 offset=anatomicalRight
                ? new Vector3(.1438f,-.2196f,.1337f)+new Vector3(.0588f,.0322f,-.011f)*s+new Vector3(-.0889f,-.0400f,.0322f)*c+
                    new Vector3(.003f,-.0095f,.0068f)*s2+new Vector3(-.0002f,.002f,-.009f)*c2
                : new Vector3(-.1384f,-.2617f,.0286f)+new Vector3(.0425f,-.0206f,.0327f)*s+new Vector3(-.0722f,.0324f,-.0464f)*c+
                    new Vector3(-.001f,-.0078f,.0071f)*s2+new Vector3(.012f,-.0018f,-.0058f)*c2;
            return offset.normalized;
        }

        // Heel recovery peaks behind the hip before the knee comes through. The final
        // extension overshoots slightly, then retracts into contact instead of stamping down.
        public static Vector2 Recovery(float t)
        {
            t = Mathf.Clamp01(t);
            if (t < .22f) return Segment(t / .22f, new Vector2(0, 0), new Vector2(-.14f, .64f), new Vector2(-.6f, 2.4f), new Vector2(0, 2.4f), .22f);
            if (t < .40f) return Segment((t - .22f) / .18f, new Vector2(-.14f, .64f), new Vector2(.20f, 1), new Vector2(0, 2.4f), new Vector2(2.3f, 0), .18f);
            if (t < .78f) return Segment((t - .40f) / .38f, new Vector2(.20f, 1), new Vector2(.98f, .22f), new Vector2(2.3f, 0), new Vector2(.8f, -2), .38f);
            return Segment((t - .78f) / .22f, new Vector2(.98f, .22f), new Vector2(1, 0), new Vector2(.8f, -2), new Vector2(-.6f, 0), .22f);
        }
        static Vector2 Segment(float t, Vector2 a, Vector2 b, Vector2 da, Vector2 db, float duration)
        {
            float t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * a + (t3 - 2 * t2 + t) * duration * da +
                (-2 * t3 + 3 * t2) * b + (t3 - t2) * duration * db;
        }
    }
}
