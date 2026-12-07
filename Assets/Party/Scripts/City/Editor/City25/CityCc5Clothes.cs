using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal static class CityCc5Clothes
    {
        private const string FitPath = CivilRiceReviewBuilder.Root + "/Civil_CC5_Prendas.json";
        private const float MinimumOffset = .00025f;
        private static readonly string[] LayerNames = { "Punk_Leather_Jacket", "Tank_top", "CC_Base_Body" };

        [Serializable]
        private sealed class Fit
        {
            public int version = 0;
            public float[] rear = Array.Empty<float>();
            public Layer[] layers = Array.Empty<Layer>();
        }

        [Serializable]
        private sealed class Layer
        {
            public string name = "";
            public float offsetZ = 0f;
            public float[] height = Array.Empty<float>();
            public float[] side = Array.Empty<float>();
        }

        public static void Apply(GameObject actor, Animator animator)
        {
            if (!File.Exists(FitPath))
                throw new FileNotFoundException("Falta el ajuste local de la ropa CC5.", FitPath);
            var fit = JsonUtility.FromJson<Fit>(File.ReadAllText(FitPath));
            if (fit == null || fit.version != 2 || fit.rear.Length != 2 || !IsOrdered(fit.rear)
                || !fit.layers.Select(layer => layer.name).SequenceEqual(LayerNames)
                || fit.layers.Any(layer => !float.IsFinite(layer.offsetZ) || Mathf.Abs(layer.offsetZ) < MinimumOffset
                    || layer.height.Length != 4 || !IsOrdered(layer.height)
                    || (layer.side.Length != 0 && layer.side.Length != 2 && layer.side.Length != 4)
                    || !IsOrdered(layer.side)))
                throw new InvalidOperationException("Los ajustes de ropa del CC5 están incompletos.");

            var renderers = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var neutral = animator.avatar.humanDescription.skeleton.ToDictionary(bone => bone.name);
            var transforms = actor.GetComponentsInChildren<Transform>(true)
                .Where(bone => neutral.ContainsKey(bone.name) && (bone.name.StartsWith("CC_Base_", StringComparison.Ordinal)
                    || LayerNames.Contains(bone.name)))
                .ToArray();
            var saved = transforms.Select(bone => (bone.localPosition, bone.localRotation)).ToArray();
            var fitted = new List<(SkinnedMeshRenderer renderer, Mesh mesh)>();
            try
            {
                foreach (var bone in transforms)
                {
                    var rest = neutral[bone.name];
                    bone.SetLocalPositionAndRotation(rest.position, rest.rotation);
                }

                foreach (var layer in fit.layers)
                {
                    var renderer = renderers.SingleOrDefault(item => item.name == layer.name)
                        ?? throw new InvalidOperationException("No se encontró la capa CC5 " + layer.name + ".");
                    fitted.Add((renderer, FitMesh(actor.transform, renderer, layer, fit.rear)));
                }

                foreach (var (renderer, mesh) in fitted)
                {
                    string path = CivilRiceReviewBuilder.Root + "/Malla_CC5_" + renderer.name + ".asset";
                    var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (savedMesh == null)
                    {
                        AssetDatabase.CreateAsset(mesh, path);
                        savedMesh = mesh;
                    }
                    else
                    {
                        EditorUtility.CopySerialized(mesh, savedMesh);
                        EditorUtility.SetDirty(savedMesh);
                    }
                    renderer.sharedMesh = savedMesh;
                }
            }
            finally
            {
                foreach (var (_, mesh) in fitted)
                    if (!AssetDatabase.Contains(mesh)) UnityEngine.Object.DestroyImmediate(mesh);
                for (int i = 0; i < transforms.Length; i++)
                    transforms[i].SetLocalPositionAndRotation(saved[i].localPosition, saved[i].localRotation);
            }
        }

        private static Mesh FitMesh(Transform actor, SkinnedMeshRenderer renderer, Layer layer, float[] rear)
        {
            var original = renderer.sharedMesh;
            if (original == null || !original.isReadable)
                throw new InvalidOperationException("La malla " + layer.name + " debe ser legible para aplicar el ajuste.");
            var mesh = UnityEngine.Object.Instantiate(original);
            mesh.name = layer.name + " ajustada";
            var snapshot = new Mesh();
            bool ready = false;
            try
            {
                var toActor = actor.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                renderer.BakeMesh(snapshot, true);
                var reference = snapshot.vertices;
                var transforms = renderer.bones;
                var bindposes = original.bindposes;
                if (transforms.Length != bindposes.Length || reference.Length != original.vertexCount)
                    throw new InvalidOperationException("La malla " + layer.name + " perdió su enlace con el esqueleto.");
                var matrices = new Matrix4x4[bindposes.Length];
                for (int i = 0; i < matrices.Length; i++)
                    if (transforms[i] != null)
                        matrices[i] = actor.worldToLocalMatrix * transforms[i].localToWorldMatrix * bindposes[i];

                var counts = original.GetBonesPerVertex();
                var weights = original.GetAllBoneWeights();
                var vertices = original.vertices;
                var changes = new Dictionary<int, Vector3>();
                int offset = 0;
                float peakOffset = 0f;
                for (int vertex = 0; vertex < vertices.Length; vertex++)
                {
                    int count = counts[vertex];
                    Vector3 position = toActor.MultiplyPoint3x4(reference[vertex]);
                    // Evalúa el mismo perfil de Blender en la posición que realmente usa Unity.
                    float displacement = EvaluateOffset(layer, rear, position);
                    if (Mathf.Abs(displacement) > MinimumOffset)
                    {
                        Matrix4x4 skin = new Matrix4x4();
                        for (int influence = offset; influence < offset + count; influence++)
                        {
                            var weight = weights[influence];
                            var bone = matrices[weight.boneIndex];
                            for (int entry = 0; entry < 16; entry++)
                                skin[entry] += bone[entry] * weight.weight;
                        }
                        Vector3 delta = Vector3.forward * displacement;
                        vertices[vertex] += skin.inverse.MultiplyVector(delta);
                        changes.Add(vertex, delta);
                        peakOffset = Mathf.Max(peakOffset, Mathf.Abs(displacement));
                    }
                    offset += count;
                }

                if (peakOffset < Mathf.Abs(layer.offsetZ) * .5f)
                    throw new InvalidOperationException($"La malla {layer.name} queda fuera de la zona de ajuste en la pose de enlace.");
                mesh.vertices = vertices;
                mesh.RecalculateBounds();
                if (mesh.blendShapeCount != original.blendShapeCount)
                    throw new InvalidOperationException("El ajuste cambió las expresiones de " + layer.name + ".");

                renderer.sharedMesh = mesh;
                renderer.BakeMesh(snapshot, true);
                var result = snapshot.vertices;
                float error = changes.Max(pair => (toActor.MultiplyVector(result[pair.Key] - reference[pair.Key]) - pair.Value).magnitude);
                if (error > .003f)
                    throw new InvalidOperationException($"El ajuste de {layer.name} difiere de Blender por {error * 1000f:F1} mm.");
                Debug.Log($"[Civil CC5 mapa] Ropa {layer.name} verificada en {changes.Count} vértices.", renderer);
                ready = true;
                return mesh;
            }
            finally
            {
                renderer.sharedMesh = original;
                UnityEngine.Object.DestroyImmediate(snapshot);
                if (!ready) UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        private static float EvaluateOffset(Layer layer, float[] rear, Vector3 position)
        {
            float weight = Smooth(rear[0], rear[1], -position.z)
                * Smooth(layer.height[0], layer.height[1], position.y)
                * (1f - Smooth(layer.height[2], layer.height[3], position.y));
            float width = Mathf.Abs(position.x);
            if (layer.side.Length > 0)
                weight *= 1f - Smooth(layer.side[^2], layer.side[^1], width);
            if (layer.side.Length == 4)
                weight *= Smooth(layer.side[0], layer.side[1], width);
            return layer.offsetZ * weight;
        }

        private static float Smooth(float start, float end, float value)
            => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

        private static bool IsOrdered(float[] values)
            => values.All(float.IsFinite) && values.Zip(values.Skip(1), (left, right) => left < right).All(inOrder => inOrder);
    }
}
