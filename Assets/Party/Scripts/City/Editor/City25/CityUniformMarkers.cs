using System;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.Core.Editor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Puntos que las animaciones de policías y guardias buscan por nombre sobre un uniforme ya modelado:
    // el agarre de la mano derecha (pistola o porra), el aro de la porra en el cinturón y el frente del pecho.
    internal static class CityUniformMarkers
    {
        internal static void Mark(GameObject uniform, SkinnedMeshRenderer skin, bool police)
        {
            Transform frame = uniform.transform;
            var avatar = uniform.GetComponentInChildren<Animator>(true);
            Transform Bone(HumanBodyBones id) => avatar.GetBoneTransform(id)
                ?? throw new InvalidOperationException($"{uniform.name}: falta {id} para marcar el uniforme.");

            var wrist = Bone(HumanBodyBones.RightHand);
            var palm = RigBones.PalmPose(wrist);
            NewChild(wrist, "Grip_R6_Uniforme").SetPositionAndRotation(palm.position, palm.rotation);
            if (police) return;

            Vector3 Local(Transform bone) => frame.InverseTransformPoint(bone.position);
            var cloud = TorsoVertices.Read(avatar, skin, frame.worldToLocalMatrix).ToArray();
            Vector3 hip = Local(Bone(HumanBodyBones.Hips));
            Vector3 left = Local(Bone(HumanBodyBones.LeftUpperArm)), right = Local(Bone(HumanBodyBones.RightUpperArm));
            float centerX = (left.x + right.x) * .5f, shoulder = (left.y + right.y) * .5f;
            float waist = hip.y + .045f;

            // Aro de la porra en el costado derecho del cinturón (+X es la derecha del personaje), algo por delante.
            float beltY = waist - .048f;
            var belt = Slice(beltY, .02f);
            float side = Percentile(belt.Select(v => v.x), .98f);
            var hipSide = belt.Where(v => v.x > side - .05f).Select(v => v.z).DefaultIfEmpty(hip.z).ToArray();
            var ring = new Vector3(side + .022f, beltY, (hipSide.Min() + hipSide.Max()) * .5f + .018f);
            NewChild(Bone(HumanBodyBones.Hips), "Funda_Porra").position = frame.TransformPoint(ring);

            // Frente del pecho: el brazo del guardia no lo atraviesa al levantar la porra.
            float chestY = Mathf.Lerp(waist, shoulder, .76f);
            var chest = Slice(chestY, .03f).Where(v => Mathf.Abs(v.x - centerX) < .06f).Select(v => v.z).ToArray();
            if (chest.Length == 0) throw new InvalidOperationException($"{uniform.name}: no se encontró el frente del pecho.");
            var front = NewChild(Bone(HumanBodyBones.Chest), "Frente de vigilancia");
            front.position = frame.TransformPoint(new Vector3(centerX, chestY, Percentile(chest, .99f) + .030f));
            front.hideFlags = HideFlags.HideInHierarchy;

            Vector3[] Slice(float height, float band)
            {
                var slice = cloud.Where(v => Mathf.Abs(v.y - height) < band).ToArray();
                if (slice.Length < 12) throw new InvalidOperationException($"{uniform.name}: torso incompleto a {height:F2} m.");
                return slice;
            }

            Transform NewChild(Transform parent, string name)
            {
                var child = new GameObject(name).transform;
                child.SetParent(parent, false);
                child.rotation = frame.rotation;
                return child;
            }
        }

        private static float Percentile(System.Collections.Generic.IEnumerable<float> values, float fraction)
        {
            var sorted = values.OrderBy(v => v).ToArray();
            return sorted[Mathf.Clamp(Mathf.RoundToInt((sorted.Length - 1) * fraction), 0, sorted.Length - 1)];
        }
    }
}
