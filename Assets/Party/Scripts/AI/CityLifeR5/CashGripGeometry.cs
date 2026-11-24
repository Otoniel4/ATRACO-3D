using UnityEngine;

namespace Alarma.AI.CityLife
{
    internal static class CashGripGeometry
    {
        internal static Vector3 PalmOffset(float halfWidth, float end, bool above)
            => new Vector3((halfWidth + .039f) * end, above ? .090f : -.060f, above ? .018f : -.018f);

        internal static Vector3 BarterPalmOffset(float halfWidth, float halfDepth, float end)
            => new Vector3((halfWidth + .044f) * end, .085f, (halfDepth + .0045f) * end);

        internal static bool AtCorner(Vector3 localError)
            => Mathf.Abs(localError.x) <= .025f && Mathf.Abs(localError.y) <= .012f && Mathf.Abs(localError.z) <= .014f;
    }
}
