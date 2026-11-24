using UnityEngine;

namespace Alarma.Traffic
{
    public static class VehicleServiceSweep
    {
        public static Vector3 HalfExtents(Vector3 body, Vector3 bodyCenter, Quaternion from, Quaternion to)
        {
            float halfAngle = Quaternion.Angle(from, to) * Mathf.Deg2Rad * .5f;
            float sine = Mathf.Sin(halfAngle);
            float drift = 1f - Mathf.Cos(halfAngle);
            float centerX = Mathf.Abs(bodyCenter.x), centerZ = Mathf.Abs(bodyCenter.z);
            // En el marco del giro medio, una esquina invade el otro eje del rectángulo.
            return new Vector3(body.x + (body.z + centerZ) * sine + centerX * drift, body.y,
                body.z + (body.x + centerX) * sine + centerZ * drift);
        }
    }
}
