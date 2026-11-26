using System.Collections.Generic;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    // Cierra los dedos sobre lo que sujeta la mano: conserva la pose del Animator y la devuelve antes del fotograma
    // siguiente. Con una pose (HandPose.Angles) cada articulación va a su ángulo; sin pose usa un cierre parejo.
    internal sealed class CommerceFingerPose
    {
        private const int JointsPerFinger = 3;
        // Grados por segundo con que los dedos pasan de una pose a otra.
        private const float Speed = 320f;
        private static readonly string[] Names = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
        // slot = dedo × 3 + articulación: el lugar de su ángulo dentro de la pose.
        private readonly List<(Transform bone, Vector3 axis, Vector3 tip, Quaternion rest, float fallback, int slot)> joints
            = new List<(Transform, Vector3, Vector3, Quaternion, float, int)>();
        private readonly List<Quaternion> saved = new List<Quaternion>();
        private readonly List<float> current = new List<float>();
        private readonly Vector3 thumbLiftAxis;

        public CommerceFingerPose(Transform wrist, bool left = false)
        {
            var bones = wrist.GetComponentsInChildren<Transform>(true);
            Transform Find(string name) => System.Array.Find(bones, bone => bone.name == name + (left ? ".L" : ".R"));
            var middle = Find("Middle2"); var index = Find("Index2"); var pinky = Find("Pinky2");
            if (middle == null || index == null || pinky == null) return;
            // Hacia donde mira la palma. El orden del producto importa: con los operandos al revés apunta al dorso y los
            // dedos se cerraban hacia atrás.
            Vector3 normal = Vector3.Cross(middle.position - wrist.position, index.position - pinky.position).normalized;
            if (left) normal = -normal;
            var thumbBase = Find("Thumb1");
            if (thumbBase != null)
                thumbLiftAxis = thumbBase.InverseTransformDirection(Vector3.Cross(middle.position - wrist.position, normal).normalized);
            for (int finger = 0; finger < Names.Length; finger++)
            {
                bool thumb = finger == 0;
                // El pulgar se dobla desde su base (1 a 3); los demás desde el nudillo (2 a 4).
                int first = thumb ? 1 : 2;
                for (int joint = 0; joint < JointsPerFinger; joint++)
                {
                    var bone = Find(Names[finger] + (first + joint)); var next = Find(Names[finger] + (first + joint + 1));
                    if (bone == null) continue;
                    Vector3 direction = next != null ? next.position - bone.position : bone.position - bone.parent.position;
                    Vector3 inward = thumb ? middle.position - bone.position : normal;
                    // Sin pose: cierre parejo de las dos primeras articulaciones del dedo y de las dos últimas del pulgar.
                    float fallback = thumb ? (joint == 0 ? 0f : 16f) : (joint == 2 ? 0f : 22f);
                    joints.Add((bone, bone.InverseTransformDirection(Vector3.Cross(direction, inward).normalized),
                        bone.InverseTransformDirection(direction), bone.localRotation, fallback, finger * JointsPerFinger + joint));
                    current.Add(0f);
                }
            }
        }

        public void ApplyAuthored(float weight, HandPose pose, float closure)
        {
            saved.Clear();
            var angles = pose.Angles;
            foreach (var joint in joints)
            {
                Quaternion before = joint.bone.localRotation;
                saved.Add(before);
                Quaternion rotation = Quaternion.AngleAxis(angles[joint.slot] * closure, joint.axis);
                if (joint.slot == 0)
                    rotation = Quaternion.AngleAxis(pose.ThumbLift * closure, thumbLiftAxis) * rotation;
                joint.bone.localRotation = Quaternion.Slerp(before, joint.rest * rotation, weight);
            }
        }

        public bool TryGetIndexTip(out Vector3 tip)
        {
            foreach (var joint in joints)
            {
                if (joint.slot != 2 * JointsPerFinger - 1) continue;
                tip = joint.bone.position + joint.bone.rotation * joint.tip;
                return true;
            }
            tip = default;
            return false;
        }

        internal bool HitsSolid(System.Func<Vector3, Vector3, float, bool> overlaps)
        {
            foreach (var joint in joints)
                if (overlaps(joint.bone.position, joint.bone.position + joint.bone.rotation * joint.tip, .009f)) return true;
            return false;
        }

        public void Apply(float weight, float curl = 1f, float[] pose = null,
            string package = null, Vector3 surface = default, Quaternion orientation = default, Bounds[] productParts = null)
        {
            saved.Clear();
            bool paper = package == "Billete_Alarma";
            bool calibrated = package == "LataCola" || package == "Aceite" || package == "Cereal";
            bool ring = package == "Anillo";
            bool fit = paper || calibrated || ring || (productParts != null && productParts.Length > 0);
            Quaternion inverseFrame = fit ? Quaternion.Inverse(orientation) : Quaternion.identity;
            for (int i = 0; i < joints.Count; i++)
            {
                var joint = joints[i];
                float wanted = pose != null && joint.slot < pose.Length ? pose[joint.slot] : joint.fallback * curl;
                current[i] = Mathf.MoveTowards(current[i], wanted, Speed * Time.deltaTime);
                saved.Add(joint.bone.localRotation);
                Quaternion baseline = joint.bone.localRotation;
                if (fit) baseline = Quaternion.Slerp(baseline, joint.rest, weight);
                if (!fit)
                {
                    joint.bone.localRotation = baseline * Quaternion.AngleAxis(current[i] * weight, joint.axis);
                    continue;
                }
                // Recorre el cierre desde la pose abierta. Una falange puede cruzar el volumen aunque su punta quede fuera.
                float limit = Mathf.Max(0f, current[i] * weight);
                if (!calibrated)
                {
                    // Comprueba también las falanges hijas: girar el nudillo las mueve a todas.
                    joint.bone.localRotation = baseline;
                    float clear = 0f;
                    if (FingerCrossesObject(i, inverseFrame, surface, productParts, ring, paper))
                    {
                        for (float angle = -2f; angle >= -30f; angle -= 2f)
                        {
                            joint.bone.localRotation = baseline * Quaternion.AngleAxis(angle, joint.axis);
                            if (FingerCrossesObject(i, inverseFrame, surface, productParts, ring, paper)) continue;
                            clear = angle;
                            break;
                        }
                    }
                    else
                    {
                        for (float angle = System.Math.Min(2f, limit); angle > clear; angle = System.Math.Min(angle + 2f, limit))
                        {
                            joint.bone.localRotation = baseline * Quaternion.AngleAxis(angle, joint.axis);
                            if (FingerCrossesObject(i, inverseFrame, surface, productParts, ring, paper)) break;
                            clear = angle;
                        }
                    }
                    joint.bone.localRotation = baseline * Quaternion.AngleAxis(clear, joint.axis);
                    continue;
                }
                float safe = 0f;
                for (float angle = System.Math.Min(2f, limit); angle > safe; angle = System.Math.Min(angle + 2f, limit))
                {
                    joint.bone.localRotation = baseline * Quaternion.AngleAxis(angle, joint.axis);
                    Vector3 start = inverseFrame * (joint.bone.position - surface);
                    Vector3 segment = inverseFrame * (joint.bone.rotation * joint.tip);
                    bool blocked = false;
                    for (int sample = 0; sample <= 8; sample++)
                        if (InsidePackage(start + segment * (sample / 8f), package)) { blocked = true; break; }
                    if (blocked) break;
                    safe = angle;
                }
                joint.bone.localRotation = baseline * Quaternion.AngleAxis(safe, joint.axis);
            }
        }

        private bool FingerCrossesObject(int first, Quaternion inverseFrame, Vector3 origin, Bounds[] parts, bool ring, bool paper)
        {
            int finger = joints[first].slot / JointsPerFinger;
            for (int i = first; i < joints.Count && joints[i].slot / JointsPerFinger == finger; i++)
            {
                var joint = joints[i];
                Vector3 start = inverseFrame * (joint.bone.position - origin);
                Vector3 segment = inverseFrame * (joint.bone.rotation * joint.tip);
                if (paper)
                {
                    if (SegmentCrossesPaper(start, segment, parts != null && parts.Length > 0 ? parts[0] : (Bounds?)null)) return true;
                    continue;
                }
                if (ring && SegmentCrossesRing(start, segment)) return true;
                if (parts == null) continue;
                foreach (var part in parts)
                    if (SegmentCrossesBox(start, segment, part.min, part.max, .004f)) return true;
            }
            return false;
        }

        internal bool ClearsPaper(Vector3 origin, Quaternion orientation, Bounds bounds)
        {
            if (joints.Count == 0) return false;
            Quaternion inverseFrame = Quaternion.Inverse(orientation);
            foreach (var joint in joints)
            {
                Vector3 start = inverseFrame * (joint.bone.position - origin);
                Vector3 segment = inverseFrame * (joint.bone.rotation * joint.tip);
                if (SegmentCrossesPaper(start, segment, bounds)) return false;
            }
            return true;
        }

        internal bool ClearsTool(Vector3 origin, Quaternion orientation, Bounds[] parts)
        {
            if (joints.Count == 0) return false;
            Quaternion inverse = Quaternion.Inverse(orientation);
            foreach (var joint in joints)
            {
                Vector3 start = inverse * (joint.bone.position - origin);
                Vector3 segment = inverse * (joint.bone.rotation * joint.tip);
                foreach (var part in parts)
                    if (SegmentCrossesBox(start, segment, part.min, part.max, 0f)) return false;
            }
            return true;
        }

        // Aro de radio 9 mm, banda de 2 mm y margen de piel de 3 mm. El hueco queda libre.
        internal static bool SegmentCrossesRing(Vector3 start, Vector3 segment)
        {
            for (int i = 0; i <= 16; i++)
            {
                Vector3 point = start + segment * (i / 16f);
                float radius = Mathf.Sqrt(point.x * point.x + point.z * point.z) - .009f;
                float height = point.y - .002f;
                if (radius * radius + height * height <= .005f * .005f) return true;
            }
            return false;
        }

        // Intervalo común del segmento dentro de la lámina, con 7 mm de margen para la piel.
        internal static bool SegmentCrossesPaper(Vector3 start, Vector3 segment, Bounds? bounds = null)
            => SegmentCrossesBox(start, segment, bounds?.min ?? new Vector3(-.08f, 0f, -.0375f),
                bounds?.max ?? new Vector3(.08f, .0012f, .0375f), .007f);

        internal static bool SegmentCrossesBox(Vector3 start, Vector3 segment, Vector3 min, Vector3 max, float skin)
        {
            float entry = 0f, exit = 1f;
            return ClipAxis(start.x, segment.x, min.x - skin, max.x + skin, ref entry, ref exit)
                && ClipAxis(start.y, segment.y, min.y - skin, max.y + skin, ref entry, ref exit)
                && ClipAxis(start.z, segment.z, min.z - skin, max.z + skin, ref entry, ref exit);
        }

        private static bool ClipAxis(float start, float delta, float min, float max, ref float entry, ref float exit)
        {
            if (Mathf.Abs(delta) < .000001f) return start >= min && start <= max;
            float first = (min - start) / delta, last = (max - start) / delta;
            entry = Mathf.Max(entry, System.Math.Min(first, last));
            exit = System.Math.Min(exit, Mathf.Max(first, last));
            return entry <= exit;
        }

        private static bool InsidePackage(Vector3 point, string package)
        {
            float skin = package == "LataCola" ? .008f : .006f;
            if (package == "Cereal")
                return Mathf.Abs(point.x) < .0525f + skin && Mathf.Abs(point.z) < .0275f + skin
                    && point.y > -skin && point.y < .23f + skin;
            float radius = package == "LataCola" ? .032f : .035f;
            float height = package == "LataCola" ? .125f : .287f;
            if (package == "Aceite" && point.y > .19f)
                radius = point.y < .225f ? .035f - (.035f - .016f) * ((point.y - .19f) / .035f) : .019f;
            return point.y > -skin && point.y < height + skin && point.x * point.x + point.z * point.z < (radius + skin) * (radius + skin);
        }

        public void Restore()
        {
            for (int i = 0; i < saved.Count; i++) joints[i].bone.localRotation = saved[i];
            saved.Clear();
        }
    }
}
