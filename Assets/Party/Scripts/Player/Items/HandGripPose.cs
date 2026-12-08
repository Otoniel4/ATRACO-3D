using System;
using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Player.Items
{
    // Calibra la orientación anatómica de la mano y flexiona sus articulaciones, sin deformar la malla.
    public sealed class HandGripPose
    {
        private readonly Transform wrist;
        private readonly Quaternion localFrame;
        private readonly List<Joint> joints = new List<Joint>();
        private readonly List<(Transform bone, Quaternion rotation)> saved = new List<(Transform, Quaternion)>();
        private readonly Quaternion[] fingerBases;
        private readonly bool right;
        private static readonly string[] Phalanges = { "Proximal", "Intermediate", "Distal" };
        private static readonly float[] RocketboxSupportFlex = { .78f, .72f, .72f, .60f, .45f };
        public Transform Palm { get; }
        public bool IsHumanoid { get; }
        internal bool UsesRocketboxRig { get; }
        private struct Joint
        {
            public Transform Bone;
            public Vector3 Axis;
            public Vector3 SideAxis;
            public Quaternion Rest;
            public Vector3 Tip;
            public float Degrees;
            public int Digit;
        }

        public HandGripPose(Transform palm, bool rightHand)
        {
            right = rightHand;
            wrist = palm.parent;
            var animator = wrist.GetComponentInParent<Animator>();
            bool humanoid = animator != null && animator.avatar != null && animator.avatar.isValid && animator.isHuman;
            IsHumanoid = humanoid;
            UsesRocketboxRig = humanoid && wrist.name.StartsWith("Bip01", StringComparison.Ordinal);
            string suffix = right ? ".R" : ".L";
            var descendants = wrist.GetComponentsInChildren<Transform>(true);
            Transform Find(string finger, int joint)
            {
                if (humanoid && joint < Phalanges.Length)
                {
                    string name = (right ? "Right" : "Left") + (finger == "Pinky" ? "Little" : finger) + Phalanges[joint];
                    if (Enum.TryParse(name, out HumanBodyBones bone) && animator.GetBoneTransform(bone) is Transform mapped)
                        return mapped;
                }
                string legacy = finger + (joint + (finger == "Thumb" ? 1 : 2)) + suffix;
                foreach (var child in descendants)
                    if (child.name == legacy) return child;
                return null;
            }
            var middle = Find("Middle", 0);
            var index = Find("Index", 0);
            var pinky = Find("Pinky", 0);
            Vector3 forward = middle != null ? middle.position - wrist.position : palm.position - wrist.position;
            Vector3 across = index != null && pinky != null ? index.position - pinky.position : wrist.right;
            Vector3 normal = Vector3.Cross(across, forward) * (right ? 1f : -1f);
            if (humanoid) normal = -normal; // Mismo marco anatómico que la mano Humanoid de alcance.
            if (normal.sqrMagnitude < .000001f) normal = wrist.up;
            normal.Normalize();
            // El marcador antiguo de bolsas está cerca de la muñeca. El agarre de objetos va en la palma distal.
            Palm = new GameObject(right ? "ItemPalm_R" : "ItemPalm_L").transform;
            Palm.SetParent(wrist, false);
            Palm.position = middle != null ? middle.position - forward.normalized * .025f + normal * .015f : palm.position;
            localFrame = Quaternion.Inverse(wrist.rotation) * Quaternion.LookRotation(forward, normal);
            string[] fingers = { "Index", "Middle", "Ring", "Pinky", "Thumb" };
            for (int digit = 0; digit < fingers.Length; digit++)
            {
                string finger = fingers[digit];
                bool thumb = finger == "Thumb";
                for (int joint = 0; joint < Phalanges.Length; joint++)
                {
                    var bone = Find(finger, joint);
                    var next = Find(finger, joint + 1);
                    if (bone == null) continue;
                    Vector3 direction = next != null ? next.position - bone.position : bone.position - bone.parent.position;
                    Vector3 inward = thumb && middle != null ? middle.position - bone.position : normal;
                    Vector3 axis = Vector3.Cross(direction, inward).normalized;
                    Vector3 sideAxis = digit == 0 && joint == 0 && middle != null
                        ? Vector3.Cross(direction, middle.position - bone.position).normalized : Vector3.zero;
                    joints.Add(new Joint {
                        Bone = bone, Axis = bone.InverseTransformDirection(axis), Rest = bone.localRotation,
                        SideAxis = bone.InverseTransformDirection(sideAxis),
                        Tip = bone.InverseTransformVector(direction),
                        Degrees = thumb ? (joint == 0 ? 18f : 35f) : (joint == 0 ? 65f : joint == 1 ? 85f : 45f),
                        Digit = digit
                    });
                }
            }
            fingerBases = new Quaternion[joints.Count];
        }

        public Quaternion WristRotation(Quaternion item, Vector3 fingers, Vector3 normal)
            => item * Quaternion.LookRotation(fingers, normal) * Quaternion.Inverse(localFrame);

        public Vector3 PalmOffset(Quaternion wristRotation)
            => wristRotation * Quaternion.Inverse(wrist.rotation) * (Palm.position - wrist.position);

        public Quaternion ItemRotation(Vector3 fingers, Vector3 normal)
            => wrist.rotation * localFrame * Quaternion.Inverse(Quaternion.LookRotation(fingers, normal));

        public void Capture(Transform upper, Transform lower)
        {
            saved.Clear();
            foreach (var bone in new[] { upper, lower, wrist })
                if (bone != null) saved.Add((bone, bone.localRotation));
            foreach (var joint in joints) saved.Add((joint.Bone, joint.Bone.localRotation));
        }

        public void Curl(float weight, bool straightIndex)
        {
            foreach (var joint in joints)
            {
                float curl = straightIndex && right && joint.Digit == 0 ? .08f : 1f;
                Quaternion grip = joint.Rest * Quaternion.AngleAxis(joint.Degrees * curl, joint.Axis);
                joint.Bone.localRotation = Quaternion.Slerp(joint.Bone.localRotation, grip, weight);
            }
        }

        internal void FitToPistol(float weight, PistolGrip grip, float indexCurl = .08f, float padding = .008f,
            float indexSplay = 0f)
        {
            if (weight <= 0f) return;
            for (int i = 0; i < joints.Count; i++)
            {
                var joint = joints[i];
                fingerBases[i] = Quaternion.Slerp(joint.Bone.localRotation, joint.Rest, weight);
                joint.Bone.localRotation = fingerBases[i];
            }

            for (int first = 0, end; first < joints.Count; first = end)
            {
                var joint = joints[first];
                end = first + 1;
                while (end < joints.Count && joints[end].Digit == joint.Digit) end++;
                float skinRadius = joint.Digit == 3 ? padding - .001f : padding;
                if (indexSplay > 0f && joint.SideAxis != Vector3.zero)
                {
                    joint.Bone.localRotation = fingerBases[first] * Quaternion.AngleAxis(indexSplay * weight, joint.SideAxis);
                    if (!FingerIntersects(first, end, grip, skinRadius)) fingerBases[first] = joint.Bone.localRotation;
                    joint.Bone.localRotation = fingerBases[first];
                }

                // Estos límites corrigen los dedos que sobrepasan la malla con el rig de Rocketbox.
                float flex = (right, UsesRocketboxRig, joint.Digit) switch
                {
                    (true, _, 0) => indexCurl,
                    (true, true, 2) => .64f,
                    (true, true, 3) => .56f,
                    (true, true, 4) => .12f,
                    (false, true, _) => RocketboxSupportFlex[joint.Digit],
                    _ => 1f
                };
                BendDigit(first, end, weight * flex, grip, skinRadius);
            }
        }

        private void BendDigit(int first, int end, float flex, PistolGrip grip, float radius)
        {
            float clear = 0f;
            if (!FingerIntersects(first, end, grip, radius))
            {
                // El dedo cierra en conjunto. Busca el primer contacto durante el recorrido.
                const int samples = 12;
                for (int sample = 1; sample <= samples; sample++)
                {
                    float probe = (float)sample / samples;
                    SetFlex(first, end, flex * probe);
                    if (FingerIntersects(first, end, grip, radius))
                    {
                        float blocked = probe;
                        for (int refine = 0; refine < 4; refine++)
                        {
                            probe = (clear + blocked) * .5f;
                            SetFlex(first, end, flex * probe);
                            if (FingerIntersects(first, end, grip, radius)) blocked = probe;
                            else clear = probe;
                        }
                        break;
                    }
                    clear = probe;
                }
            }

            float shared = flex * clear;
            SetFlex(first, end, shared);
            if (clear >= 1f) return;
            // Las puntas completan un pequeño recorrido para acercarse a superficies curvas.
            for (int i = end - 1; i > first; i--)
            {
                if (FingerIntersects(i, end, grip, radius)) continue;
                float free = shared;
                float limit = Mathf.Min(flex, shared + flex * .25f);
                for (int sample = 1; sample <= 6; sample++)
                {
                    float probe = Mathf.Lerp(shared, limit, sample / 6f);
                    SetFlex(i, i + 1, probe);
                    if (FingerIntersects(i, end, grip, radius)) break;
                    free = probe;
                }
                SetFlex(i, i + 1, free);
            }
        }

        private void SetFlex(int first, int end, float amount)
        {
            for (int i = first; i < end; i++)
            {
                var joint = joints[i];
                joint.Bone.localRotation = fingerBases[i] * Quaternion.AngleAxis(joint.Degrees * amount, joint.Axis);
            }
        }

        private bool FingerIntersects(int first, int end, PistolGrip grip, float padding)
        {
            for (int i = first; i < end; i++)
            {
                var joint = joints[i];
                if (grip.Intersects(joint.Bone.position, joint.Bone.TransformPoint(joint.Tip), padding)) return true;
            }
            return false;
        }

        public void Restore()
        {
            foreach (var pose in saved) if (pose.bone != null) pose.bone.localRotation = pose.rotation;
            saved.Clear();
        }

        public void Dispose()
        {
            Restore();
            if (Palm != null) UnityEngine.Object.Destroy(Palm.gameObject);
        }
    }
}
