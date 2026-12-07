using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Revisa el plano antes de colocar objetos: el generador ponía algunos árboles en esquinas que caen sobre otra calle.
    // Esos árboles se omiten y se cuentan en el informe; no se mueve nada a ciegas.
    internal sealed class City25Clearance
    {
        private const float TreeCurb = .45f; // el tronco queda al menos a esta distancia del borde del asfalto
        private readonly List<(Vector2 A, Vector2 B, float Half)> lanes = new List<(Vector2, Vector2, float)>();

        internal int TreesInRoad { get; private set; }

        // Lee calles y anchos de city_plan.json. JsonUtility no admite listas de pares [x, y], así que se leen con un
        // patrón fijo del formato que escribe city_plan.py.
        internal City25Clearance(string planPath)
        {
            string text = File.ReadAllText(planPath);
            var widths = Regex.Matches(text, "\"(\\w+)\"\\s*:\\s*\\{\\s*\"width\"\\s*:\\s*([\\d.]+)")
                .Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => Number(m.Groups[2].Value));
            int roads = text.IndexOf("\"roads\"", StringComparison.Ordinal);
            int end = text.IndexOf("\"intersections\"", StringComparison.Ordinal);
            if (roads < 0 || end < roads || widths.Count == 0) throw new InvalidDataException("El plano no tiene calles legibles: " + planPath);
            foreach (Match road in Regex.Matches(text.Substring(roads, end - roads), "\"kind\"\\s*:\\s*\"(\\w+)\"\\s*,\\s*\"points\"\\s*:\\s*\\[(.*?)\\]\\s*\\}",
                         RegexOptions.Singleline))
            {
                if (!widths.TryGetValue(road.Groups[1].Value, out float width)) continue;
                var values = Regex.Matches(road.Groups[2].Value, "-?\\d+(?:\\.\\d+)?").Cast<Match>().Select(m => Number(m.Value)).ToArray();
                for (int i = 0; i + 3 < values.Length; i += 2)
                    lanes.Add((new Vector2(values[i], values[i + 1]), new Vector2(values[i + 2], values[i + 3]), width * .5f));
            }
            if (lanes.Count == 0) throw new InvalidDataException("No se leyó ninguna calle de " + planPath);
        }

        // ¿Se puede colocar este objeto del plano?
        internal bool Allows(CityObject o)
        {
            if (!o.kit.StartsWith("Tree_", StringComparison.Ordinal) || !InRoadway(new Vector2(o.x, o.y), TreeCurb)) return true;
            TreesInRoad++;
            return false;
        }

        private bool InRoadway(Vector2 point, float margin)
        {
            foreach (var (a, b, half) in lanes)
            {
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude);
                if ((point - (a + ab * t)).magnitude < half + margin) return true;
            }
            return false;
        }

        private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
    }
}
