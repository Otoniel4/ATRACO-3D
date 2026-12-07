using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal sealed class CityUniformGeometry
    {
        internal readonly struct Ring
        {
            internal readonly Vector3 Center;
            internal readonly float Width, Depth, Shape;

            internal Ring(Vector3 center, float width, float depth, float shape = 1f)
            {
                Center = center;
                Width = width;
                Depth = depth;
                Shape = shape;
            }
        }

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int>[] triangles;

        internal CityUniformGeometry(int materials)
        {
            triangles = Enumerable.Range(0, materials).Select(_ => new List<int>()).ToArray();
        }

        internal void Loft(Ring[] rings, int sides, int material, bool close = true)
        {
            int start = vertices.Count;
            var faces = triangles[material];
            int pitch = sides + 1;
            for (int row = 0; row < rings.Length; row++)
                for (int i = 0; i <= sides; i++)
                {
                    float theta = i * (2f * Mathf.PI / sides) - Mathf.PI;
                    Ring ring = rings[row];
                    float x = Power(Mathf.Sin(theta), ring.Shape) * ring.Width;
                    float z = Power(Mathf.Cos(theta), ring.Shape) * ring.Depth;
                    vertices.Add(ring.Center + new Vector3(x, 0f, z));
                    uv.Add(new Vector2((float)i / sides, (float)row / (rings.Length - 1)));
                    if (row == 0 || i == sides) continue;
                    int a = start + (row - 1) * pitch + i, b = a + 1, c = a + pitch, d = c + 1;
                    faces.AddRange(new[] { a, b, c, b, d, c });
                }
            if (!close) return;
            Cap(0, false);
            Cap(rings.Length - 1, true);

            void Cap(int row, bool top)
            {
                int center = vertices.Count;
                vertices.Add(rings[row].Center);
                uv.Add(Vector2.one * .5f);
                int edge = start + pitch * row;
                for (int i = 0; i < sides; i++)
                    faces.AddRange(top ? new[] { center, edge + i, edge + i + 1 } : new[] { center, edge + i + 1, edge + i });
            }
        }

        internal void Box(Vector3 center, Vector3 size, float bevel, int material)
        {
            Vector3 half = size * .5f;
            bevel = Mathf.Min(bevel, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * .7f);
            Loft(new[]
            {
                new Ring(center - Vector3.up * half.y, half.x - bevel, half.z - bevel, .35f),
                new Ring(center - Vector3.up * (half.y - bevel), half.x, half.z, .35f),
                new Ring(center + Vector3.up * (half.y - bevel), half.x, half.z, .35f),
                new Ring(center + Vector3.up * half.y, half.x - bevel, half.z - bevel, .35f)
            }, 12, material);
        }

        internal void Visor(Vector3 band, float width, float depth, float projection, int material)
        {
            const int steps = 14;
            int start = vertices.Count;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                float a = Mathf.Lerp(-1.34f, 1.34f, t);
                float x = Mathf.Sin(a), z = Mathf.Cos(a);
                float tip = Mathf.Pow(z, .72f) * projection;
                Vector3 inner = band + new Vector3(x * width * .946f, 0f, z * depth * .93f);
                Vector3 outer = inner + new Vector3(x * tip * .16f, -.016f * z, tip);
                vertices.Add(inner);
                vertices.Add(outer);
                vertices.Add(inner - Vector3.up * .006f);
                vertices.Add(outer - Vector3.up * .006f);
                uv.AddRange(new[] { new Vector2(t, 0f), new Vector2(t, 1f), new Vector2(t, 0f), new Vector2(t, 1f) });
                if (i == 0) continue;
                int p = start + (i - 1) * 4, n = p + 4;
                var faces = triangles[material];
                faces.AddRange(new[] { p, p + 1, n, p + 1, n + 1, n, p + 2, n + 2, p + 3, p + 3, n + 2, n + 3,
                    p + 1, p + 3, n + 1, p + 3, n + 3, n + 1 });
            }
        }

        internal Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, subMeshCount = triangles.Length };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i, false);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float Power(float value, float shape) => Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), shape);
    }
}
