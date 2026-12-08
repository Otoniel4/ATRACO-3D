using System;
using System.Linq;
using Alarma.AI.CityLife;
using UnityEngine;

namespace Alarma.City.Playtest
{
    [DefaultExecutionOrder(-80)]
    public sealed class ReviewDoorInteraction : MonoBehaviour
    {
        private const float SearchRadius = 8f;
        private const float InputLeadSeconds = .20f;
        [SerializeField] private ReviewInput input;
        [SerializeField] private Transform player;
        [SerializeField] private ShopDoor[] doors = Array.Empty<ShopDoor>();
        [SerializeField] private ReviewSlidingDoor[] shutters = Array.Empty<ReviewSlidingDoor>();
        [SerializeField, Tooltip("Si tiene un objeto enfocado, la E es para él y no para la puerta.")] private ReviewInteraction objects;
        private IPassageDoor[] passages;
        private ReviewPlayerMotor motor;
        private ReviewCharacterView view;
        private IPassageDoor gestureDoor;
        private PassageHandGesture hand;
        private Vector3 approachSide;
        private float pressedAt, gestureUntil;
        private bool openingIssued, crossed, touched;
        private float approachSpeed, thresholdSpeed, slowestAtThreshold;
        public Vector3? PromptWorldPosition { get; private set; }
        public bool PromptPressed { get; private set; }

        public void Configure(ReviewInput controls, Transform observer, ShopDoor[] hinged, ReviewSlidingDoor[] sliding)
        {
            input = controls;
            player = observer;
            doors = hinged;
            shutters = sliding;
        }

        public void YieldTo(ReviewInteraction interaction) => objects = interaction;

        private void Awake()
        {
            passages = doors.Where(door => door != null).Cast<IPassageDoor>()
                .Concat(shutters.Where(door => door != null)).ToArray();
            if (player == null) return;
            motor = player.GetComponent<ReviewPlayerMotor>();
            view = player.GetComponent<ReviewCharacterView>();
            hand = new PassageHandGesture(transform);
        }

        private void Update()
        {
            PromptWorldPosition = null;
            PromptPressed = false;
            if (motor == null || input == null || !motor.CanUseDoor)
            {
                EndGesture();
                return;
            }

            Vector3 position = player.position;
            Vector3 velocity = motor.DoorApproachVelocity;
            if (gestureDoor != null)
            {
                if (IsAvailable(gestureDoor) && Time.time <= gestureUntil)
                {
                    ContinueGesture(position, velocity);
                    return;
                }
                EndGesture();
            }

            if (motor.FaceView || objects != null && objects.Focus != null) return;
            var selected = FindDoor(position, velocity);
            if (selected == null) return;
            Vector3 outward = SideOf(selected, position);
            PromptWorldPosition = selected.Gateway.position + Vector3.up * PassageHandGesture.ReachHeight + outward * .09f;
            if (!input.InteractPressed) return;
            PromptPressed = true;
            BeginGesture(selected, outward);
        }

        private IPassageDoor FindDoor(Vector3 position, Vector3 velocity)
        {
            IPassageDoor closestDoor = null;
            float closest = SearchRadius * SearchRadius;
            foreach (var candidate in passages)
            {
                if (!IsAvailable(candidate) || !candidate.NeedsOpening) continue;
                Vector3 offset = position - candidate.Gateway.position;
                if (Mathf.Abs(offset.y) >= .65f) continue;
                offset.y = 0f;
                float distance = offset.sqrMagnitude;
                if (distance >= closest) continue;
                // Avisa antes al correr. La trayectoria no concede autorización de apertura.
                bool inRange = candidate.InReach(position) || PassageHandGesture.TryCrossing(offset, velocity,
                    candidate.PassageNormal, candidate.PassageHalfWidth, motor.BodyRadius,
                    candidate.ApproachSeconds + InputLeadSeconds, out _);
                if (!inRange || !PassageHandGesture.IsVisible(candidate, position)) continue;
                closestDoor = candidate;
                closest = distance;
            }
            return closestDoor;
        }

        private void BeginGesture(IPassageDoor door, Vector3 outward)
        {
            gestureDoor = door;
            approachSide = outward;
            pressedAt = Time.time;
            gestureUntil = pressedAt + door.ApproachSeconds + 1.05f;
            approachSpeed = thresholdSpeed = 0f;
            slowestAtThreshold = float.PositiveInfinity;
            openingIssued = crossed = touched = false;
            motor.DoorFacing = -outward;
        }

        private void ContinueGesture(Vector3 position, Vector3 velocity)
        {
            if (openingIssued)
            {
                gestureDoor.KeepClearFor(position);
                return;
            }
            Vector3 offset = position - gestureDoor.Gateway.position;
            offset.y = 0f;
            float elapsed = Time.time - pressedAt;
            float towardDoor = Vector3.Dot(velocity, -approachSide);
            bool needsClearance = towardDoor > .5f
                && Vector3.Dot(offset, approachSide) <= towardDoor * gestureDoor.ApproachSeconds;
            if (!PassageHandGesture.ReadyToOpen(touched, elapsed, needsClearance)) return;

            // El gesto ya empezó. Al correr abrimos con margen para que la cápsula pueda avanzar.
            if (gestureDoor is ShopDoor hinged && PassageHandGesture.TryCrossing(offset, velocity,
                gestureDoor.PassageNormal, gestureDoor.PassageHalfWidth, motor.BodyRadius, 2f, out float seconds))
                hinged.RequestPlayerPassage(position, gestureDoor.Gateway.position + offset + velocity * seconds,
                    velocity, motor.BodyRadius);
            else gestureDoor.RequestPassage(position);
            openingIssued = true;
        }

        private static bool IsAvailable(IPassageDoor door) => door is Behaviour component && component != null
            && component.isActiveAndEnabled && door.Gateway != null;

        private static Vector3 SideOf(IPassageDoor door, Vector3 position)
        {
            Vector3 normal = door.PassageNormal;
            return Vector3.Dot(position - door.Gateway.position, normal) < 0f ? -normal : normal;
        }

        private void LateUpdate()
        {
            if (gestureDoor == null) return;
            if (hand.HasContact) touched = true;
            if (!IsAvailable(gestureDoor) || Time.time > gestureUntil)
            {
                EndGesture();
                return;
            }
            Vector3 offset = player.position - gestureDoor.Gateway.position;
            float depth = Vector3.Dot(offset, approachSide);
            float advancing = Vector3.Dot(motor.DoorApproachVelocity, -approachSide);
            if (!crossed)
            {
                approachSpeed = Mathf.Max(approachSpeed, motor.Speed);
                if (advancing > .5f && Mathf.Abs(depth) <= .70f)
                    slowestAtThreshold = Mathf.Min(slowestAtThreshold, motor.Speed);
                if (depth <= 0f) { crossed = true; thresholdSpeed = motor.Speed; }
            }
            if (depth < -gestureDoor.PassageHalfWidth - .60f)
            {
                EndGesture();
                return;
            }

            if (motor.FaceView || advancing < -.35f
                || Vector3.Dot(player.forward, -approachSide) < .35f)
            {
                ReleaseHand();
                return;
            }
            hand.Follow(gestureDoor, view != null ? view.CurrentReach : null);
            motor.DoorHandBusy = hand.IsReaching;
        }

        private void ReleaseHand()
        {
            hand?.Release();
            if (motor != null) motor.DoorHandBusy = false;
        }

        private void EndGesture()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (gestureDoor is Behaviour door && door != null && gestureDoor.Gateway != null)
            {
                string passage = crossed ? $"umbral {thresholdSpeed:F2} m/s" : "sin cruzar el umbral";
                string speed = float.IsPositiveInfinity(slowestAtThreshold) ? "" : $"mínimo {slowestAtThreshold:F2} m/s | ";
                Debug.Log($"[Puertas] E | {door.name}/{gestureDoor.Gateway.name} | aproximación {approachSpeed:F2} m/s | "
                    + $"{(openingIssued ? "apertura solicitada" : "gesto cancelado")} | {passage} | {speed}"
                    + (touched ? "contacto de palma" : "sin contacto de palma"), door);
            }
#endif
            ReleaseHand();
            if (motor != null) motor.DoorFacing = Vector3.zero;
            gestureDoor = null;
            crossed = false;
            slowestAtThreshold = float.PositiveInfinity;
        }

        private void OnDisable() => EndGesture();
    }
}
