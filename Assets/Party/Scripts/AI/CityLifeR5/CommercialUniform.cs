using System;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    [DisallowMultipleComponent]
    public sealed class CommercialUniform : MonoBehaviour
    {
        public const string CasualAccessoryPrefix = "Accesorio civil · ";

        [Serializable]
        public struct Piece
        {
            [SerializeField] private HumanBodyBones bone;
            [SerializeField] private Transform item;

            public Piece(HumanBodyBones bone, Transform item)
            {
                this.bone = bone;
                this.item = item;
            }

            internal void CopyTo(Animator avatar)
            {
                var joint = avatar.GetBoneTransform(bone);
                if (item && joint) Instantiate(item, joint, false);
            }
        }

        [SerializeField] private Material[] clothing;
        [SerializeField] private Piece[] pieces;

        public void Configure(SkinnedMeshRenderer skin, Piece[] accessories)
        {
            clothing = skin.sharedMaterials;
            pieces = accessories;
        }

        public void CopyTo(Animator avatar)
        {
            if (!avatar || !avatar.isHuman) return;
            var skin = avatar.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skin && clothing?.Length == skin.sharedMesh.subMeshCount)
                skin.sharedMaterials = clothing;
            HideCasualAccessories(avatar);
            foreach (var piece in pieces) piece.CopyTo(avatar);
        }

        public static void HideCasualAccessories(Animator avatar)
        {
            foreach (var item in avatar.GetComponentsInChildren<Transform>(true))
                if (item.name.StartsWith(CasualAccessoryPrefix, StringComparison.Ordinal))
                    item.gameObject.SetActive(false);
        }
    }
}
