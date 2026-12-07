using UnityEngine;

namespace Alarma.AI.CityLife
{
    public static class PleaAnimation
    {
        public const float DescentSeconds = 1.12f;
        public const float LoopSeconds = 3.2f;

        public static float Gesture(float phase) =>
            Pulse(phase, .08f, .24f, .32f, .52f) + .58f * Pulse(phase, .55f, .65f, .72f, .87f);

        public static float Syllable(float elapsed)
        {
            float time = elapsed - DescentSeconds;
            if (time < 0f) return 0f;
            float phase = Mathf.Repeat(time / LoopSeconds, 1f);
            float jaw = .25f + .75f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(time * 22f + .55f * Mathf.Sin(time * 9f))), 1.4f);
            return Gesture(phase) * jaw;
        }

        private static float Pulse(float phase, float start, float peak, float release, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, peak, phase))
            * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(release, end, phase));
    }
}
