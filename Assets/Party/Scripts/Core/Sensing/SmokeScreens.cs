using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Core.Sensing
{
    // Nubes de humo activas (granada de humo). Las líneas de vista de cámaras, testigos, guardias y policías preguntan
    // aquí si una nube corta la mirada. Es un registro estático pequeño: las nubes viven pocos segundos y no hace falta
    // conectarlas a cada sensor (con red, cada máquina ve las mismas nubes porque las crea el host).
    public static class SmokeScreens
    {
        private struct Cloud { public Vector3 Center; public float Radius, Until; }
        private static readonly List<Cloud> Clouds = new List<Cloud>();

        // Una nube en «center» que tapa la vista dentro de «radius» metros durante «seconds».
        public static void Add(Vector3 center, float radius, float seconds)
            => Clouds.Add(new Cloud { Center = center, Radius = radius, Until = Time.time + seconds });

        // ¿Alguna nube corta el segmento de «from» a «to»? También tapa si alguno de los dos está dentro.
        public static bool Blocks(Vector3 from, Vector3 to)
        {
            for (int i = Clouds.Count - 1; i >= 0; i--)
            {
                var cloud = Clouds[i];
                if (Time.time > cloud.Until) { Clouds.RemoveAt(i); continue; }
                if (SegmentDistance(cloud.Center, from, to) <= cloud.Radius) return true;
            }
            return false;
        }

        public static void Clear() => Clouds.Clear();

        private static float SegmentDistance(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(point, a + ab * t);
        }

        // Al entrar a Play sin recargar el dominio no quedan nubes de la partida anterior.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Clouds.Clear();
    }
}
