using UnityEngine;

namespace Alarma.AI.CityLife
{
    // Gesto sobre la locomoción: la palma sigue la cara de la hoja mientras esta se mueve.
    public sealed class PassageHandGesture
    {
        public const float ReachHeight = 1.13f;
        private const int SightMask = ~((1 << 29) | (1 << 30) | (1 << 31));
        private readonly Transform owner;
        private Transform rightTarget, leftTarget;
        private PedestrianReach right, visual;
        private CommerceSupportHand left, support;

        public PassageHandGesture(Transform owner) => this.owner = owner;

        public bool IsReaching => right != null || left != null;
        public bool HasContact => (right != null && right.HasContact && right.TryGetSolvedHand(rightTarget, out _, out _))
            || (left != null && left.HasSurfaceContact);

        public static bool ReadyToOpen(bool touched, float elapsed, bool needsClearance)
            => touched || elapsed >= (needsClearance ? .065f : .18f);

        public static bool TryCrossing(Vector3 offset, Vector3 velocity, Vector3 normal, float halfWidth,
            float radius, float leadTime, out float seconds)
        {
            float depth = Vector3.Dot(offset, normal);
            float speed = Vector3.Dot(velocity, normal);
            seconds = 0f;
            if (Mathf.Abs(speed) < .3f || depth * speed >= 0f) return false;
            seconds = -depth / speed;
            Vector3 tangent = Vector3.Cross(Vector3.up, normal);
            float lateral = Vector3.Dot(offset + velocity * seconds, tangent);
            return seconds <= leadTime && Mathf.Abs(lateral) <= Mathf.Max(.03f, halfWidth - radius);
        }

        public static bool IsVisible(IPassageDoor door, Vector3 from)
        {
            Vector3 height = Vector3.up * ReachHeight;
            return !Physics.Linecast(from + height, door.Gateway.position + height, out var hit, SightMask,
                QueryTriggerInteraction.Ignore) || door.OwnsLeaf(hit.collider);
        }

        public void Follow(IPassageDoor door, PedestrianReach arm)
        {
            if (arm != visual)
            {
                Release();
                visual = arm;
                support = arm != null ? arm.GetComponent<CommerceSupportHand>() : null;
            }
            if (arm == null) { Release(); return; }
            if (rightTarget == null) rightTarget = CreateTarget("Contacto de palma derecha");
            if (leftTarget == null && support != null) leftTarget = CreateTarget("Contacto de palma izquierda");

            if (left != null && TryLeft(door, anticipate: true)) return;
            bool prepared = TryPlace(door, arm.ShoulderPosition, rightTarget);
            if ((!prepared || !arm.CanReachSurface(rightTarget, .015f)) && TryLeft(door, anticipate: false)) return;
            if (!prepared) { Release(); return; }
            if (left != null) left.ReleaseSurface(leftTarget);
            left = null;
            right = arm;
            float distance = Vector3.Distance(arm.ShoulderPosition, rightTarget.position);
            float strength = Mathf.Lerp(.3f, 1f, Mathf.InverseLerp(2.3f, .70f, distance));
            right.ReachSurface(rightTarget, quickContact: true, strength: strength);
        }

        private bool TryLeft(IPassageDoor door, bool anticipate)
        {
            if (support == null || !support.TryGetShoulder(out var shoulder)
                || !TryPlace(door, shoulder, leftTarget) || (!anticipate && !support.CanReachSurface(leftTarget))) return false;
            if (right != null) right.Release(rightTarget);
            right = null;
            left = support;
            left.ReachSurface(leftTarget, quickContact: true);
            return true;
        }

        private static bool TryPlace(IPassageDoor door, Vector3 shoulder, Transform target)
        {
            if (!door.TryGetPassageContact(shoulder, out var point, out var normal) || normal.sqrMagnitude < .1f) return false;
            target.SetPositionAndRotation(point, Quaternion.LookRotation(normal));
            return true;
        }

        private Transform CreateTarget(string name)
        {
            var point = new GameObject(name).transform;
            point.SetParent(owner, false);
            return point;
        }

        public void Release()
        {
            if (right != null) right.Release(rightTarget);
            if (left != null) left.ReleaseSurface(leftTarget);
            right = null;
            left = null;
        }
    }
}
