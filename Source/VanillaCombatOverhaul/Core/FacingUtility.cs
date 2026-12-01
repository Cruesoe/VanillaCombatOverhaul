using UnityEngine;
using Verse;

namespace VanillaCombatOverhaul
{
    public static class FacingUtility
    {
        public static AttackFacing Relative(IntVec3 origin, Thing target)
        {
            // Downed pawns count every attack as frontal.
            if (target is Pawn p && p.Downed)
            {
                return AttackFacing.Front;
            }

            var offset = (target.Position - origin).ToVector3().Yto0();
            if (offset == Vector3.zero)
            {
                return AttackFacing.Front;
            }
            return FromTravelAngle(Quaternion.LookRotation(offset).eulerAngles.y, target);
        }

        public static AttackFacing FromTravelAngle(float travelAngle, Thing target)
        {
            if (target is Pawn p && p.Downed)
            {
                return AttackFacing.Front;
            }
            return FromTravelAngleFor(travelAngle, target.Rotation);
        }

        public static AttackFacing FromTravelAngleFor(float travelAngle, Rot4 targetRotation)
        {
            var incoming = Rot4.FromAngleFlat(travelAngle);
            switch (Rot4.GetRelativeRotation(incoming, targetRotation))
            {
                case RotationDirection.Opposite:
                    return AttackFacing.Front;
                case RotationDirection.Clockwise:
                    return AttackFacing.Right;
                case RotationDirection.Counterclockwise:
                    return AttackFacing.Left;
                default:
                    return AttackFacing.Rear;
            }
        }
    }
}
