using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Ajusta las piernas al piso de la cabina y conserva la longitud de ambos huesos.
    internal static class SeatedPose
    {
        private static readonly Vector3 Abdomen = new Vector3(0f, 1f, -.3f);
        private static readonly Vector3 ChairThigh = new Vector3(-.06f, .15f, 1f), ChairShin = new Vector3(0f, -1f, .25f);
        private static readonly Vector3 DriveUpperArm = new Vector3(.15f, -.45f, .8f), DriveLowerArm = new Vector3(.35f, .2f, .9f);
        private static readonly Vector3 RideUpperArm = new Vector3(.1f, -1f, .35f), RideLowerArm = new Vector3(.1f, -.15f, 1f);

        // character debe mirar hacia el frente del auto; seat es el vacío Seat_* del modelo del auto.
        public static void Apply(Transform character, Transform car, Transform seat, bool driving, Bounds? floor = null)
        {
            var bones = character.GetComponentsInChildren<Transform>(true);
            var animator = character.GetComponentInChildren<Animator>(true);
            bool humanoid = animator && animator.avatar && animator.avatar.isValid && animator.isHuman;
            Transform Bone(string name, HumanBodyBones human) =>
                (humanoid ? animator.GetBoneTransform(human) : bones.FirstOrDefault(t => t.name == name))
                ?? throw new InvalidOperationException($"{character.name}: falta el hueso {name}.");
            float restFloor = floor.HasValue ? MeasureRestFloor(character) : 0f;
            Aim(character, Bone("Abdomen", HumanBodyBones.Spine), Bone("Torso", HumanBodyBones.Chest).position, Abdomen);
            character.position += seat.position + car.up * .04f - car.forward * .08f - Bone("Hips", HumanBodyBones.Hips).position;
            foreach (var (side, mirror) in new[] { ("L", 1f), ("R", -1f) })
            {
                bool left = side == "L";
                Vector3 Side(Vector3 v) => new Vector3(v.x * mirror, v.y, v.z);
                Transform upper = Bone("UpperLeg." + side, left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                Transform lower = Bone("LowerLeg." + side, left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                Transform foot = Bone("Foot." + side, left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                if (floor.HasValue) FitLeg(character, car, floor.Value, restFloor, upper, lower, foot);
                else
                {
                    Vector3 ankle = lower.InverseTransformPoint(foot.position);
                    Aim(character, upper, lower.position, Side(ChairThigh));
                    Aim(character, lower, lower.TransformPoint(ankle), ChairShin);
                    foot.position = lower.TransformPoint(ankle);
                }
                Transform arm = Bone("UpperArm." + side, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                Transform forearm = Bone("LowerArm." + side, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                Aim(character, arm, forearm.position, Side(driving ? DriveUpperArm : RideUpperArm));
                Aim(character, forearm, Bone("Wrist." + side, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position,
                    Side(driving ? DriveLowerArm : RideLowerArm));
            }
        }

        private static float MeasureRestFloor(Transform character)
        {
            var mesh = new Mesh();
            var vertices = new List<Vector3>();
            float floor = float.PositiveInfinity;
            try
            {
                foreach (var skin in character.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.BakeMesh(mesh);
                    mesh.GetVertices(vertices);
                    Matrix4x4 toCharacter = character.worldToLocalMatrix * skin.localToWorldMatrix;
                    foreach (Vector3 vertex in vertices) floor = Mathf.Min(floor, toCharacter.MultiplyPoint3x4(vertex).y);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
            return float.IsPositiveInfinity(floor) ? 0f : floor;
        }

        private static void FitLeg(Transform character, Transform car, Bounds floor, float restFloor, Transform upper, Transform lower, Transform foot)
        {
            Quaternion footRotation = foot.rotation;
            Vector3 ankleFromShin = lower.InverseTransformPoint(foot.position);
            float thigh = Vector3.Distance(upper.position, lower.position);
            float shin = Vector3.Distance(lower.position, foot.position);
            float sole = Mathf.Max(.025f, character.InverseTransformPoint(foot.position).y - restFloor + .012f);
            Vector3 hip = car.InverseTransformPoint(upper.position);
            Vector3 ankle = new Vector3(Mathf.Clamp(hip.x, floor.min.x + .11f, floor.max.x - .11f),
                floor.max.y + sole, Mathf.Min(hip.z + (thigh + shin) * .78f, floor.max.z - .25f));
            Vector3 delta = ankle - hip;
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(thigh - shin) + .001f, thigh + shin - .001f);
            Vector3 axis = delta.normalized;
            float along = (thigh * thigh - shin * shin + distance * distance) / (2f * distance);
            float lift = Mathf.Sqrt(Mathf.Max(0f, thigh * thigh - along * along));
            Vector3 knee = hip + axis * along + Vector3.ProjectOnPlane(Vector3.up, axis).normalized * lift;
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position,
                car.TransformPoint(knee) - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(lower.TransformPoint(ankleFromShin) - lower.position,
                car.TransformPoint(hip + axis * distance) - lower.position) * lower.rotation;
            foot.SetPositionAndRotation(lower.TransformPoint(ankleFromShin), footRotation);
        }

        private static void Aim(Transform character, Transform bone, Vector3 point, Vector3 desiredLocal)
        {
            Vector3 desired = character.rotation * desiredLocal;
            bone.rotation = Quaternion.FromToRotation(point - bone.position, desired) * bone.rotation;
        }
    }
}
