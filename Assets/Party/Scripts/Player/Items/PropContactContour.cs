using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Player.Items
{
    internal sealed class PropContactContour
    {
        private static readonly Vector3[] Directions = BuildDirections();
        private readonly float[] support = new float[Directions.Length];
        private readonly float[] boxSupport = new float[Directions.Length];
        private readonly float[] frameSupport = new float[Directions.Length];
        private readonly float[] worldRadiusScale = new float[Directions.Length];

        internal PropContactContour(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            Bounds bounds = mesh.bounds;
            for (int i = 0; i < Directions.Length; i++)
            {
                Vector3 direction = Directions[i];
                float furthest = float.NegativeInfinity;
                foreach (Vector3 point in vertices)
                    furthest = Mathf.Max(furthest, Vector3.Dot(direction, point));
                support[i] = furthest;
                boxSupport[i] = Vector3.Dot(direction, bounds.center) +
                    Vector3.Dot(new Vector3(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z)), bounds.extents);
            }
        }

        internal void UpdateFrame(Matrix4x4 worldToPart, float detail)
        {
            Matrix4x4 transpose = worldToPart.transpose;
            for (int i = 0; i < Directions.Length; i++)
            {
                worldRadiusScale[i] = transpose.MultiplyVector(Directions[i]).magnitude;
                frameSupport[i] = Mathf.Lerp(boxSupport[i], support[i], detail);
            }
        }

        internal bool Intersects(Vector3 start, Vector3 displacement, float radius)
        {
            float enter = 0f, exit = 1f;
            for (int i = 0; i < Directions.Length; i++)
            {
                Vector3 normal = Directions[i];
                float gap = frameSupport[i] + worldRadiusScale[i] * radius - Vector3.Dot(normal, start);
                float travel = Vector3.Dot(normal, displacement);
                if (Mathf.Abs(travel) < .0000001f)
                {
                    if (gap < 0f) return false;
                    continue;
                }
                float time = gap / travel;
                if (travel < 0f) enter = Mathf.Max(enter, time);
                else exit = Mathf.Min(exit, time);
                if (enter > exit) return false;
            }
            return true;
        }

        private static Vector3[] BuildDirections()
        {
            var directions = new List<Vector3>();
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                        if (x != 0 || y != 0 || z != 0)
                            directions.Add(new Vector3(x, y, z).normalized);
            return directions.ToArray();
        }
    }
}
