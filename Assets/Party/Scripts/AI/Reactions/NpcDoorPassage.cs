using System;
using UnityEngine;
using Alarma.AI.CityLife;

namespace Alarma.AI.Reactions
{
    internal sealed class NpcDoorPassage
    {
        private const float ProbeInterval = .08f, LeadSeconds = .20f, LongestApproach = 1.65f;
        private const int World = ~((1 << 29) | (1 << 30) | (1 << 31));
        private static readonly Collider[] Nearby = new Collider[32];
        private readonly Transform actor;
        private readonly float radius;
        private readonly PassageHandGesture hand;
        private IPassageDoor door;
        private PedestrianReach reach;
        private bool resolvedRig, requested;
        private float nextProbe, started, expires;
        private Vector3 outward;

        public NpcDoorPassage(Transform actor, float radius)
        {
            this.actor = actor;
            this.radius = radius;
            hand = new PassageHandGesture(actor);
        }

        public bool Active => door != null;
        public bool TimedOut { get; private set; }
        public Vector3 Direction => -outward;

        public void Prepare(Vector3 velocity, float pathLength)
        {
            TimedOut = false;
            Vector3 position = actor.position;
            if (door == null)
            {
                if (Time.time < nextProbe) return;
                nextProbe = Time.time + ProbeInterval;
                door = FindAhead(position, velocity, pathLength);
                if (door == null) return;
                Vector3 normal = door.PassageNormal;
                outward = Vector3.Dot(position - door.Gateway.position, normal) >= 0f ? normal : -normal;
                started = Time.time;
                expires = started + door.ApproachSeconds + 1.05f;
            }

            if (door is not Behaviour component || !component || !component.isActiveAndEnabled
                || door.Gateway == null || Time.time > expires)
            {
                TimedOut = Time.time > expires;
                Cancel();
                nextProbe = Time.time + .25f;
                return;
            }
            Vector3 offset = position - door.Gateway.position;
            float depth = Vector3.Dot(offset, outward);
            float toward = Vector3.Dot(velocity, Direction);
            float lateral = Mathf.Abs(Vector3.Dot(offset, Vector3.Cross(Vector3.up, outward)));
            if (depth < -.65f || toward < .3f || (depth < .65f && lateral > door.PassageHalfWidth + radius))
            {
                Cancel();
                return;
            }
            if (requested)
            {
                door.KeepClearFor(position);
                return;
            }
            if (PassageHandGesture.ReadyToOpen(hand.HasContact, Time.time - started,
                toward > .5f && depth <= toward * door.ApproachSeconds))
            {
                door.RequestPassage(position);
                requested = true;
            }
        }

        private IPassageDoor FindAhead(Vector3 position, Vector3 velocity, float pathLength)
        {
            float speed = velocity.magnitude;
            if (speed < .3f) return null;
            float horizon = Mathf.Min(LongestApproach, pathLength / speed);
            Vector3 start = position + Vector3.up * PassageHandGesture.ReachHeight;
            int count = Physics.OverlapCapsuleNonAlloc(start, start + velocity * horizon, .55f, Nearby, World,
                QueryTriggerInteraction.Ignore);
            IPassageDoor closest = null;
            float first = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var candidate = PassageDoors.FromLeaf(Nearby[i]);
                Nearby[i] = null;
                if (candidate == null || candidate.Gateway == null || !candidate.NeedsOpening || candidate.PassageHalfWidth <= radius) continue;
                Vector3 offset = position - candidate.Gateway.position;
                if (Mathf.Abs(offset.y) >= .65f) continue;
                offset.y = 0f;
                if (!PassageHandGesture.TryCrossing(offset, velocity, candidate.PassageNormal, candidate.PassageHalfWidth,
                    radius, Mathf.Min(horizon, candidate.ApproachSeconds + LeadSeconds), out float arrival)
                    || arrival >= first || !PassageHandGesture.IsVisible(candidate, position)) continue;
                closest = candidate;
                first = arrival;
            }
            return closest;
        }

        public void Animate()
        {
            if (door is not Behaviour component || !component || !component.isActiveAndEnabled
                || Vector3.Dot(actor.forward, Direction) < .35f)
            {
                hand.Release();
                return;
            }
            if (!resolvedRig)
            {
                resolvedRig = true;
                var animator = actor.GetComponentInChildren<Animator>(true);
                if (animator != null)
                {
                    foreach (var marker in animator.GetComponentsInChildren<Transform>(true))
                    {
                        if (!marker.name.StartsWith("Grip_R6_", StringComparison.Ordinal)) continue;
                        reach = animator.GetComponent<PedestrianReach>() ?? animator.gameObject.AddComponent<PedestrianReach>();
                        reach.Configure(marker);
                        if (animator.GetComponent<CommerceSupportHand>() == null)
                            animator.gameObject.AddComponent<CommerceSupportHand>();
                        break;
                    }
                }
            }
            hand.Follow(door, reach);
        }

        public void Cancel()
        {
            hand.Release();
            door = null;
            requested = false;
        }
    }
}
