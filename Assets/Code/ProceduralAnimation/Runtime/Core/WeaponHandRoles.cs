namespace Kocp.ProceduralAnimation
{
    // These are anatomical sides: +Z forward, +Y up, +X the character's right.
    // Prototype03's legacy Left/Right rig slots are named from the front view.
    // Resolve their bind-pose positions instead of treating slot names as anatomy.
    public static class WeaponHandRoles
    {
        public const HandSide Primary = HandSide.Right;
        public const HandSide Support = HandSide.Left;
        public const HandSide Shoulder = HandSide.Right;

        public static HandSide ToRigSide(HandSide anatomicalSide, SkeletonMetrics metrics)
        {
            bool namesMatchAnatomy = metrics.LeftShoulder.x < metrics.RightShoulder.x;
            return namesMatchAnatomy ? anatomicalSide : anatomicalSide == HandSide.Left ? HandSide.Right : HandSide.Left;
        }
        public static HandSide PrimaryFor(SkeletonMetrics metrics) => ToRigSide(Primary, metrics);
        public static HandSide SupportFor(SkeletonMetrics metrics) => ToRigSide(Support, metrics);
        public static HandSide ShoulderFor(SkeletonMetrics metrics) => ToRigSide(Shoulder, metrics);
    }
}
