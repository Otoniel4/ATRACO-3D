using System;
using System.Linq;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    // La hoja gira sobre su bisagra y conserva la colisión durante todo el recorrido.
    [DefaultExecutionOrder(-120)]
    public sealed class ShopDoor : MonoBehaviour, IPassageDoor
    {
        private const float OpenAngle = 85f;
        private const float HoldSeconds = 1.1f;
        private const float ReachDistance = 1.6f;
        private const int ActorMask = (1 << 29) | (1 << 30);
        // La hoja solo se detiene ante estructura y muebles. Las personas no la frenan: con gente esperando a ambos
        // lados nadie podía abrir y se trababan entre sí.
        private const int SweepMask = ~((1 << 28) | (1 << 29) | (1 << 30) | (1 << 31));
        [SerializeField] private Transform left, right, threshold, handle;
        private Quaternion leftClosed, rightClosed;
        private BoxCollider leftBox, rightBox;
        private Transform leftFront, leftBack, rightFront, rightBack;
        private MeshFilter[] leftSurfaces, rightSurfaces;
        private float until, angle, angularVelocity, playerUntil;
        private float playerOpenAngle = OpenAngle, lastOpenAngle = OpenAngle;
        private float leftSign = -1f, rightSign = 1f;
        private bool previewSaved;
        private readonly Collider[] overlaps = new Collider[32];

        public bool HasCollision => left != null && left.GetComponent<Collider>() != null
            && (right == null || right.GetComponent<Collider>() != null);
        public Transform Gateway => threshold;
        public Vector3 PassageNormal => ClosedNormal(left, leftBox, leftClosed);
        public float PassageHalfWidth => OpeningWidth() * .5f;
        public float ApproachSeconds => .68f;
        public bool NeedsOpening => Time.time >= Mathf.Max(until, playerUntil)
            || angle < (Time.time < until ? OpenAngle : playerOpenAngle) - 2f;
        public Transform Handle => handle;
        public bool IsOpen => CanPass;
        public bool CanPass => angle >= (right == null ? 82f : 70f);
        // Hoja abierta del todo: recién ahí el camino de salida queda libre de la hoja (a 70° todavía lo roza).
        public bool FullyOpen => angle >= OpenAngle - 2f;
        public string BlockingObstacle { get; private set; } = "ninguno";

        public void Configure(Transform leftLeaf, Transform rightLeaf, Transform gateway)
        {
            left = leftLeaf;
            right = rightLeaf;
            threshold = gateway;
            RememberClosed();
            PrepareContacts();
        }

        public bool InReach(Vector3 position) => threshold != null
            && Mathf.Abs(position.y - threshold.position.y) < .65f
            && Flat(position - threshold.position).sqrMagnitude < ReachDistance * ReachDistance;

        public void Push() => until = Time.time + HoldSeconds;

        public void HoldForCrossing(Vector3 actor)
        {
            if (CanPass && InReach(actor)) Push();
        }

        public void PushFrom(Vector3 actor)
        {
            if (!InReach(actor)) return;
            OpenAwayFrom(actor);
        }

        public void RequestPassage(Vector3 actor)
        {
            RequestPlayerPassage(actor, Vector3.zero, Vector3.zero, 0f);
        }

        public void RequestPlayerPassage(Vector3 actor, Vector3 crossing, Vector3 velocity, float bodyRadius)
        {
            ChooseOpeningSide(actor);
            float requestedAngle = OpenAngle;
            if (right != null && TryCenteredOpening(crossing, velocity, bodyRadius, out float clearanceAngle))
                requestedAngle = clearanceAngle;
            playerOpenAngle = Mathf.Max(angle, Mathf.Max(requestedAngle, Time.time < playerUntil ? playerOpenAngle : 0f));
            playerUntil = Time.time + HoldSeconds;
        }

        public void KeepClearFor(Vector3 actor)
        {
            if (Time.time < playerUntil && InReach(actor)
                && Mathf.Abs(Vector3.Dot(actor - threshold.position, PassageNormal)) < .68f)
                playerUntil = Time.time + HoldSeconds;
        }

        public bool OwnsLeaf(Collider collider) => collider != null
            && (left != null && collider.transform.IsChildOf(left) || right != null && collider.transform.IsChildOf(right));

        private void OpenAwayFrom(Vector3 actor)
        {
            ChooseOpeningSide(actor);
            Push();
        }

        private void ChooseOpeningSide(Vector3 actor)
        {
            if (angle < 1f && Time.time >= Mathf.Max(until, playerUntil))
            {
                leftSign = OpeningSign(left, leftBox, leftClosed, actor);
                rightSign = OpeningSign(right, rightBox, rightClosed, actor);
            }
        }

        private bool TryCenteredOpening(Vector3 crossing, Vector3 velocity, float bodyRadius, out float clearanceAngle)
        {
            clearanceAngle = OpenAngle;
            Vector3 normal = PassageNormal;
            Vector3 tangent = Vector3.Cross(Vector3.up, normal);
            float forward = Mathf.Abs(Vector3.Dot(velocity, normal));
            float sideways = Mathf.Abs(Vector3.Dot(velocity, tangent));
            float lateral = Mathf.Abs(Vector3.Dot(crossing - threshold.position, tangent));
            if (forward < .5f || sideways > forward * .12f || lateral > .16f) return false;
            float width = PassageHalfWidth;
            // Reserva el ancho del cuerpo durante el arco completo, también si el avance es un poco diagonal.
            float halfGap = bodyRadius + .10f + lateral + width * sideways / forward;
            if (halfGap >= width) return false;
            clearanceAngle = Mathf.Min(OpenAngle, Mathf.Acos(1f - halfGap / width) * Mathf.Rad2Deg + 2f);
            return true;
        }

        public bool TryGetPassageContact(Vector3 shoulder, out Vector3 point, out Vector3 normal)
        {
            Vector3 palmHeight = shoulder - Vector3.up * .12f;
            bool hasLeft = TryGetLeafSurface(leftBox, leftFront, leftSurfaces, palmHeight, out point, out normal);
            bool hasRight = TryGetLeafSurface(rightBox, rightFront, rightSurfaces, palmHeight, out var other, out var otherNormal);
            if (hasRight && (!hasLeft || (other - palmHeight).sqrMagnitude < (point - palmHeight).sqrMagnitude))
            {
                point = other;
                normal = otherNormal;
            }
            return hasLeft || hasRight;
        }

        private static bool TryGetLeafSurface(BoxCollider box, Transform face, MeshFilter[] surfaces, Vector3 palmHeight,
            out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero;
            if (box == null || face == null || !box.enabled) return false;
            normal = Vector3.Dot(palmHeight - box.bounds.center, face.forward) >= 0f ? face.forward : -face.forward;
            float best = float.PositiveInfinity;
            foreach (var surface in surfaces)
            {
                if (surface == null) continue;
                var bounds = surface.sharedMesh.bounds;
                var frame = surface.transform;
                Vector3 localSide = frame.InverseTransformDirection(normal);
                Vector3 absolute = new Vector3(Mathf.Abs(localSide.x), Mathf.Abs(localSide.y), Mathf.Abs(localSide.z));
                int axis = absolute.x > absolute.y ? 0 : 1;
                if (absolute.z > absolute[axis]) axis = 2;
                Vector3 local = bounds.ClosestPoint(frame.InverseTransformPoint(palmHeight));
                local[axis] = localSide[axis] >= 0 ? bounds.max[axis] : bounds.min[axis];
                Vector3 candidate = frame.TransformPoint(local);
                float distance = (candidate - palmHeight).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                point = candidate;
            }
            return !float.IsPositiveInfinity(best);
        }

        // El punto de contacto es hijo de la hoja y se desplaza con ella.
        public bool TryGetPushContact(Vector3 actor, float actorRadius, out Transform contact, out Vector3 stand, out Vector3 towardDoor)
        {
            contact = null;
            stand = actor;
            towardDoor = Vector3.zero;
            if (!InReach(actor) || left == null) return false;
            if (leftFront == null) PrepareContacts();
            if (leftFront == null) return false;

            Vector3 normal = ClosedNormal(left, leftBox, leftClosed);
            bool front = Vector3.Dot(actor - threshold.position, normal) >= 0f;
            Vector3 outward = front ? normal : -normal;
            Vector3 tangent = Vector3.Cross(Vector3.up, outward).normalized;
            var leftPoint = front ? leftFront : leftBack;
            var rightPoint = front ? rightFront : rightBack;
            Vector3 shoulder = actor - tangent * .22f;
            contact = rightPoint != null && Flat(rightPoint.position - shoulder).sqrMagnitude < Flat(leftPoint.position - shoulder).sqrMagnitude
                ? rightPoint : leftPoint;
            float sideSpace = Mathf.Max(0f, OpeningWidth() * .5f - actorRadius - .08f);
            float lateral = Vector3.Dot(contact.position - threshold.position, tangent) + .22f;
            stand = threshold.position + outward * Mathf.Max(.40f, actorRadius + .13f)
                + tangent * Mathf.Clamp(lateral, -sideSpace, sideSpace);
            stand.y = actor.y;
            towardDoor = -outward;
            handle = contact;
            return true;
        }

        public void PreviewOpen(bool open)
        {
            if (!previewSaved) { RememberClosed(); previewSaved = true; }
            angle = open ? OpenAngle : 0;
            ApplyPose(angle);
        }

        private void Awake()
        {
            RememberClosed();
            PrepareContacts();
        }

        private void RememberClosed()
        {
            if (left != null) { leftClosed = left.localRotation; leftBox = left.GetComponent<BoxCollider>(); }
            if (right != null) { rightClosed = right.localRotation; rightBox = right.GetComponent<BoxCollider>(); }
        }

        private void PrepareContacts()
        {
            Physics.SyncTransforms();
            Vector3 normal = ClosedNormal(left, leftBox, leftClosed);
            CreateContacts(left, leftBox, "PushContact_L", normal, out leftFront, out leftBack);
            CreateContacts(right, rightBox, "PushContact_R", normal, out rightFront, out rightBack);
            leftSurfaces = ContactSurfaces(left);
            rightSurfaces = ContactSurfaces(right);
            handle = leftFront;
        }

        // La forma de colisión es continua, pero el portón tiene huecos y el cristal queda detrás del marco.
        private static MeshFilter[] ContactSurfaces(Transform leaf) => leaf == null ? Array.Empty<MeshFilter>()
            : leaf.GetComponentsInChildren<MeshFilter>(true).Where(filter => filter.sharedMesh != null
                && (!filter.name.StartsWith("Detail_", StringComparison.Ordinal)
                    || filter.name.Contains("PushPlate"))).ToArray();

        private void CreateContacts(Transform leaf, BoxCollider box, string marker, Vector3 normal, out Transform front, out Transform back)
        {
            front = back = null;
            if (leaf == null || box == null) return;
            Vector3 center = box.bounds.center;
            Vector3 p = right == null ? center : leaf.position + Flat(center - leaf.position) * 1.55f;
            p.y = threshold != null ? threshold.position.y + 1.15f : center.y;
            string bar = marker.Replace("PushContact_", "DoorBar_");
            foreach (var t in leaf.GetComponentsInChildren<Transform>(true))
                if (t.name == marker || t.name.StartsWith(marker + ".", StringComparison.Ordinal)
                    || t.name == bar || t.name.StartsWith(bar + ".", StringComparison.Ordinal))
                {
                    // Parte alta de la placa: permite apoyar la palma con los dedos hacia arriba.
                    // El antiguo centro bajo exigía extender el brazo más allá de su longitud real.
                    p = t.position + Vector3.up * .14f;
                    break;
                }
            // Cada cara conserva su ancla. Otro actor no puede desplazar la que ya está usando una mano.
            front = PlaceContact(leaf, "DoorPalmFront", box.ClosestPoint(p + normal * .17f), normal);
            back = PlaceContact(leaf, "DoorPalmBack", box.ClosestPoint(p - normal * .17f), -normal);
        }

        private static Transform PlaceContact(Transform leaf, string name, Vector3 point, Vector3 outward)
        {
            var contact = leaf.Find(name);
            if (contact == null)
            {
                contact = new GameObject(name).transform;
                contact.SetParent(leaf, false);
            }
            contact.position = point;
            contact.rotation = Quaternion.LookRotation(outward);
            return contact;
        }

        private void Update()
        {
            if (left == null || threshold == null) return;
            bool npcOpening = Time.time < until;
            bool playerOpening = Time.time < playerUntil;
            bool requested = npcOpening || playerOpening;
            if (!requested && angle <= .001f) return;
            Physics.SyncTransforms();
            bool hold = requested || (angle > 1f && ThresholdOccupied());
            if (requested) lastOpenAngle = npcOpening ? OpenAngle : Mathf.Max(angle, playerOpenAngle);
            float target = hold ? lastOpenAngle : 0f;
            float velocity = angularVelocity;
            float proposed = Mathf.SmoothDampAngle(angle, target, ref velocity,
                playerOpening ? .14f : hold ? .19f : .45f, playerOpening ? 235f : hold ? 160f : 90f, Time.deltaTime);
            if (Mathf.Abs(proposed - target) < .03f) proposed = target;
            float difference = Mathf.Abs(proposed - angle);
            if (difference < .001f) return;

            // Un grado por muestra cubre el arco de la hoja, incluidos los cambios de fotograma grandes.
            int samples = Mathf.CeilToInt(difference);
            BlockingObstacle = "ninguno";
            for (int i = 1; i <= samples; i++)
                if (!PoseClear(Mathf.Lerp(angle, proposed, (float)i / samples)))
                {
                    angularVelocity = 0;
                    if (!hold) until = Mathf.Max(until, Time.time + .25f);
                    return;
                }
            angle = proposed;
            angularVelocity = velocity;
            ApplyPose(angle);
        }

        public bool OnSameSide(Vector3 a, Vector3 b)
        {
            Vector3 normal = ClosedNormal(left, leftBox, leftClosed);
            Vector3 origin = threshold.position;
            return (Vector3.Dot(a - origin, normal) >= 0f) == (Vector3.Dot(b - origin, normal) >= 0f);
        }

        internal bool HasClearedThreshold(Vector3 feet, Vector3 outside)
        {
            if (threshold == null) return false;
            Vector3 normal = ClosedNormal(left, leftBox, leftClosed);
            Vector3 origin = threshold.position;
            float side = Vector3.Dot(outside - origin, normal) >= 0f ? 1f : -1f;
            // El cuerpo entero debe quedar fuera de la zona de cierre.
            return Vector3.Dot(feet - origin, normal) * side >= .65f;
        }

        private bool ThresholdOccupied()
        {
            Quaternion orientation = Quaternion.LookRotation(ClosedNormal(left, leftBox, leftClosed));
            int count = Physics.OverlapBoxNonAlloc(threshold.position + Vector3.up * .95f,
                new Vector3(OpeningWidth() * .5f + .15f, 1.0f, .62f), overlaps, orientation, ActorMask, QueryTriggerInteraction.Ignore);
            ClearOverlaps(count);
            return count > 0;
        }

        private bool PoseClear(float value) => LeafClear(left, leftBox, leftClosed, leftSign * value)
            && LeafClear(right, rightBox, rightClosed, rightSign * value);

        private bool LeafClear(Transform leaf, BoxCollider box, Quaternion closed, float angleValue)
        {
            if (leaf == null || box == null) return true;
            Quaternion local = Quaternion.AngleAxis(angleValue, ParentUp(leaf)) * closed;
            Quaternion world = leaf.parent != null ? leaf.parent.rotation * local : local;
            Vector3 scale = leaf.lossyScale;
            Vector3 center = leaf.position + world * Vector3.Scale(box.center, scale);
            Vector3 half = Vector3.Scale(box.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) * .5f;
            half = new Vector3(Mathf.Max(.008f, half.x - .012f), Mathf.Max(.008f, half.y - .012f), Mathf.Max(.008f, half.z - .012f));
            int count = Physics.OverlapBoxNonAlloc(center, half, overlaps, world, SweepMask, QueryTriggerInteraction.Ignore);
            bool clear = count < overlaps.Length;
            if (!clear) BlockingObstacle = "consulta de colisiones saturada";
            for (int i = 0; i < count; i++)
            {
                Collider c = overlaps[i];
                if (c != null && !c.transform.IsChildOf(left) && !(right != null && c.transform.IsChildOf(right)))
                {
                    clear = false;
                    BlockingObstacle = c.transform.name;
                }
            }
            ClearOverlaps(count);
            return clear;
        }

        private void ClearOverlaps(int count)
        {
            for (int i = 0; i < count; i++) overlaps[i] = null;
        }

        private void ApplyPose(float value)
        {
            if (left != null) left.localRotation = Quaternion.AngleAxis(leftSign * value, ParentUp(left)) * leftClosed;
            if (right != null) right.localRotation = Quaternion.AngleAxis(rightSign * value, ParentUp(right)) * rightClosed;
            Physics.SyncTransforms();
        }

        private float OpeningWidth() => right != null ? Flat(right.position - left.position).magnitude
            : leftBox != null ? Flat(leftBox.bounds.center - left.position).magnitude * 2f : 1.2f;

        private static float OpeningSign(Transform leaf, BoxCollider box, Quaternion closed, Vector3 actor)
        {
            if (leaf == null || box == null) return 1f;
            return Vector3.Dot(ClosedNormal(leaf, box, closed), actor - leaf.position) >= 0f ? -1f : 1f;
        }

        private static Vector3 ClosedNormal(Transform leaf, BoxCollider box, Quaternion closed)
        {
            if (leaf == null || box == null) return Vector3.forward;
            Quaternion parent = leaf.parent != null ? leaf.parent.rotation : Quaternion.identity;
            Vector3 radial = parent * closed * Vector3.Scale(box.center, leaf.lossyScale);
            Vector3 normal = Vector3.Cross(Vector3.up, Flat(radial)).normalized;
            return normal.sqrMagnitude > .1f ? normal : Vector3.forward;
        }

        private static Vector3 Flat(Vector3 value) { value.y = 0f; return value; }
        private static Vector3 ParentUp(Transform leaf) => leaf.parent != null
            ? leaf.parent.InverseTransformDirection(Vector3.up).normalized : Vector3.up;
    }
}
