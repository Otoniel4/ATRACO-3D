using UnityEngine;

namespace Alarma.Player.Items
{
    // El torso, las manos y el objeto comparten una fase que conserva velocidad al invertir el gesto.
    internal struct HeldPropMotion
    {
        private float phase, velocity;

        internal float Lift => Ease(.025f, .83f);
        internal float Turn => Ease(.19f, .92f);
        internal float Join => Ease(.30f, .93f);
        internal float SupportFlex => Ease(.38f, .98f);
        internal float Torso => Ease(.055f, .78f);
        internal float Arc => Ease(.06f, .49f) * (1f - Ease(.49f, .86f));

        internal void Advance(float target, float deltaTime)
        {
            phase = Mathf.SmoothDamp(phase, target, ref velocity, .105f, Mathf.Infinity, deltaTime);
            // La velocidad residual de una inversión puede pasar el extremo de la fase.
            if (phase < 0f || phase > 1f)
            {
                phase = Mathf.Clamp01(phase);
                velocity = 0f;
            }
        }

        private float Ease(float start, float end) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, phase));
    }
}
