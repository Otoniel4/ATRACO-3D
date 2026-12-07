using UnityEngine;

namespace Alarma.AI.CityLife
{
    // Calibra la palma anatómica para apoyar una mano abierta sobre una superficie.
    // El marcador de bolsa se conserva: pertenece a las interacciones de compra.
    internal sealed class SurfaceHandPose
    {
        public Transform Wrist { get; }
        private readonly Vector3 offset;
        private readonly Quaternion frame;
        private readonly float palmHalfWidth;
        public Vector3 Position => Wrist.position + Wrist.rotation * offset;
        // Giro actual de la mano: Z hacia las puntas de los dedos, Y saliendo de la palma.
        public Quaternion Frame => Wrist.rotation * frame;

        public SurfaceHandPose(Transform wrist, Transform fallback, bool left = false)
        {
            Wrist = wrist;
            var find = RigBones.HandJoints(wrist, left);
            var middle = find(2, 0);
            var index = find(1, 0);
            var pinky = find(4, 0);
            Vector3 fingers = middle != null ? middle.position - wrist.position : fallback.position - wrist.position;
            if (fingers.sqrMagnitude < .000001f) fingers = wrist.forward;
            Vector3 across = index != null && pinky != null ? index.position - pinky.position : wrist.right;
            palmHalfWidth = index != null && pinky != null ? across.magnitude * .35f : .019f;
            // Hacia donde mira la palma. Unity usa ejes zurdos: Cross(across, fingers), que en Blender da la palma, acá
            // da el dorso. Con el dorso la mano quedaba del otro lado del objeto y el brazo se retorcía para llegar.
            Vector3 normal = Vector3.Cross(fingers, across).normalized;
            if (left) normal = -normal;
            if (normal.sqrMagnitude < .000001f) normal = wrist.up;
            Vector3 palm = middle != null ? middle.position - fingers.normalized * .025f + normal * .015f : fallback.position;
            offset = Quaternion.Inverse(wrist.rotation) * (palm - wrist.position);
            frame = Quaternion.Inverse(wrist.rotation) * Quaternion.LookRotation(fingers, normal);
        }

        public Quaternion Rotation(Vector3 outward)
            => Quaternion.LookRotation(Vector3.up, -outward) * Quaternion.Inverse(frame);
        public Quaternion HoldingRotation(Vector3 forward)
            => Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Inverse(frame);
        public Quaternion GraspRotation(Vector3 forward)
            => Quaternion.LookRotation(forward, Vector3.down) * Quaternion.Inverse(frame);
        public Quaternion ObjectRotation(Vector3 fingers, Vector3 normal)
            => Quaternion.LookRotation(fingers, normal) * Quaternion.Inverse(frame);
        public Vector3 WristTarget(Vector3 point, Quaternion rotation) => point - rotation * offset;
        // Dónde queda la palma con la muñeca en ese punto y ese giro (lo inverso de WristTarget).
        public Vector3 PalmAt(Vector3 wrist, Quaternion rotation) => wrist + rotation * offset;

        public Quaternion LimitBend(Quaternion rotation, Vector3 forearm, float degrees)
        {
            Vector3 fingers = rotation * frame * Vector3.forward;
            float dot = Mathf.Clamp(Vector3.Dot(forearm, fingers), -1f, 1f);
            float angle = (float)(System.Math.Acos(dot) * (180.0 / System.Math.PI));
            if (angle <= degrees) return rotation;
            Vector3 limited = Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(forearm, fingers), degrees / angle) * forearm;
            return Quaternion.FromToRotation(fingers, limited) * rotation;
        }

        internal bool ClearsProduct(Vector3 origin, Quaternion rotation, Bounds[] parts, string package = null)
        {
            if (parts == null || parts.Length == 0) return false;
            Quaternion inverse = Quaternion.Inverse(rotation);
            Quaternion palm = Frame;
            Vector3 forward = palm * Vector3.forward;
            Vector3 across = palm * Vector3.right * palmHalfWidth;
            Vector3 heel = Wrist.position + forward * .016f;
            Vector3 knuckles = Position + forward * .019f - palm * Vector3.up * .013f;
            Vector3 line = inverse * (knuckles - heel);
            for (int lane = -1; lane <= 1; lane++)
            {
                Vector3 start = inverse * (heel + across * lane - origin);
                if (CommerceFingerPose.IsCup(package))
                {
                    if (CommerceFingerPose.SegmentCrossesCup(start, line, .006f)) return false;
                    continue;
                }
                foreach (var part in parts)
                    if (CommerceFingerPose.SegmentCrossesBox(start, line, part.min, part.max, .006f)) return false;
            }
            return true;
        }
    }
}
