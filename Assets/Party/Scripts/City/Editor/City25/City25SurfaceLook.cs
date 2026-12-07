using Alarma.AI.CityLife.Editor;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal static class City25SurfaceLook
    {
        internal const string Root = "Assets/Party/Art/City/SurfaceLook";
        internal const string WorldManifest = Root + "/mundo.json";
        internal const string CivilManifest = Root + "/civil.json";

        internal static void Install(string folder, City25World.Result world)
        {
            string destination = folder + "/Art/SueloTexturado";
            FlatMaterialLibrary.EnsureFolder(destination);
            int index = 0;
            foreach (var sector in world.Ground)
                foreach (var filter in sector.GetComponentsInChildren<MeshFilter>())
                {
                    // La geometría que usa el MeshCollider conserva la malla original.
                    var display = Object.Instantiate(filter.sharedMesh);
                    display.name = filter.sharedMesh.name + " · UV continuas";
                    ProjectStreet(display, filter.transform);
                    AssetDatabase.CreateAsset(display, $"{destination}/Suelo_{index++:00}.asset");
                    filter.sharedMesh = display;
                }

            foreach (var (data, instance) in world.Places)
                if (data.place.kind == "minimarket") WarmMarket(instance.transform);
        }

        internal static void ProjectStreet(Mesh mesh, Transform frame)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var coordinates = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 point = frame.TransformPoint(vertices[i]);
                Vector3 normal = frame.TransformDirection(normals[i]);
                float x = Mathf.Abs(normal.x), y = Mathf.Abs(normal.y), z = Mathf.Abs(normal.z);
                if (y >= x && y >= z) coordinates[i] = new Vector2(point.x, point.z);
                else if (x >= z) coordinates[i] = new Vector2(point.z, point.y);
                else coordinates[i] = new Vector2(point.x, point.y);
            }
            mesh.uv = coordinates;
            mesh.RecalculateTangents();
        }

        private static void WarmMarket(Transform market)
        {
            foreach (float z in new[] { -4.3f, 4.3f })
            {
                var fill = new GameObject("Luz cálida del salón").AddComponent<Light>();
                fill.transform.SetParent(market, false);
                fill.transform.localPosition = new Vector3(0f, 3.65f, z);
                fill.type = LightType.Point;
                fill.color = new Color(1f, .85f, .67f);
                fill.intensity = 1.35f;
                fill.range = 8.2f;
                fill.shadows = LightShadows.None;
            }
        }
    }
}
