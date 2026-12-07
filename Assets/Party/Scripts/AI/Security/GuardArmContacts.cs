using System;
using System.Collections.Generic;
using System.Linq;
using Alarma.AI.Pathing;
using Alarma.AI.Reactions;
using UnityEngine;

namespace Alarma.AI.Security
{
    // Volúmenes sólidos de la pose animada. La caída activa los cuerpos de NpcRagdoll.
    [DefaultExecutionOrder(250)]
    [DisallowMultipleComponent]
    public sealed class GuardArmContacts : MonoBehaviour, INpcMotionConstraint
    {
        private const int Solids = ~(1 << 31);
        private const float Step = .035f;
        private const float TorsoRadius = .108f;
        private static readonly int GuardParameter = Animator.StringToHash(GuardBody.Parameter);
        private static readonly float[] Clearances = { .04f, .08f, .13f, .19f };
        private static readonly Vector3[] Steps = { Vector3.back, Vector3.right, Vector3.left, Vector3.forward };
        [SerializeField] private Animator animator;
        [SerializeField] private CapsuleCollider standing;
        [SerializeField] private Transform torso;
        [SerializeField] private Vector3 torsoBase, torsoTop;
        [SerializeField] private Segment[] segments = Array.Empty<Segment>();
        [SerializeField] private Transform[] bones = Array.Empty<Transform>();
        [SerializeField] private Quaternion[] relaxed = Array.Empty<Quaternion>();
        [SerializeField] private bool native;
        private Quaternion[] accepted;
        private readonly Collider[] nearby = new Collider[32];
        private Vector3[] previousStarts, previousEnds;
        private bool hasAccepted;
        private bool volumesActive;
        private static int moveSync = -1, poseSync = -1;

        [Serializable]
        private struct Segment
        {
            public Transform Start, End;
            public CapsuleCollider Shape;
            public float Radius, Extension, SelfRadius;

            public Vector3 Tip => End.position + (End.position - Start.position).normalized * Extension;
        }

        public Collider[] Configure(Animator rig, CapsuleCollider capsule)
            => Configure(rig, capsule, null);

        public Collider[] Configure(Animator rig, CapsuleCollider capsule, Transform vestFront)
        {
            animator = rig;
            standing = capsule;
            native = rig.isHuman && vestFront != null;
            var hierarchy = rig.GetComponentsInChildren<Transform>(true);
            Transform Joint(string name) => hierarchy.FirstOrDefault(t => t.name == name)
                ?? throw new InvalidOperationException($"Falta {name} en el guardia {rig.name}.");
            // El guardia Humanoid no usa la cápsula de tronco: su choque brazo-cuerpo lo resuelve ArmBodyClearance con
            // el volumen medido del chaleco. La cápsula queda para el modelo antiguo sin esqueleto Humanoid.
            torso = native ? null : Joint("Torso");
            if (!native)
            {
                torsoBase = torso.InverseTransformPoint(transform.TransformPoint(new Vector3(0f, 1.12f, .033f)));
                torsoTop = torso.InverseTransformPoint(transform.TransformPoint(new Vector3(0f, 1.36f, .043f)));
            }

            var volumes = new List<Segment>(10);
            foreach (string side in new[] { ".L", ".R" })
            {
                if (native)
                {
                    bool left = side == ".L";
                    Transform Bone(HumanBodyBones a, HumanBodyBones b) => rig.GetBoneTransform(left ? a : b);
                    var upper = Bone(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm);
                    var forearm = Bone(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm);
                    var wrist = Bone(HumanBodyBones.LeftHand, HumanBodyBones.RightHand);
                    var palm = Bone(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal);
                    var distal = Bone(HumanBodyBones.LeftMiddleDistal, HumanBodyBones.RightMiddleDistal);
                    Add(upper, forearm, .065f, 0f, 0f);
                    Add(forearm, wrist, .046f, 0f, .026f);
                    Add(wrist, palm, .035f, 0f, .019f);
                    Add(palm, distal, .029f, .012f, .013f);
                }
                else
                {
                    Add(Joint("UpperArm" + side), Joint("LowerArm" + side), .111f, 0f, 0f);
                    Add(Joint("LowerArm" + side), Joint("Wrist" + side), .079f, 0f, .040f);
                    Add(Joint("Wrist" + side), Joint("Middle2" + side), .071f, .024f, .027f);
                    Add(Joint("Index4" + side), Joint("Pinky4" + side), .041f, 0f, .010f);
                    Add(Joint("Middle3" + side), Joint("Middle4" + side), .026f, .025f, .010f);
                }

                void Add(Transform from, Transform to, float radius, float extension, float selfRadius)
                {
                    if (!from || !to) throw new InvalidOperationException($"Faltan anclas de colisión de brazos en {rig.name}.");
                    var volume = new GameObject("Colisión " + from.name) { layer = gameObject.layer };
                    volume.transform.SetParent(transform, false);
                    var shape = volume.AddComponent<CapsuleCollider>();
                    shape.radius = radius;
                    shape.height = 2f * radius;
                    shape.enabled = false;
                    volumes.Add(new Segment { Start = from, End = to, Shape = shape,
                        Radius = radius, Extension = extension, SelfRadius = selfRadius });
                }
            }
            segments = volumes.ToArray();
            string[] prefixes = { "Shoulder", "UpperArm", "LowerArm", "Wrist", "Thumb", "Index", "Middle", "Ring", "Pinky" };
            bones = native ? volumes.SelectMany(segment => new[] { segment.Start, segment.End }).Distinct().ToArray()
              : hierarchy.Where(t => (t.name.EndsWith(".L", StringComparison.Ordinal) || t.name.EndsWith(".R", StringComparison.Ordinal))
                && prefixes.Any(prefix => t.name.StartsWith(prefix, StringComparison.Ordinal))).ToArray();
            relaxed = bones.Select(t => t.localRotation).ToArray();
            return segments.Select(segment => (Collider)segment.Shape).ToArray();
        }

        private bool Active => standing != null && standing.enabled && animator != null && (native || animator.isActiveAndEnabled);

        private void Awake()
        {
            accepted = (Quaternion[])relaxed.Clone();
            previousStarts = new Vector3[segments.Length];
            previousEnds = new Vector3[segments.Length];
        }

        private void OnDisable()
        {
            hasAccepted = false;
            volumesActive = false;
            foreach (var segment in segments) if (segment.Shape != null) segment.Shape.enabled = false;
        }

        public bool AllowsMotion(Vector3 position, Quaternion rotation)
        {
            if (!isActiveAndEnabled || !Active) return true;
            Sync(ref moveSync);
            Vector3 origin = transform.position;
            Quaternion orientation = transform.rotation;
            Quaternion inverse = Quaternion.Inverse(orientation);
            float travel = (position - origin).magnitude + Quaternion.Angle(orientation, rotation) * Mathf.Deg2Rad * .55f;
            int samples = Mathf.Max(1, Mathf.CeilToInt(travel / Step));
            for (int i = 1; i <= samples; i++)
            {
                float t = (float)i / samples;
                Vector3 at = Vector3.Lerp(origin, position, t);
                Quaternion turn = Quaternion.Slerp(orientation, rotation, t) * inverse;
                foreach (var segment in segments)
                    if (Touches(at + turn * (segment.Start.position - origin), at + turn * (segment.Tip - origin), segment.Radius))
                        return false;
                if ((position - origin).sqrMagnitude > .000001f
                    && Touches(at + Vector3.up * .42f, at + Vector3.up * 1.44f, standing.radius)) return false;
            }
            return true;
        }

        private void LateUpdate()
        {
            if (!Active)
            {
                if (volumesActive) OnDisable();
                return;
            }
            Sync(ref poseSync);
            bool clear = PoseClear(hasAccepted);
            if (!clear)
            {
                Apply(accepted);
                clear = PoseClear(false);
                if (!clear)
                {
                    Apply(relaxed);
                    clear = PoseClear(false) || FindClearance();
                    if (!clear) Apply(accepted);
                }
            }
            hasAccepted = clear;
            volumesActive = true;
            if (hasAccepted)
                for (int i = 0; i < bones.Length; i++) accepted[i] = bones[i].localRotation;
            for (int i = 0; i < segments.Length; i++)
            {
                var segment = segments[i];
                Vector3 start = segment.Start.position, end = segment.Tip;
                Vector3 axis = end - start;
                segment.Shape.transform.SetPositionAndRotation((start + end) * .5f, Quaternion.FromToRotation(Vector3.up, axis));
                segment.Shape.height = axis.magnitude + 2f * segment.Radius;
                segment.Shape.enabled = true;
                previousStarts[i] = start;
                previousEnds[i] = end;
            }
        }

        private bool PoseClear(bool sweep)
        {
            if (!TorsoClear()) return false;
            for (int i = 0; i < segments.Length; i++)
            {
                var segment = segments[i];
                Vector3 start = segment.Start.position, end = segment.Tip;
                if (Touches(start, end, segment.Radius)) return false;
                if (!sweep) continue;
                float travel = Mathf.Max(Vector3.Distance(previousStarts[i], start), Vector3.Distance(previousEnds[i], end));
                int samples = Mathf.CeilToInt(travel / Step);
                for (int sample = 1; sample < samples; sample++)
                {
                    float t = (float)sample / samples;
                    if (Touches(Vector3.Lerp(previousStarts[i], start, t), Vector3.Lerp(previousEnds[i], end, t), segment.Radius))
                        return false;
                }
            }
            return true;
        }

        // Protege la pose de vigilancia del modelo antiguo. El volumen interior sigue la columna del rig.
        private bool TorsoClear()
        {
            if (torso == null || animator.GetInteger(GuardParameter) != (int)GuardPose.Quieto) return true;
            Vector3 origin = torso.TransformPoint(torsoBase);
            Vector3 axis = torso.TransformPoint(torsoTop) - origin;
            float lengthSquared = axis.sqrMagnitude;
            if (lengthSquared < .000001f) return true;
            foreach (var segment in segments)
            {
                if (segment.SelfRadius <= 0f) continue;
                float radius = TorsoRadius + segment.SelfRadius;
                Vector3 start = segment.Start.position, end = segment.Tip;
                int count = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / Step));
                for (int i = 0; i <= count; i++)
                {
                    Vector3 point = Vector3.Lerp(start, end, (float)i / count);
                    Vector3 nearest = origin + axis * Mathf.Clamp01(Vector3.Dot(point - origin, axis) / lengthSquared);
                    if ((point - nearest).sqrMagnitude < radius * radius) return false;
                }
            }
            return true;
        }

        private bool Touches(Vector3 start, Vector3 end, float radius)
        {
            int count = Physics.OverlapCapsuleNonAlloc(start, end, radius, nearby, Solids, QueryTriggerInteraction.Ignore);
            if (count == nearby.Length) return true;
            for (int i = 0; i < count; i++)
                if (nearby[i] != null && nearby[i].transform != transform && !nearby[i].transform.IsChildOf(transform)) return true;
            return false;
        }

        // Resuelve invasiones externas con un ajuste corto en suelo libre.
        private bool FindClearance()
        {
            if (!TorsoClear()) return false;
            foreach (float length in Clearances)
                foreach (Vector3 local in Steps)
                {
                    Vector3 shift = transform.rotation * local * length;
                    Vector3 next = transform.position + shift;
                    const int Ground = ~((1 << 28) | (1 << 29) | (1 << 30) | (1 << 31));
                    if (!Physics.Raycast(next + Vector3.up * .25f, Vector3.down, out var floor, .5f, Ground, QueryTriggerInteraction.Ignore)
                        || floor.normal.y < .75f || Mathf.Abs(floor.point.y - next.y) > .08f || !GridPathfinder.Fits(floor.point))
                        continue;
                    next.y = floor.point.y;
                    if (Touches(next + Vector3.up * .42f, next + Vector3.up * 1.44f, standing.radius)) continue;
                    shift = next - transform.position;
                    if (segments.Any(segment => Touches(segment.Start.position + shift, segment.Tip + shift, segment.Radius)))
                        continue;
                    transform.position = next;
                    return true;
                }
            return false;
        }

        private void Apply(Quaternion[] pose)
        {
            for (int i = 0; i < bones.Length; i++) bones[i].localRotation = pose[i];
        }

        private static void Sync(ref int frame)
        {
            if (frame == Time.frameCount) return;
            Physics.SyncTransforms();
            frame = Time.frameCount;
        }
    }
}
