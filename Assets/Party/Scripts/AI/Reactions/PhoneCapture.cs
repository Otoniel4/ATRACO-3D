using System;
using UnityEngine;

namespace Alarma.AI.Reactions
{
    // Coordenadas de la captura relativas al hombro y medidas en longitudes de brazo.
    [Serializable]
    public sealed class PhoneCapture
    {
        public const string Path = "Assets/Party/Data/NPC/WitnessPhoneCapture.json";

        [Serializable]
        internal struct Sample
        {
            public Vector3 hand, elbow, fingers, normal;
            public Vector3 headMotion, freeHand;

            internal static Sample Mix(Sample a, Sample b, float weight) => new Sample
            {
                hand = Vector3.Lerp(a.hand, b.hand, weight),
                elbow = Vector3.Slerp(a.elbow, b.elbow, weight),
                fingers = Vector3.Slerp(a.fingers, b.fingers, weight),
                normal = Vector3.Slerp(a.normal, b.normal, weight),
                headMotion = Vector3.Lerp(a.headMotion, b.headMotion, weight),
                freeHand = Vector3.Lerp(a.freeHand, b.freeHand, weight)
            };
        }

        [Serializable]
        internal sealed class Take
        {
            public float duration;
            public Sample[] frames;
            internal bool Valid => duration > .3f && frames?.Length > 10;

            internal Sample At(float phase)
            {
                float frame = Mathf.Clamp01(phase) * (frames.Length - 1);
                int first = Mathf.FloorToInt(frame);
                return Sample.Mix(frames[first], frames[Mathf.Min(first + 1, frames.Length - 1)], frame - first);
            }
        }

        [Serializable]
        internal sealed class Call
        {
            public Take raise, call, lower;
            internal bool Valid => raise?.Valid == true && call?.Valid == true && lower?.Valid == true;
        }

        [SerializeField] internal Take lift, record, lowerRecord;
        [SerializeField] internal Call male, female;

        public static PhoneCapture Load(TextAsset asset)
        {
            var data = asset ? JsonUtility.FromJson<PhoneCapture>(asset.text) : null;
            if (data?.lift?.Valid != true || data.record?.Valid != true || data.lowerRecord?.Valid != true
                || data.male?.Valid != true || data.female?.Valid != true)
                throw new InvalidOperationException("La captura de mano y celular de Rocketbox está incompleta.");
            return data;
        }
    }
}
