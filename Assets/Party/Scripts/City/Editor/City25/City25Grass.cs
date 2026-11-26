using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Alarma.City.Editor
{
    internal static class City25Grass
    {
        private const float TileSize = 50f;
        private const float PrimaryAmplitude = .14f, BranchAmplitude = .035f, LeafAmplitude = .012f;
        private const float WindReach = PrimaryAmplitude + BranchAmplitude + LeafAmplitude;
        private const float PavementGap = .04f;

        [Serializable] private sealed class Layout { public Patch[] patches = Array.Empty<Patch>(); }
        [Serializable] private sealed class Patch
        {
            public float x, y, z, angle, scale;
            public Vector2 Point => new Vector2(x, z);
        }

        public static void Build(string folder, City25World.Result world)
        {
            string path = City25Paths.Details + "/CityGrass.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter
                ?? throw new InvalidOperationException("Falta la malla de pasto.");
            if (!importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
            var tuft = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<MeshFilter>().sharedMesh;
            var layout = City25Paths.Read<Layout>(City25Paths.Details + "/grass.json");
            var groups = layout.patches.ToLookup(patch => Cell(patch.Point));
            var excluded = ExcludePavement(world, groups, tuft.vertices.Max(vertex => OnMap(vertex).magnitude),
                layout.patches.Length == 0 ? 0f : layout.patches.Max(patch => patch.scale));
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Party/Art/Materials/Shaders/TreeWindURP.shader");
            if (shader == null) throw new InvalidOperationException("Falta el shader de viento.");
            var material = new Material(shader) { name = "Césped · viento suave", enableInstancing = true };
            material.SetColor("_BaseColor", new Color(.23f, .38f, .16f));
            material.SetFloat("_PrimaryAmplitude", PrimaryAmplitude);
            material.SetFloat("_BranchAmplitude", BranchAmplitude);
            material.SetFloat("_LeafAmplitude", LeafAmplitude);
            material.SetFloat("_LeafVerticalAmplitude", .008f);
            AssetDatabase.CreateAsset(material, folder + "/Materials/CityGrass.mat");

            var root = new GameObject("Césped por tramos");
            root.transform.SetParent(world.Root.transform, false);
            int tileCount = 0, triangles = 0;
            foreach (var group in groups)
            {
                Vector3 center = new Vector3((group.Key.x + .5f) * TileSize, 0f, (group.Key.y + .5f) * TileSize);
                var instances = group.Where(patch => !excluded.Contains(patch)).Select(p => new CombineInstance
                {
                    mesh = tuft,
                    transform = Matrix4x4.TRS(new Vector3(p.x, p.y, p.z) - center, Quaternion.Euler(0f, p.angle, 0f), Vector3.one * p.scale)
                }).ToArray();
                if (instances.Length == 0) continue;
                var tile = new GameObject($"Pasto_{tileCount++:000}");
                tile.transform.SetParent(root.transform, false);
                tile.transform.localPosition = center;
                var batch = new Mesh { name = tile.name };
                batch.CombineMeshes(instances);
                triangles += (int)(batch.GetIndexCount(0) / 3);
                var bounds = batch.bounds;
                bounds.Expand(WindReach * 2f);
                batch.bounds = bounds;
                AssetDatabase.CreateAsset(batch, folder + "/Art/" + batch.name + ".asset");
                tile.AddComponent<MeshFilter>().sharedMesh = batch;
                var renderer = tile.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                var visibility = tile.AddComponent<LODGroup>();
                // Conserva la distancia de dibujo de los tramos anteriores de 40 m.
                visibility.SetLODs(new[] { new LOD(.36f * TileSize / 40f, new Renderer[] { renderer }) });
                visibility.localReferencePoint = Vector3.zero;
                visibility.size = TileSize;
            }
            Debug.Log($"Vegetación: {layout.patches.Length - excluded.Count} matas en {tileCount} mallas ({triangles} triángulos), "
                + $"{excluded.Count} retiradas del pavimento y sus bordes.");
        }

        private static Vector2 OnMap(Vector3 point) => new Vector2(point.x, point.z);
        private static Vector2Int Cell(Vector2 point) => new Vector2Int(Mathf.FloorToInt(point.x / TileSize), Mathf.FloorToInt(point.y / TileSize));

        private static HashSet<Patch> ExcludePavement(City25World.Result world, ILookup<Vector2Int, Patch> groups, float tuftRadius, float maxScale)
        {
            var excluded = new HashSet<Patch>();
            float margin = WindReach + PavementGap;
            Vector2 envelope = Vector2.one * (tuftRadius * maxScale + margin);
            var indices = new List<int>();

            void RemoveOverlaps(MeshCollider surface, bool pavedAccess)
            {
                Mesh mesh = surface.sharedMesh;
                if (mesh == null) return;
                var renderer = surface.GetComponent<MeshRenderer>();
                var materials = renderer != null ? renderer.sharedMaterials : Array.Empty<Material>();
                Vector2[] points = mesh.vertices.Select(vertex => OnMap(surface.transform.TransformPoint(vertex))).ToArray();
                for (int part = 0; part < mesh.subMeshCount; part++)
                {
                    string material = part < materials.Length && materials[part] != null
                        ? City25Walkability.GroundMaterialName(materials[part].name) : string.Empty;
                    if (!pavedAccess && (material == "City25_Cesped" || material == "City25_Parque")) continue;
                    mesh.GetTriangles(indices, part);
                    for (int i = 0; i < indices.Count; i += 3)
                    {
                        Vector2 a = points[indices[i]], b = points[indices[i + 1]], c = points[indices[i + 2]];
                        if (Mathf.Abs(Cross(b - a, c - a)) < .00001f) continue;
                        Vector2 lower = Vector2.Min(a, Vector2.Min(b, c)) - envelope;
                        Vector2 upper = Vector2.Max(a, Vector2.Max(b, c)) + envelope;
                        Vector2Int first = Cell(lower), last = Cell(upper);
                        for (int x = first.x; x <= last.x; x++)
                            for (int z = first.y; z <= last.y; z++)
                                foreach (var patch in groups[new Vector2Int(x, z)])
                                {
                                    if (excluded.Contains(patch) || patch.x < lower.x || patch.x > upper.x
                                        || patch.z < lower.y || patch.z > upper.y) continue;
                                    float reach = tuftRadius * patch.scale + margin;
                                    if (TouchesPavement(patch.Point, reach, a, b, c)) excluded.Add(patch);
                                }
                    }
                }
            }

            foreach (var sector in world.Ground)
                foreach (var surface in sector.GetComponentsInChildren<MeshCollider>())
                    RemoveOverlaps(surface, false);
            foreach (var access in world.PavedAccesses) RemoveOverlaps(access, true);
            return excluded;
        }

        internal static bool TouchesPavement(Vector2 point, float reach, Vector2 a, Vector2 b, Vector2 c)
        {
            float ab = Cross(b - a, point - a), bc = Cross(c - b, point - b), ca = Cross(a - c, point - c);
            if ((ab >= 0f && bc >= 0f && ca >= 0f) || (ab <= 0f && bc <= 0f && ca <= 0f)) return true;
            float limit = reach * reach;
            return SegmentDistanceSquared(point, a, b) <= limit || SegmentDistanceSquared(point, b, c) <= limit
                || SegmentDistanceSquared(point, c, a) <= limit;
        }

        private static float Cross(Vector2 first, Vector2 second) => first.x * second.y - first.y * second.x;

        private static float SegmentDistanceSquared(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 segment = end - start;
            float progress = Mathf.Clamp01(Vector2.Dot(point - start, segment) / segment.sqrMagnitude);
            return (point - (start + segment * progress)).sqrMagnitude;
        }
    }
}
