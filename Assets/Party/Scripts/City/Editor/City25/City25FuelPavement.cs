using System;
using System.Collections.Generic;
using System.Linq;
using Alarma.AI.CityLife.Editor;
using Alarma.Traffic;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal static class City25FuelPavement
    {
        private const float HalfWidth = 2.12f, MaxGrade = .09f;
        private static readonly float[] CrossSection = { -HalfWidth, -HalfWidth * .5f, 0f, HalfWidth * .5f, HalfWidth };

        public static void Build(string output, City25World.Result world, VehicleServiceBay[] bays)
        {
            string folder = output + "/Art/AccesosGasolineras";
            FlatMaterialLibrary.EnsureFolder(folder);
            var ground = new HashSet<Collider>(world.Ground.SelectMany(root => root.GetComponentsInChildren<Collider>(true)));
            var hits = new RaycastHit[24];
            var asphalt = AssetDatabase.LoadAssetAtPath<Material>(City25Paths.Kit + "/Materials/City25_Asfalto.mat");
            var paint = AssetDatabase.LoadAssetAtPath<Material>(City25Paths.Kit + "/Materials/City25_LineaBlanca.mat");
            if (asphalt == null || paint == null) throw new InvalidOperationException("Faltan los materiales del pavimento de las gasolineras.");
            Physics.SyncTransforms();
            var fuelBays = bays.Where(bay => bay.Kind == VehicleServiceKind.Fuel).ToArray();
            for (int i = 0; i < fuelBays.Length; i++)
            {
                var bay = fuelBays[i];
                float lift = .012f + i * .003f;
                Level(bay.Arrival, ground, hits, lift);
                Level(bay.Departure, ground, hits, lift + .0015f);
                SmoothGrade(bay.Arrival);
                SmoothGrade(bay.Departure);
                // Un auto estacionado usa la misma altura para el último punto de entrada y el primero de salida.
                float join = Mathf.Max(bay.Arrival[bay.Arrival.Length - 1].y, bay.Departure[0].y);
                bay.Arrival[bay.Arrival.Length - 1].y = bay.Departure[0].y = join;
                SmoothGrade(bay.Arrival);
                SmoothGrade(bay.Departure);
                var entrance = Save(bay.transform, "Entrada pavimentada", bay.Arrival, true, asphalt, paint, $"{folder}/Acceso_{i + 1}_Entrada.asset");
                var exit = Save(bay.transform, "Salida pavimentada", bay.Departure, false, asphalt, paint, $"{folder}/Acceso_{i + 1}_Salida.asset");
                bay.ConfigurePavedAccess(entrance, exit);
                world.PavedAccesses.Add(entrance);
                world.PavedAccesses.Add(exit);
            }
            Debug.Log($"Alarma: {fuelBays.Length} accesos de gasolinera con entrada, fila y salida pavimentadas.");
        }

        private static void Level(Vector3[] route, HashSet<Collider> ground, RaycastHit[] hits, float lift)
        {
            for (int i = 0; i < route.Length; i++)
            {
                Vector3 point = route[i];
                Vector3 side = Vector3.Cross(Vector3.up, Tangent(route, i)).normalized;
                float height = point.y;
                foreach (float offset in CrossSection)
                {
                    Vector3 origin = point + side * offset + Vector3.up * 1.5f;
                    int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int j = 0; j < count; j++)
                        if (ground.Contains(hits[j].collider) && hits[j].normal.y > .5f) height = Mathf.Max(height, hits[j].point.y);
                }
                point.y = height + lift;
                route[i] = point;
            }
        }

        private static void SmoothGrade(Vector3[] route)
        {
            for (int i = 1; i < route.Length; i++) Raise(route, i - 1, i);
            for (int i = route.Length - 2; i >= 0; i--) Raise(route, i + 1, i);
        }

        private static void Raise(Vector3[] route, int from, int to)
        {
            Vector3 p = route[to];
            Vector3 horizontal = Vector3.ProjectOnPlane(p - route[from], Vector3.up);
            p.y = Mathf.Max(p.y, route[from].y - horizontal.magnitude * MaxGrade);
            route[to] = p;
        }

        private static Vector3 Tangent(Vector3[] route, int i)
            => (route[Mathf.Min(route.Length - 1, i + 1)] - route[Mathf.Max(0, i - 1)]).normalized;

        private static MeshCollider Save(Transform parent, string name, Vector3[] route, bool entrance, Material asphalt, Material paint, string path)
        {
            var piece = new GameObject(name);
            piece.transform.SetParent(parent, false);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < route.Length; i++)
            {
                Vector3 side = Vector3.Cross(Vector3.up, Tangent(route, i)).normalized * HalfWidth;
                Vector3 left = piece.transform.InverseTransformPoint(route[i] - side);
                Vector3 rightEdge = piece.transform.InverseTransformPoint(route[i] + side);
                vertices.Add(left);
                vertices.Add(rightEdge);
                vertices.Add(left - Vector3.up * .22f);
                vertices.Add(rightEdge - Vector3.up * .22f);
                if (i == 0) continue;
                int a = (i - 1) * 4;
                triangles.AddRange(new[] { a, a + 4, a + 1, a + 1, a + 4, a + 5,
                    a, a + 2, a + 4, a + 4, a + 2, a + 6,
                    a + 1, a + 5, a + 3, a + 5, a + 7, a + 3 });
            }

            int arrow = vertices.Count;
            int marker = Mathf.RoundToInt((route.Length - 1) * (entrance ? .59f : .40f));
            Vector3 center = route[marker] + Vector3.up * .024f;
            Vector3 forward = Tangent(route, marker);
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            foreach (var coordinate in new[] { new Vector2(-.11f, -.9f), new Vector2(.11f, -.9f), new Vector2(-.11f, .2f), new Vector2(.11f, .2f),
                new Vector2(-.43f, .2f), new Vector2(.43f, .2f), new Vector2(0f, .94f) })
                vertices.Add(piece.transform.InverseTransformPoint(center + right * coordinate.x + forward * coordinate.y));

            var mesh = new Mesh { name = name, subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetTriangles(new[] { arrow, arrow + 2, arrow + 1, arrow + 1, arrow + 2, arrow + 3, arrow + 4, arrow + 6, arrow + 5 }, 1);
            mesh.RecalculateNormals();
            City25SurfaceLook.ProjectStreet(mesh, piece.transform);
            AssetDatabase.CreateAsset(mesh, path);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterials = new[] { asphalt, paint };
            var collider = piece.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            return collider;
        }
    }
}
