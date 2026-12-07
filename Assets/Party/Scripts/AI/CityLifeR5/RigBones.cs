using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Alarma.AI.CityLife
{
    // Encuentra un hueso en cualquiera de los esqueletos del elenco: el avatar Humanoid si existe;
    // si no, el nombre del esqueleto propio (Blender) o del de los packs modulares de Quaternius.
    public static class RigBones
    {
        private static readonly Dictionary<HumanBodyBones,string[]> Names=new Dictionary<HumanBodyBones,string[]>
        {
            {HumanBodyBones.RightUpperArm,new[]{"RightUpperArm","UpperArm.R"}},
            {HumanBodyBones.RightLowerArm,new[]{"RightLowerArm","LowerArm.R"}},
            {HumanBodyBones.RightHand,new[]{"RightHand","Wrist.R"}},
            {HumanBodyBones.Spine,new[]{"Spine","Abdomen"}},
            {HumanBodyBones.Chest,new[]{"Chest"}},
            {HumanBodyBones.LeftUpperArm,new[]{"LeftUpperArm","UpperArm.L"}},
            {HumanBodyBones.LeftLowerArm,new[]{"LeftLowerArm","LowerArm.L"}},
            {HumanBodyBones.LeftHand,new[]{"LeftHand","Wrist.L"}},
            {HumanBodyBones.LeftFoot,new[]{"LeftFoot","Foot.L"}},
        };

        private static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
        private static readonly HumanBodyBones[,] RightFingers =
        {
            { HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal },
            { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
            { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
            { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
            { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
        };
        private static readonly HumanBodyBones[,] LeftFingers =
        {
            { HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal },
            { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal },
            { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal },
            { HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal },
            { HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal },
        };

        // El Avatar resuelve los nombres de cada FBX. El elenco Generic conserva sus falanges y puntas originales.
        public static Func<int, int, Transform> HandJoints(Transform wrist, bool left)
        {
            var animator = wrist.GetComponentInParent<Animator>();
            var hand = left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
            bool humanoid = animator != null && animator.avatar != null && animator.avatar.isValid
                && animator.isHuman && animator.GetBoneTransform(hand) == wrist;
            var mappedBones = left ? LeftFingers : RightFingers;
            var hierarchy = wrist.GetComponentsInChildren<Transform>(true);
            string side = left ? ".L" : ".R";
            return (finger, joint) =>
            {
                if (humanoid && joint < mappedBones.GetLength(1))
                {
                    var bone = animator.GetBoneTransform(mappedBones[finger, joint]);
                    if (bone != null) return bone;
                }
                // El pulgar Generic empieza en 1. Los demás dedos empiezan en 2.
                int first = finger == 0 ? 1 : 2;
                string name = FingerNames[finger] + (first + joint) + side;
                return Array.Find(hierarchy, bone => bone.name == name);
            };
        }

        public static Pose PalmPose(Transform wrist) => PalmPose(wrist, false);

        public static Pose PalmPose(Transform wrist, bool left)
        {
            var palm = new SurfaceHandPose(wrist, wrist, left);
            return new Pose(palm.Position, palm.Frame);
        }

        public static Transform Find(Transform root,HumanBodyBones bone)
        {
            var animator=root.GetComponentInChildren<Animator>(true);
            if(animator!=null && animator.isHuman){Transform human=animator.GetBoneTransform(bone);if(human!=null)return human;}
            if(!Names.TryGetValue(bone,out string[] names))return null;
            return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>Array.IndexOf(names,t.name)>=0);
        }
    }
}
