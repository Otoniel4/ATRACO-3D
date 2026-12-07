using UnityEngine;
using UnityEngine.Serialization;

namespace Alarma.AI.CityLife
{
    // Cada vector trae la flexión en grados de las tres articulaciones del dedo, de la base a la punta.
    [CreateAssetMenu(menuName = "Alarma/Ciudad/Pose de mano")]
    public sealed class HandPose : ScriptableObject
    {
        public const int Fingers = 5, Joints = 3;
        public string Id;
        public Vector3 Thumb, Index, Middle, Ring, Pinky;
        public bool AuthoredContact;
        public bool PalmSupport;
        public bool VerifyGrip;
        public bool SurfaceGrip;
        public float ThumbLift;
        [FormerlySerializedAs("BucklePalm")] public Vector3 BeltPalm;
        private float[] angles;

        // Los quince ángulos en el orden pulgar, índice, medio, anular y meñique (el que usa CommerceFingerPose).
        public float[] Angles => angles ??= new[]
        {
            Thumb.x, Thumb.y, Thumb.z, Index.x, Index.y, Index.z, Middle.x, Middle.y, Middle.z,
            Ring.x, Ring.y, Ring.z, Pinky.x, Pinky.y, Pinky.z,
        };

        private void OnValidate() => angles = null;
    }
}
