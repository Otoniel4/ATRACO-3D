using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Quita el parpadeo (z-fighting) de los edificios: busca caras en el mismo plano, mirando al mismo lado y superpuestas
    // (canto de losa sobre el muro, fachada sobre pared) y adelanta 1 cm la más pequeña. Las mallas corregidas se guardan
    // como assets nuevos; los colliders siguen usando las originales.
    internal static class City25DepthFix
    {
        private const float Push = .01f, PlaneStep = .005f, NormalStep = .02f, MinArea = .002f;

        private readonly struct Face
        {
            public readonly int Renderer, Triangle;
            public readonly Vector3 A, B, C, Normal;
            public readonly float Area;
            public Face(int renderer, int triangle, Vector3 a, Vector3 b, Vector3 c)
            {
                Renderer = renderer; Triangle = triangle; A = a; B = b; C = c;
                Vector3 cross = Vector3.Cross(b - a, c - a);
                Area = cross.magnitude * .5f;
                Normal = Area > 0f ? cross.normalized : Vector3.zero;
            }
            public Vector3 Center => (A + B + C) / 3f;
        }

        // Corrige los locales (cada uno es único) y una vez cada edificio repetido del kit, copiando el arreglo a sus iguales.
        public static int Apply(City25World.Result world, string folder)
        {
            string destination = folder + "/Art/SinParpadeo";
            Alarma.AI.CityLife.Editor.FlatMaterialLibrary.EnsureFolder(destination);
            var places = new HashSet<GameObject>(world.Places.Select(p => p.instance));
            int fixedFaces = 0, index = 0;
            foreach (var place in places) fixedFaces += Fix(place.transform, destination, ref index, null);

            var bySource = new Dictionary<GameObject, Dictionary<string, Mesh>>();
            foreach (var sector in world.Sectors)
                foreach (Transform building in sector.Root.transform)
                {
                    if (places.Contains(building.gameObject) || building.GetComponentInChildren<Rigidbody>() != null) continue;
                    var source = PrefabUtility.GetCorrespondingObjectFromSource(building.gameObject);
                    if (source == null) continue;
                    if (!bySource.TryGetValue(source, out var map))
                    {
                        map = new Dictionary<string, Mesh>();
                        fixedFaces += Fix(building, destination, ref index, map);
                        bySource[source] = map;
                        continue;
                    }
                    foreach (var filter in building.GetComponentsInChildren<MeshFilter>(true))
                        if (map.TryGetValue(PathOf(filter.transform, building), out var mesh)) filter.sharedMesh = mesh;
                }
            return fixedFaces;
        }

        private static int Fix(Transform root, string destination, ref int index, Dictionary<string, Mesh> map)
        {
            var filters = root.GetComponentsInChildren<MeshFilter>(true).Where(Visible).ToArray();
            var faces = new List<Face>();
            var triangles = new int[filters.Length][];
            var vertices = new Vector3[filters.Length][];
            for (int r = 0; r < filters.Length; r++)
            {
                var mesh = filters[r].sharedMesh;
                vertices[r] = mesh.vertices;
                triangles[r] = mesh.triangles;
                var m = filters[r].transform.localToWorldMatrix;
                for (int t = 0; t < triangles[r].Length; t += 3)
                {
                    var face = new Face(r, t, m.MultiplyPoint3x4(vertices[r][triangles[r][t]]),
                        m.MultiplyPoint3x4(vertices[r][triangles[r][t + 1]]), m.MultiplyPoint3x4(vertices[r][triangles[r][t + 2]]));
                    // Las caras de abajo no se ven: no hace falta revisarlas.
                    if (face.Area >= MinArea && face.Normal.y > -.9f) faces.Add(face);
                }
            }

            var buckets = new Dictionary<(int, int, int, int), List<int>>();
            for (int i = 0; i < faces.Count; i++)
            {
                var key = Key(faces[i]);
                if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<int>();
                list.Add(i);
            }

            // Por malla: vértices a adelantar y hacia dónde (en espacio del mundo).
            var push = new Dictionary<int, Dictionary<int, Vector3>>();
            foreach (var pair in buckets)
            {
                var (nx, ny, nz, d) = pair.Key;
                var near = buckets.TryGetValue((nx, ny, nz, d + 1), out var next) ? pair.Value.Concat(next).ToList() : pair.Value;
                foreach (int a in pair.Value)
                    foreach (int b in near)
                    {
                        if (b <= a && near == pair.Value) continue;
                        if (b == a) continue;
                        Face fa = faces[a], fb = faces[b];
                        if (Vector3.Dot(fa.Normal, fb.Normal) < .999f || Mathf.Abs(Vector3.Dot(fa.Normal, fa.Center - fb.Center)) > PlaneStep) continue;
                        if (!Overlap(fa, fb)) continue;
                        Face small = fa.Area <= fb.Area ? fa : fb;
                        if (!push.TryGetValue(small.Renderer, out var moved)) push[small.Renderer] = moved = new Dictionary<int, Vector3>();
                        for (int k = 0; k < 3; k++) moved[triangles[small.Renderer][small.Triangle + k]] = small.Normal;
                    }
            }

            int count = 0;
            foreach (var (r, moved) in push.Select(p => (p.Key, p.Value)))
            {
                var filter = filters[r];
                var mesh = Object.Instantiate(filter.sharedMesh);
                mesh.name = filter.sharedMesh.name + " · sin parpadeo";
                var points = vertices[r];
                foreach (var (vertex, normal) in moved.Select(p => (p.Key, p.Value)))
                    points[vertex] += filter.transform.InverseTransformVector(normal * Push);
                mesh.vertices = points;
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, $"{destination}/Malla_{index++:0000}.asset");
                filter.sharedMesh = mesh;
                map?.Add(PathOf(filter.transform, root), mesh);
                count += moved.Count;
            }
            return count;
        }

        private static bool Visible(MeshFilter filter)
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            return filter.sharedMesh != null && renderer != null && renderer.enabled && filter.gameObject.activeInHierarchy
                && !filter.name.StartsWith("Collision_", System.StringComparison.Ordinal);
        }

        private static (int, int, int, int) Key(Face face)
            => (Mathf.RoundToInt(face.Normal.x / NormalStep), Mathf.RoundToInt(face.Normal.y / NormalStep),
                Mathf.RoundToInt(face.Normal.z / NormalStep), Mathf.FloorToInt(Vector3.Dot(face.Normal, face.Center) / PlaneStep));

        // Se superponen si el centro de una cae dentro de la otra (en el plano común).
        private static bool Overlap(Face a, Face b) => Inside(a.Center, b) || Inside(b.Center, a);

        private static bool Inside(Vector3 point, Face face)
        {
            Vector3 n = face.Normal;
            float d1 = Vector3.Dot(Vector3.Cross(face.B - face.A, point - face.A), n);
            float d2 = Vector3.Dot(Vector3.Cross(face.C - face.B, point - face.B), n);
            float d3 = Vector3.Dot(Vector3.Cross(face.A - face.C, point - face.C), n);
            return (d1 > 0f && d2 > 0f && d3 > 0f) || (d1 < 0f && d2 < 0f && d3 < 0f);
        }

        private static string PathOf(Transform child, Transform root)
        {
            var names = new List<string>();
            for (var t = child; t != null && t != root; t = t.parent) names.Add(t.name + "#" + t.GetSiblingIndex());
            names.Reverse();
            return string.Join("/", names);
        }
    }
}
