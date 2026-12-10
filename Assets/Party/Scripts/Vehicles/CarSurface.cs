using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Vehicles
{
    // Busca dónde corta un rayo la malla del auto (carrocería, puertas, vidrios), sin colliders: el auto solo tiene una
    // caja de física, más grande que la forma real. Lo usa CarDamage para poner grietas, agujeros y rayones justo sobre la
    // superficie. Solo mira mallas legibles (el importador de autos las marca así) y no a las personas sentadas.
    public sealed class CarSurface
    {
        public readonly struct Hit
        {
            public readonly Vector3 Point, Normal;
            public readonly Renderer Renderer;
            public Hit(Vector3 point, Vector3 normal, Renderer renderer) { Point = point; Normal = normal; Renderer = renderer; }
        }

        private sealed class Shape
        {
            public Transform Transform;
            public Renderer Renderer;
            public Vector3[] Vertices;
            public int[] Triangles;
            public Bounds Bounds;
        }

        private static readonly Dictionary<Mesh, (Vector3[] vertices, int[] triangles)> Cache = new Dictionary<Mesh, (Vector3[], int[])>();
        private readonly List<Shape> shapes = new List<Shape>();

        // Centro de la forma, en el espacio del auto (para saber hacia dónde queda «afuera» en un choque).
        public Vector3 LocalCenter { get; }

        public CarSurface(Transform root)
        {
            var total = new Bounds();
            bool any = false;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || !mesh.isReadable || filter.GetComponentInParent<Animator>() != null) continue;
                var renderer = filter.GetComponent<Renderer>();
                if (renderer == null) continue;
                if (!Cache.TryGetValue(mesh, out var data)) Cache[mesh] = data = (mesh.vertices, mesh.triangles);
                shapes.Add(new Shape { Transform = filter.transform, Renderer = renderer, Vertices = data.vertices, Triangles = data.triangles, Bounds = mesh.bounds });
                var local = new Bounds(root.InverseTransformPoint(renderer.bounds.center), Vector3.zero);
                if (!any) { total = local; any = true; } else total.Encapsulate(local);
            }
            LocalCenter = any ? total.center : Vector3.up * .8f;
        }

        // El primer corte del rayo con la malla, a menos de «distance» metros.
        public bool Cast(Vector3 origin, Vector3 direction, float distance, out Hit hit)
        {
            hit = default;
            float best = distance;
            bool found = false;
            foreach (var shape in shapes)
            {
                // También los vidrios ya rotos (apagados): así se sabe que la bala entró por un hueco.
                if (shape.Transform == null) continue;
                // En el espacio de la pieza (con su escala): la distancia se mide igual porque el rayo se transforma entero.
                Vector3 from = shape.Transform.InverseTransformPoint(origin);
                Vector3 to = shape.Transform.InverseTransformPoint(origin + direction * best);
                Vector3 local = to - from;
                float length = local.magnitude;
                if (length < 1e-5f) continue;
                var ray = new Ray(from, local / length);
                if (!shape.Bounds.IntersectRay(ray, out float enter) || enter > length) continue;
                var vertices = shape.Vertices;
                var triangles = shape.Triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                    if (!Intersect(ray, a, b, c, out float t) || t > length) continue;
                    float world = t / length * best;
                    if (world >= best) continue;
                    Vector3 point = shape.Transform.TransformPoint(ray.GetPoint(t));
                    Vector3 normal = shape.Transform.TransformDirection(Vector3.Cross(b - a, c - a)).normalized;
                    if (Vector3.Dot(normal, direction) > 0f) normal = -normal;
                    best = world;
                    hit = new Hit(point, normal, shape.Renderer);
                    found = true;
                    // El rayo se acorta: lo que queda más lejos ya no importa.
                    to = shape.Transform.InverseTransformPoint(origin + direction * best);
                    local = to - from;
                    length = local.magnitude;
                    ray = new Ray(from, local / Mathf.Max(1e-5f, length));
                }
            }
            return found;
        }

        // Möller–Trumbore, sin descartar caras de espaldas (los vidrios y paneles finos se ven de los dos lados).
        private static bool Intersect(Ray ray, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0f;
            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(ray.direction, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-8f) return false;
            float inv = 1f / det;
            Vector3 s = ray.origin - a;
            float u = Vector3.Dot(s, p) * inv;
            if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(ray.direction, q) * inv;
            if (v < 0f || u + v > 1f) return false;
            t = Vector3.Dot(e2, q) * inv;
            return t > 0f;
        }
    }
}
