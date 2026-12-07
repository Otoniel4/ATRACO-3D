using System;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    [Serializable]
    public sealed class FaceCapture
    {
        public const string Path = "Assets/Party/Data/NPC/WitnessFaceCapture.json";

        [Serializable]
        internal struct Frame
        {
            public float browInnerUp, browDownLeft, browDownRight;
            public float eyeWideLeft, eyeWideRight, eyeSquintLeft, eyeSquintRight;
            public float mouthFrownLeft, mouthFrownRight, mouthPressLeft, mouthPressRight, jawOpen;
            public float browOuterUpLeft, browOuterUpRight, mouthFunnel, mouthPucker;
            public float gazeRight, gazeUp, eyeBlinkLeft, eyeBlinkRight;
        }

        [Serializable]
        internal sealed class Take
        {
            public float duration;
            public Frame[] frames;
            internal bool Valid => duration > .4f && frames?.Length > 10;

            internal Frame At(float time)
            {
                int frame = Mathf.RoundToInt(Mathf.Clamp01(time / duration) * (frames.Length - 1));
                return frames[frame];
            }
        }

        [SerializeField] internal Take startled, worried, speaking, reply;

        internal Frame DialogueAt(float time)
        {
            if (time < speaking.duration) return speaking.At(time);
            float replyTime = time - speaking.duration - .64f;
            return reply?.Valid == true && replyTime >= 0f && replyTime < reply.duration ? reply.At(replyTime) : default;
        }

        public static FaceCapture Load(TextAsset source)
        {
            var capture = source ? JsonUtility.FromJson<FaceCapture>(source.text) : null;
            if (capture?.startled?.Valid != true || capture.worried?.Valid != true || capture.speaking?.Valid != true)
                throw new InvalidOperationException("Faltan las tomas faciales de CREMA-D.");
            return capture;
        }
    }
}
