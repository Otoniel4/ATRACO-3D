using UnityEngine;

namespace Alarma.Player.Items
{
    internal static class PropContactFit
    {
        internal static bool TryNearest(Vector3 preferred, Vector3 firstCenter, float firstReach,
            Vector3 secondCenter, float secondReach, out Vector3 fitted)
        {
            Vector3 onFirst = firstCenter + Vector3.ClampMagnitude(preferred - firstCenter, firstReach);
            if ((onFirst - secondCenter).sqrMagnitude <= secondReach * secondReach)
            {
                fitted = onFirst;
                return true;
            }
            Vector3 onSecond = secondCenter + Vector3.ClampMagnitude(preferred - secondCenter, secondReach);
            if ((onSecond - firstCenter).sqrMagnitude <= firstReach * firstReach)
            {
                fitted = onSecond;
                return true;
            }

            // Si ambas restricciones están activas, el punto más cercano queda en su círculo de intersección.
            Vector3 span = secondCenter - firstCenter;
            float spacing = span.magnitude;
            if (spacing < .0001f || spacing > firstReach + secondReach || spacing < Mathf.Abs(firstReach - secondReach))
            {
                fitted = preferred;
                return false;
            }
            Vector3 axis = span / spacing;
            float along = (firstReach * firstReach - secondReach * secondReach + spacing * spacing) / (2f * spacing);
            Vector3 center = firstCenter + along * axis;
            float radius = Mathf.Sqrt(Mathf.Max(0f, firstReach * firstReach - along * along));
            Vector3 radial = Vector3.ProjectOnPlane(preferred - center, axis);
            if (radial.sqrMagnitude < .000001f) radial = Vector3.Cross(axis, Vector3.up);
            if (radial.sqrMagnitude < .000001f) radial = Vector3.Cross(axis, Vector3.right);
            fitted = center + radial.normalized * radius;
            return true;
        }
    }
}
