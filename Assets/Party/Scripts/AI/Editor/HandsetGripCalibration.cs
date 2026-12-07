using System;
using System.Linq;
using Alarma.AI.CityLife;
using UnityEngine;

namespace Alarma.AI.Editor
{
    internal static class HandsetGripCalibration
    {
        private const float HalfWidth = .0387f, HalfHeight = .076f, BackDepth = .0076f, SkinGap = .001f;

        internal static Pose Fit(Animator avatar, Transform wrist, HandPose pose, float alongOffset, float slant)
        {
            var palm = RigBones.PalmPose(wrist);
            var joints = RigBones.HandJoints(wrist, false);
            Vector3 along = palm.rotation * Vector3.forward;
            Vector3 normal = palm.rotation * Vector3.up;
            Vector3 thumbSide = Vector3.ProjectOnPlane(joints(0, 0).position - joints(2, 0).position, along);
            thumbSide = Vector3.ProjectOnPlane(thumbSide, normal).normalized;
            Vector3 origin = palm.position + (.037f + alongOffset) * along - .016f * thumbSide;
            Quaternion orientation = Quaternion.LookRotation(normal, along + .364f * thumbSide)
                * Quaternion.AngleAxis(slant, Vector3.forward);
            var skin = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            var skinned = new Mesh();
            var fingers = new CommerceFingerPose(wrist);
            try
            {
                // Ajusta la carcasa a la piel con la misma flexión que se usa en Play.
                fingers.ApplyAuthored(1f, pose, 1f);
                skin.BakeMesh(skinned);
                var weights = skin.sharedMesh.boneWeights;
                if (weights.Length != skinned.vertexCount)
                    throw new InvalidOperationException($"{avatar.name}: los pesos de la mano no coinciden con la malla.");
                var hand = skin.bones.Select(bone => bone && (bone == wrist || bone.IsChildOf(wrist))).ToArray();
                Quaternion inverse = Quaternion.Inverse(orientation);
                var vertices = skinned.vertices.Select(vertex => inverse * (skin.transform.TransformPoint(vertex) - origin)).ToArray();
                bool IsHand(BoneWeight w) => (hand[w.boneIndex0] ? w.weight0 : 0f) + (hand[w.boneIndex1] ? w.weight1 : 0f)
                    + (hand[w.boneIndex2] ? w.weight2 : 0f) + (hand[w.boneIndex3] ? w.weight3 : 0f) > .1f;
                var belongs = weights.Select(IsHand).ToArray();
                var triangles = skinned.triangles;
                var clipped = new Vector3[8];
                var scratch = new Vector3[8];
                float depth = float.NegativeInfinity;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    if (!belongs[a] && !belongs[b] && !belongs[c]) continue;
                    Vector3 p = vertices[a], q = vertices[b], r = vertices[c];
                    Vector3 min = Vector3.Min(p, Vector3.Min(q, r));
                    Vector3 max = Vector3.Max(p, Vector3.Max(q, r));
                    if (min.x > HalfWidth || max.x < -HalfWidth || min.y > HalfHeight || max.y < -HalfHeight) continue;
                    clipped[0] = p;
                    clipped[1] = q;
                    clipped[2] = r;
                    int count = Clip(clipped, scratch, 3, 0, -HalfWidth, 1f);
                    count = Clip(scratch, clipped, count, 0, HalfWidth, -1f);
                    count = Clip(clipped, scratch, count, 1, -HalfHeight, 1f);
                    count = Clip(scratch, clipped, count, 1, HalfHeight, -1f);
                    for (int j = 0; j < count; j++) depth = Mathf.Max(depth, clipped[j].z);
                }
                if (!float.IsFinite(depth)) throw new InvalidOperationException($"{avatar.name}: la mano queda fuera del celular.");
                Vector3 center = origin + normal * (depth + BackDepth + SkinGap);
                return new Pose(wrist.InverseTransformPoint(center), Quaternion.Inverse(wrist.rotation) * orientation);
            }
            finally
            {
                fingers.Restore();
                UnityEngine.Object.DestroyImmediate(skinned);
            }
        }

        // Solo cuenta la piel dentro de la silueta de la carcasa. Un dedo al costado no separa el teléfono de la palma.
        private static int Clip(Vector3[] input, Vector3[] output, int count, int axis, float edge, float sign)
        {
            if (count == 0) return 0;
            int written = 0;
            Vector3 previous = input[count - 1];
            for (int i = 0; i < count; i++)
            {
                Vector3 point = input[i];
                float before = (previous[axis] - edge) * sign;
                float after = (point[axis] - edge) * sign;
                if ((before < 0f) != (after < 0f)) output[written++] = Vector3.Lerp(previous, point, before / (before - after));
                if (after >= 0f) output[written++] = point;
                previous = point;
            }
            return written;
        }
    }
}
