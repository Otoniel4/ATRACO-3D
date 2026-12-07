using UnityEngine;
using UnityEngine.Serialization;

namespace Alarma.AI.CityLife
{
    public sealed class ProductGripCalibration : MonoBehaviour
    {
        [SerializeField] private string productId;
        [SerializeField] private float inwardOffset;
        [SerializeField, Range(0f, 1f)] private float fingerScale = 1f;
        [SerializeField] private float cupThumbSpread;
        [SerializeField] private float cupFingerPadding = .011f;
        [SerializeField, FormerlySerializedAs("buckleGrip")] private HandPose beltGrip;

        public void Configure(string id, float offset, float scale)
        {
            productId = id;
            inwardOffset = offset;
            fingerScale = Mathf.Clamp01(scale);
        }

        internal float OffsetFor(string id) => id == productId ? inwardOffset : 0f;
        internal float ScaleFor(string id) => id == productId ? fingerScale : 1f;
        internal float CupThumbSpread => cupThumbSpread;
        internal float CupFingerPadding => cupFingerPadding;
        internal HandPose BeltGrip => beltGrip;

        public void ConfigureBelt(HandPose grip) => beltGrip = grip;

        public void ConfigureCup(float thumbSpread, float fingerPadding)
        {
            cupThumbSpread = thumbSpread;
            cupFingerPadding = fingerPadding;
        }
    }
}
