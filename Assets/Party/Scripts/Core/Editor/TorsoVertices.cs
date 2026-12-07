using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Core.Editor
{
    // Cuerpo SIN los brazos. La malla de Renderpeople no es legible (no hay pesos de huesos que consultar), así que se
    // hornea dos veces: en la pose actual y con los brazos abiertos. Lo que se movió es brazo; lo que quedó quieto es
    // tronco, cuello, cabeza y piernas. Lo usan el corte del uniforme (vértices) y el choque de los brazos (superficie),
    // para que ambos midan el mismo tronco.
    public static class TorsoVertices
    {
        private const float Moved = .025f;
        private const float Spacing = .01f; // un punto de superficie cada centímetro, también dentro de polígonos grandes

        // Superficie del tronco vestido en el mundo: cada malla con piel sin sus brazos, más las piezas rígidas (chaleco,
        // cinturón, radio, linterna...) que no cuelgan de un brazo. Se muestrea el interior de cada triángulo y no solo
        // sus vértices: entre los anillos del chaleco hay polígonos de varios centímetros.
        public static List<Vector3> Gather(Animator avatar)
        {
            var points = new List<Vector3>(120000);
            var leftShoulder = avatar.GetBoneTransform(HumanBodyBones.LeftShoulder) ?? avatar.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var rightShoulder = avatar.GetBoneTransform(HumanBodyBones.RightShoulder) ?? avatar.GetBoneTransform(HumanBodyBones.RightUpperArm);
            foreach (var part in avatar.GetComponentsInChildren<Renderer>())
            {
                if (part is SkinnedMeshRenderer skin)
                {
                    var rest = new Mesh();
                    try
                    {
                        bool[] still = Still(avatar, skin, rest);
                        var world = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                        Sample(rest.vertices, rest.triangles, world, still, points);
                    }
                    finally { Object.DestroyImmediate(rest); }
                }
                else if (part is MeshRenderer && !part.transform.IsChildOf(leftShoulder) && !part.transform.IsChildOf(rightShoulder)
                         && part.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null && filter.sharedMesh.isReadable)
                    Sample(filter.sharedMesh.vertices, filter.sharedMesh.triangles, part.transform.localToWorldMatrix, null, points);
            }
            return points;
        }

        // Vértices quietos en el espacio «space» (matriz desde el mundo).
        public static List<Vector3> Read(Animator avatar, SkinnedMeshRenderer skin, Matrix4x4 space)
        {
            var rest = new Mesh();
            try
            {
                bool[] still = Still(avatar, skin, rest);
                var a = rest.vertices;
                var toSpace = space * Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                var points = new List<Vector3>(a.Length);
                for (int i = 0; i < a.Length; i++)
                    if (still[i]) points.Add(toSpace.MultiplyPoint3x4(a[i]));
                return points;
            }
            finally { Object.DestroyImmediate(rest); }
        }

        // Hornea «rest» en la pose actual y marca qué vértices no se mueven al abrir los brazos.
        private static bool[] Still(Animator avatar, SkinnedMeshRenderer skin, Mesh rest)
        {
            var raised = new Mesh();
            var leftArm = avatar.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var rightArm = avatar.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Quaternion left = leftArm.rotation, right = rightArm.rotation;
            try
            {
                skin.BakeMesh(rest, true);
                var frame = avatar.transform;
                leftArm.rotation = Quaternion.AngleAxis(-70f, frame.forward) * left;
                rightArm.rotation = Quaternion.AngleAxis(70f, frame.forward) * right;
                skin.BakeMesh(raised, true); // da igual el sentido del giro: importa qué vértices se mueven
                var a = rest.vertices;
                var b = raised.vertices;
                var still = new bool[a.Length];
                for (int i = 0; i < a.Length; i++) still[i] = (a[i] - b[i]).sqrMagnitude < Moved * Moved;
                return still;
            }
            finally
            {
                leftArm.rotation = left;
                rightArm.rotation = right;
                Object.DestroyImmediate(raised);
            }
        }

        // Puntos repartidos sobre cada triángulo (solo los de vértices quietos, si hay máscara).
        private static void Sample(Vector3[] vertices, int[] triangles, Matrix4x4 toWorld, bool[] still, List<Vector3> points)
        {
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                int i = triangles[t], j = triangles[t + 1], k = triangles[t + 2];
                if (still != null && !(still[i] && still[j] && still[k])) continue;
                Vector3 a = toWorld.MultiplyPoint3x4(vertices[i]), b = toWorld.MultiplyPoint3x4(vertices[j]), c = toWorld.MultiplyPoint3x4(vertices[k]);
                float longest = Mathf.Max(Vector3.Distance(a, b), Mathf.Max(Vector3.Distance(b, c), Vector3.Distance(c, a)));
                int steps = Mathf.Clamp(Mathf.CeilToInt(longest / Spacing), 1, 60);
                for (int u = 0; u <= steps; u++)
                    for (int v = 0; v <= steps - u; v++)
                        points.Add(a + (b - a) * (u / (float)steps) + (c - a) * (v / (float)steps));
            }
        }
    }
}
