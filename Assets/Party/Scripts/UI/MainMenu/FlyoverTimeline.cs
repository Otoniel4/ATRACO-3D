using System;
using UnityEngine;

namespace Alarma.UI.MainMenu
{
    // Un plano del fondo del menú: la cámara gira despacio alrededor de un punto, a cierta distancia y altura.
    [Serializable]
    public struct FlyoverShot
    {
        public const float LookHeight = 3f;
        public Vector3 Center;
        public float Radius, Height, StartAngle, Sweep;

        // progress 0–1 recorre el giro; mira siempre al centro, un poco por encima del suelo.
        public Pose Pose(float progress)
        {
            float angle = (StartAngle + Sweep * Mathf.Clamp01(progress)) * Mathf.Deg2Rad;
            var position = Center + new Vector3(Mathf.Sin(angle) * Radius, Height, Mathf.Cos(angle) * Radius);
            var look = Center + Vector3.up * LookHeight - position;
            return new Pose(position, Quaternion.LookRotation(look));
        }
    }

    // Qué plano toca en cada momento y cuánto negro hay (entra y sale de negro entre planos). Se repite en bucle.
    public static class FlyoverTimeline
    {
        public readonly struct Frame
        {
            public readonly int Shot;
            public readonly float Progress, Black;
            public Frame(int shot, float progress, float black) { Shot = shot; Progress = progress; Black = black; }
        }

        public static Frame Sample(float time, int shots, float shotSeconds, float fadeSeconds)
        {
            if (shots <= 0 || shotSeconds <= 0f) return new Frame(0, 0f, 1f);
            int index = Mathf.FloorToInt(time / shotSeconds);
            float local = time - index * shotSeconds;
            float edge = Mathf.Min(local, shotSeconds - local);
            float black = fadeSeconds <= 0f ? 0f : 1f - Mathf.Clamp01(edge / fadeSeconds);
            return new Frame(((index % shots) + shots) % shots, local / shotSeconds, black);
        }
    }
}
