using UnityEngine;

namespace Alarma.AI.CityLife
{
    // Apoyo izquierdo independiente: no escribe la columna ni modifica el alcance de puertas.
    [DefaultExecutionOrder(120)]
    public sealed class CommerceSupportHand : MonoBehaviour
    {
        private Transform upper, lower, wrist;
        private SurfaceHandPose palm;
        private CommerceFingerPose fingers;
        private Vector3 target, direction, normal, velocity, smoothed;
        private Quaternion upperPose, lowerPose, wristPose;
        private float until, weight, curl, doorUntil;
        private float surfaceError = float.PositiveInfinity;
        private int surfaceFrame;
        private bool adjusted, tracking;
        private bool limitGripBend;
        private bool surfaceGrip;
        private float thumbSpread;
        private float[] angles;
        private string package;
        private Bounds[] productParts;
        private Vector3 packageBase;
        private Quaternion packageOrientation;
        private Vector3? packageOffset;
        private Transform packageGrip;
        private Transform movingGrip;
        private Transform movingSurface;
        private Vector3 movingGripOffset;
        public bool Touches(Vector3 point, float tolerance = .025f)
            => palm != null && weight > .9f && Vector3.Distance(palm.Position, point) <= tolerance;

        internal bool MatchesProductGrip(Vector3 forward, Vector3 outward, Vector3 origin, Quaternion frame, Bounds[] parts,
            bool requireSupport = false)
            => palm != null && parts != null && Quaternion.Angle(palm.Frame, Quaternion.LookRotation(forward, outward)) <= 32f
                && palm.ClearsProduct(origin, frame, parts) && fingers.ClearsTool(origin, frame, parts)
                && (!requireSupport || fingers.CanSupportCloth(origin, frame, parts));
        // Cuánto le falta al brazo izquierdo para llegar (0 si llega) y con qué peso está actuando; datos de diagnóstico.
        public float Shortfall { get; private set; }
        public float Weight => weight;
        public bool HasSurfaceContact => movingSurface != null && Time.frameCount - surfaceFrame <= 1 && surfaceError <= .008f;

        internal void SetPackageFrame(string id, Vector3 origin, Quaternion orientation, Bounds[] parts,
            Vector3? offset, Transform grip, bool verifyGrip = false, bool fitToSurface = false, float surfaceThumbSpread = 0f)
        {
            package = id;
            packageBase = origin;
            packageOrientation = orientation;
            productParts = parts;
            packageOffset = offset;
            packageGrip = grip;
            limitGripBend = verifyGrip;
            surfaceGrip = fitToSurface;
            thumbSpread = surfaceThumbSpread;
        }

        public void Follow(Vector3 point, Vector3 forward, Vector3 outward, float fingerCurl, float[] fingerAngles = null,
            Transform accompanyingGrip = null, Vector3 gripOffset = default)
        {
            angles = fingerAngles;
            if (Time.time < doorUntil) return;
            if (!EnsureRig()) return;
            if (!tracking) { smoothed = palm.Position; velocity = Vector3.zero; tracking = true; }
            movingGrip = accompanyingGrip;
            movingGripOffset = gripOffset;
            target = point; direction = forward; normal = outward; curl = fingerCurl; until = Time.time + .08f;
        }

        private bool EnsureRig()
        {
            if (palm != null) return true;
            upper = RigBones.Find(transform, HumanBodyBones.LeftUpperArm);
            lower = RigBones.Find(transform, HumanBodyBones.LeftLowerArm);
            wrist = RigBones.Find(transform, HumanBodyBones.LeftHand);
            if (upper == null || lower == null || wrist == null) return false;
            palm = new SurfaceHandPose(wrist, wrist, true);
            fingers = new CommerceFingerPose(wrist, true);
            return true;
        }

        public bool TryGetShoulder(out Vector3 position)
        {
            bool ready = EnsureRig();
            position = ready ? upper.position : transform.position;
            return ready;
        }

        public bool CanReachSurface(Transform point)
        {
            if (!EnsureRig()) return false;
            var rotation = palm.Rotation(point.forward);
            float armLength = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, wrist.position);
            return Vector3.Distance(upper.position, palm.WristTarget(point.position, rotation)) <= armLength + .015f;
        }

        public void ReachSurface(Transform point, bool quickContact = false)
        {
            doorUntil = 0f;
            SetPackageFrame(null, default, default, null, null, null);
            Follow(point.position, Vector3.up, -point.forward, 0f);
            movingSurface = quickContact ? point : null;
            doorUntil = Time.time + .08f;
        }

        public void ReleaseSurface(Transform point)
        {
            if (movingSurface != point) return;
            movingSurface = null;
            surfaceError = float.PositiveInfinity;
            doorUntil = until = 0f;
        }

        internal void FollowAttached(Vector3 point, Vector3 forward, Vector3 outward, float fingerCurl, float[] fingerAngles)
        {
            if (Time.time < doorUntil || Time.deltaTime <= 0f) return;
            Follow(point, forward, outward, fingerCurl, fingerAngles);
            if (palm == null) return;
            // El producto ya se movió con la mano derecha en este cuadro.
            RestorePose();
            smoothed = point;
            velocity = Vector3.zero;
            weight = 1f;
            Solve(true);
        }

        private void Awake() => GetComponent<PedestrianReach>()?.RegisterSupportHand(this);
        private void Update() => RestorePose();
        internal void RestorePose()
        {
            fingers?.Restore();
            if (!adjusted) return;
            upper.localRotation = upperPose; lower.localRotation = lowerPose; wrist.localRotation = wristPose;
            adjusted = false;
        }
        private void OnDisable() { RestorePose(); weight = 0f; until = 0f; tracking = false; }

        private void LateUpdate()
        {
            if (palm == null || Time.deltaTime <= 0f) return;
            bool active = Time.time < until;
            bool onSurface = active && movingSurface != null;
            weight = Mathf.MoveTowards(weight, active ? 1f : 0f, Time.deltaTime / (onSurface ? .065f : .18f));
            if (weight <= 0f) { tracking = false; return; }
            // Con la caja asegurada, la mano izquierda sigue la derecha del mismo cuadro.
            smoothed = onSurface ? movingSurface.position : active && movingGrip != null ? movingGrip.position + movingGripOffset
                : Vector3.SmoothDamp(smoothed, target, ref velocity, .10f, 1.2f, Time.deltaTime);
            Solve(active);
            if (!onSurface) return;
            surfaceFrame = Time.frameCount;
            surfaceError = weight > .9f ? Vector3.Distance(palm.Position, smoothed) : float.PositiveInfinity;
        }

        private void Solve(bool active)
        {
            upperPose = upper.localRotation; lowerPose = lower.localRotation; wristPose = wrist.localRotation; adjusted = true;
            Quaternion rotation = palm.ObjectRotation(direction, normal);
            Quaternion before = wrist.rotation;
            SolvePosition(palm.WristTarget(smoothed, rotation));
            if (active && limitGripBend)
            {
                rotation = palm.LimitBend(rotation, (wrist.position - lower.position).normalized, 56f);
                upper.localRotation = upperPose;
                lower.localRotation = lowerPose;
                SolvePosition(palm.WristTarget(smoothed, rotation));
            }
            wrist.rotation = Quaternion.Slerp(before, rotation, weight);
            Vector3 origin = packageOffset.HasValue && packageGrip != null
                ? packageGrip.position + packageOffset.Value : packageBase;
            fingers.Apply(weight, active ? curl : 0f, active ? angles : null,
                active ? package : null, origin, packageOrientation, active ? productParts : null,
                surfaceGrip: active && surfaceGrip, surfaceThumbSpread: thumbSpread);
        }

        private void SolvePosition(Vector3 point)
        {
            Vector3 first = lower.position - upper.position, reach = point - upper.position;
            float a = first.magnitude, b = Vector3.Distance(lower.position, wrist.position);
            if (a < .001f || b < .001f || reach.sqrMagnitude < .000001f) return;
            Vector3 axis = reach.normalized;
            Shortfall = Mathf.Max(0f, reach.magnitude - (a + b));
            float distance = Mathf.Clamp(reach.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            // Codo izquierdo abajo, algo afuera y atrás (igual criterio que el brazo derecho en PedestrianReach).
            Vector3 bend = Vector3.ProjectOnPlane(Vector3.down - transform.right * .45f - transform.forward * .25f, axis);
            if (bend.sqrMagnitude < .0001f) bend = Vector3.ProjectOnPlane(Vector3.down - transform.right * .45f, axis);
            Vector3 elbow = upper.position + axis * along + bend.normalized * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            upper.rotation = Quaternion.Slerp(upper.rotation, Quaternion.FromToRotation(first, elbow - upper.position) * upper.rotation, weight);
            lower.rotation = Quaternion.Slerp(lower.rotation, Quaternion.FromToRotation(wrist.position - lower.position, point - lower.position) * lower.rotation, weight);
        }
    }
}
