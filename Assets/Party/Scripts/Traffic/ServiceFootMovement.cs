using Alarma.AI.CityLife;
using UnityEngine;

namespace Alarma.Traffic
{
    internal sealed class ServiceFootMovement
    {
        private const int Obstacles = ~(1 << 31);
        private const int Ground = ~((1 << 28) | (1 << 29) | (1 << 30) | (1 << 31));
        private const float MaxStepHeight = .19f;
        private const float TurnRate = 300f, PivotAngle = 55f;
        private readonly float radius, upper;
        private readonly Transform body;
        private readonly Animator animator;
        private readonly PedestrianPresentation presentation;
        private readonly Collider[] nearby = new Collider[12];
        private readonly RaycastHit[] swept = new RaycastHit[12];
        private float speed;

        internal ServiceFootMovement(GameObject actor, Animator animator)
        {
            body = actor.transform;
            this.animator = animator;
            presentation = actor.GetComponent<PedestrianPresentation>();
            var capsule = actor.GetComponent<CapsuleCollider>();
            radius = capsule != null ? capsule.radius : .23f;
            upper = capsule != null ? capsule.height - radius : 1.47f;
        }

        internal bool CanAnimate => animator != null && animator.isActiveAndEnabled
            && animator.runtimeAnimatorController != null && animator.isInitialized;

        internal void Face(Vector3 point, float dt, float yaw = 0f)
        {
            Vector3 heading = point - body.position;
            heading.y = 0f;
            if (heading.sqrMagnitude > .001f)
                body.rotation = Quaternion.RotateTowards(body.rotation,
                    Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.LookRotation(heading), 360f * dt);
        }

        internal void ResetWalking()
        {
            speed = 0f;
            if (presentation != null) presentation.ResetView();
            Animate(0f);
        }

        internal bool Walk(Vector3 target, float dt, bool stopAtTarget = true, float walkSpeed = 1.4f)
        {
            Vector3 start = body.position;
            Vector3 direction = target - start;
            direction.y = 0f;
            float distance = direction.magnitude;
            if (distance < .08f)
            {
                if (stopAtTarget) { speed = 0f; Animate(0f); }
                return true;
            }
            if (dt <= 0f) return false;
            var targetHeading = Quaternion.LookRotation(direction);
            if (Quaternion.Angle(body.rotation, targetHeading) > PivotAngle)
            {
                speed = 0f;
                body.rotation = Quaternion.RotateTowards(body.rotation, targetHeading, TurnRate * dt);
                Animate(0f, turning: true);
                return false;
            }
            float targetSpeed = stopAtTarget ? Mathf.Clamp(distance * 3f, .22f, walkSpeed) : walkSpeed;
            speed = Mathf.MoveTowards(speed, targetSpeed, 4.8f * dt);
            Vector3 step = Vector3.ClampMagnitude(direction, speed * Mathf.Min(dt, .1f));
            if (!TryStep(start, step) && !TryStep(start, Quaternion.AngleAxis(42f, Vector3.up) * step)
                && !TryStep(start, Quaternion.AngleAxis(-42f, Vector3.up) * step)) { speed = 0f; Animate(0f); return false; }
            Vector3 movement = Vector3.ProjectOnPlane(body.position - start, Vector3.up);
            Vector3 heading = WalkHeading(movement, direction);
            body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(heading), TurnRate * dt);
            Animate(movement.magnitude / dt);
            return false;
        }

        // El rumbo no depende de cuántos centímetros se avanzaron en este fotograma.
        private static Vector3 WalkHeading(Vector3 movement, Vector3 fallback)
            => movement.sqrMagnitude > .00000001f ? movement.normalized : fallback.normalized;

        private void Animate(float speed, bool turning = false)
        {
            if (presentation != null && (CanAnimate || presentation.UsesNativeWalk))
                presentation.WalkOnly(speed, turning);
        }

        internal bool CanWalkDirect(Vector3 from, Vector3 to)
        {
            if (!FindFloor(from, out var previous)) return false;
            Vector3 direction = to - from;
            direction.y = 0f;
            int steps = Mathf.Max(1, Mathf.CeilToInt(direction.magnitude / .25f));
            for (int i = 1; i <= steps; i++)
            {
                Vector3 sample = from + direction * (i / (float)steps);
                sample.y = previous.y;
                if (!FindFloor(sample, out var feet) || !StepIsClear(previous, ref feet)) return false;
                previous = feet;
            }
            return true;
        }

        private bool TryStep(Vector3 from, Vector3 step)
        {
            if (!FindFloor(from + step, out Vector3 to) || !StepIsClear(from, ref to)) return false;
            body.position = to;
            return true;
        }

        private bool StepIsClear(Vector3 from, ref Vector3 to)
        {
            if (Mathf.Abs(to.y - from.y) > MaxStepHeight) return false;
            Vector3 step = Vector3.ProjectOnPlane(to - from, Vector3.up);
            Vector3 raisedFrom = from;
            raisedFrom.y = Mathf.Max(from.y, to.y);
            if (Free(to) && (step.sqrMagnitude < .000001f || ClearSweep(raisedFrom, step))) return true;
            if (step.sqrMagnitude < .000001f) return false;

            // La cápsula alcanza el borde de un bordillo antes que el centro de los pies.
            Vector3 contactEdge = step.normalized * (radius * .97f);
            if (FindFloor(to + contactEdge, out var leading) && TryStepOnSupport(from, step, leading.y, ref to)) return true;
            return FindFloor(to - contactEdge, out var trailing) && trailing.y <= from.y + .01f
                && TryStepOnSupport(from, step, trailing.y, ref to);
        }

        private bool TryStepOnSupport(Vector3 from, Vector3 step, float supportHeight, ref Vector3 to)
        {
            if (supportHeight <= to.y + .005f || Mathf.Abs(supportHeight - from.y) > MaxStepHeight) return false;
            Vector3 raisedFrom = new Vector3(from.x, Mathf.Max(from.y, supportHeight), from.z);
            Vector3 raisedTo = new Vector3(to.x, supportHeight, to.z);
            if (!Free(raisedFrom) || !Free(raisedTo) || !ClearSweep(raisedFrom, step)) return false;
            Vector3 lift = raisedFrom - from;
            if (lift.sqrMagnitude > .000001f && !ClearSweep(from, lift)) return false;
            to = raisedTo;
            return true;
        }

        private bool ClearSweep(Vector3 feet, Vector3 step)
        {
            int count = Physics.CapsuleCastNonAlloc(feet + Vector3.up * radius, feet + Vector3.up * upper, radius,
                step.normalized, swept, step.magnitude, Obstacles, QueryTriggerInteraction.Ignore);
            if (count == swept.Length) return false;
            for (int i = 0; i < count; i++)
                if (!swept[i].collider.transform.IsChildOf(body)) return false;
            return true;
        }

        internal static bool FindFloor(Vector3 point, out Vector3 feet)
        {
            feet = point;
            if (!Physics.Raycast(point + Vector3.up * .42f, Vector3.down, out var floor, 1f, Ground, QueryTriggerInteraction.Ignore)
                || floor.normal.y < .7f) return false;
            feet.y = floor.point.y + .04f;
            return true;
        }

        internal bool Free(Vector3 feet)
        {
            int count = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * radius, feet + Vector3.up * upper,
                radius, nearby, Obstacles, QueryTriggerInteraction.Ignore);
            if (count == nearby.Length) return false;
            for (int i = 0; i < count; i++)
                if (!nearby[i].transform.IsChildOf(body)) return false;
            return true;
        }
    }
}
