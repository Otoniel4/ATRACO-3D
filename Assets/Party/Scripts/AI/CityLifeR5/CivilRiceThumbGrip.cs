using System.Collections.Generic;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    // Ajusta solo el pulgar del ensayo y comprueba su piel contra la caja y el índice.
    internal sealed class CivilRiceThumbGrip
    {
        internal const float MinimumIndexClearanceMm = 6f;
        private const float PreferredIndexClearanceMm = 9f;
        private readonly Transform[] joints;
        private readonly Quaternion[] start = new Quaternion[3];
        private readonly Quaternion[] fitted = new Quaternion[3];
        private readonly List<int> thumbSkin = new List<int>();
        private readonly List<int> padSkin = new List<int>();
        private readonly List<int> tipSkin = new List<int>();
        private readonly List<int> indexSkin = new List<int>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly SkinnedMeshRenderer skin;
        private readonly BoxCollider box;
        private readonly Mesh baked;
        private Vector3 padLocal;
        private int padVertex = -1;
        private bool fittedPose;

        public CivilRiceThumbGrip(Transform wrist, SkinnedMeshRenderer skin, BoxCollider box, Mesh baked)
        {
            this.skin = skin;
            this.box = box;
            this.baked = baked;
            var find = RigBones.HandJoints(wrist, false);
            joints = new[] { find(0, 0), find(0, 1), find(0, 2) };
            var bones = skin.bones;
            var weights = skin.sharedMesh.GetAllBoneWeights();
            var counts = skin.sharedMesh.GetBonesPerVertex();
            Transform indexMiddle = find(1, 1), indexTip = find(1, 2);
            int offset = 0;
            for (int vertex = 0; vertex < counts.Length; vertex++)
            {
                float thumb = 0f, pad = 0f, index = 0f;
                for (int i = 0; i < counts[vertex]; i++)
                {
                    var entry = weights[offset++];
                    var bone = bones[entry.boneIndex];
                    if (bone == joints[0] || bone == joints[1] || bone == joints[2]) thumb += entry.weight;
                    if (bone == joints[2]) pad += entry.weight;
                    if (bone == indexMiddle || bone == indexTip) index += entry.weight;
                }
                if (thumb > .5f) thumbSkin.Add(vertex);
                if (pad > .5f) tipSkin.Add(vertex);
                if (pad > .75f) padSkin.Add(vertex);
                if (index > .5f) indexSkin.Add(vertex);
            }
        }

        public void Fit(Vector3 inward)
        {
            fittedPose = false;
            if (padSkin.Count == 0 || indexSkin.Count == 0) return;
            for (int i = 0; i < joints.Length; i++) start[i] = joints[i].localRotation;
            Matrix4x4 toBox = SkinInBox();
            var distal = joints[2];
            // Escoge la piel de la yema en la cara palmar de la falange distal.
            float foremost = float.NegativeInfinity;
            foreach (int vertex in padSkin)
            {
                Vector3 point = skin.transform.TransformPoint(vertices[vertex]);
                float projection = Vector3.Dot(point - distal.position, inward);
                if (projection <= foremost) continue;
                foremost = projection;
                padVertex = vertex;
                padLocal = distal.InverseTransformPoint(point);
            }
            float indexTop = IndexTop(toBox);
            Vector3 half = box.size * .5f;
            Vector3 current = box.transform.InverseTransformPoint(distal.TransformPoint(padLocal)) - box.center;
            float side = Mathf.Sign(Vector3.Dot(distal.position - box.transform.TransformPoint(box.center), box.transform.right));
            float tipDrop = Mathf.Max(0f, current.y - ThumbTipBottom(toBox));
            float riseFromIndex = Mathf.Max(.027f, tipDrop + (PreferredIndexClearanceMm + 4f) * .001f);
            float y = Mathf.Clamp(indexTop + riseFromIndex, -half.y + .010f, half.y - .010f);
            float z = Mathf.Clamp(current.z, -half.z + .004f, half.z - .004f);
            float best = float.PositiveInfinity;
            foreach (float rise in new[] { 0f, .008f, .016f, .024f, -.006f })
            foreach (float along in new[] { z, half.z - .005f, -half.z + .005f })
            {
                Reset();
                Vector3 goal = box.transform.TransformPoint(box.center + new Vector3(
                    side * (half.x + .0015f), Mathf.Min(y + rise, half.y - .005f), along));
                Solve(goal);
                var sample = Measure();
                if (sample.depth > 1.5f || sample.indexClearance < 0f) continue;
                float turn = 0f;
                for (int i = 0; i < joints.Length; i++) turn += Quaternion.Angle(start[i], joints[i].localRotation);
                float missedContact = Mathf.Max(0f, sample.gap - 5f);
                float missedClearance = Mathf.Max(0f, MinimumIndexClearanceMm - sample.indexClearance);
                float score = (missedContact + missedClearance) * 16f + sample.gap
                    + Mathf.Abs(PreferredIndexClearanceMm - sample.indexClearance) * .35f + turn * .025f;
                if (score >= best) continue;
                best = score;
                fittedPose = true;
                for (int i = 0; i < joints.Length; i++) fitted[i] = joints[i].localRotation;
            }
            Reset();
        }

        public void Apply(float blend)
        {
            if (!fittedPose) return;
            for (int i = 0; i < joints.Length; i++)
                joints[i].localRotation = Quaternion.Slerp(joints[i].localRotation, fitted[i], blend);
        }

        public (float gap, float depth, float indexClearance) Measure()
        {
            if (padVertex < 0) return (-1f, -1f, -1f);
            Matrix4x4 toBox = SkinInBox();
            Vector3 half = box.size * .5f;
            float depth = 0f;
            foreach (int vertex in thumbSkin)
            {
                Vector3 p = toBox.MultiplyPoint3x4(vertices[vertex]) - box.center;
                Vector3 delta = new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)) - half;
                depth = Mathf.Max(depth, -Mathf.Max(delta.x, Mathf.Max(delta.y, delta.z)));
            }
            Vector3 pad = toBox.MultiplyPoint3x4(vertices[padVertex]) - box.center;
            Vector3 padDelta = new Vector3(Mathf.Abs(pad.x), Mathf.Abs(pad.y), Mathf.Abs(pad.z)) - half;
            float gap = Vector3.Max(padDelta, Vector3.zero).magnitude;
            // Toda la punta, incluida la uña, debe quedar por encima de la piel del índice.
            return (gap * 1000f, depth * 1000f, (ThumbTipBottom(toBox) - IndexTop(toBox)) * 1000f);
        }

        private Matrix4x4 SkinInBox()
        {
            skin.BakeMesh(baked);
            baked.GetVertices(vertices);
            return box.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
        }

        private float IndexTop(Matrix4x4 toBox)
        {
            float y = float.NegativeInfinity;
            foreach (int vertex in indexSkin) y = Mathf.Max(y, toBox.MultiplyPoint3x4(vertices[vertex]).y);
            return y - box.center.y;
        }

        private float ThumbTipBottom(Matrix4x4 toBox)
        {
            float y = float.PositiveInfinity;
            foreach (int vertex in tipSkin) y = Mathf.Min(y, toBox.MultiplyPoint3x4(vertices[vertex]).y);
            return y - box.center.y;
        }

        private void Solve(Vector3 goal)
        {
            for (int pass = 0; pass < 6; pass++)
            for (int i = 0; i < joints.Length; i++)
            {
                var joint = joints[i];
                Vector3 toPad = joints[2].TransformPoint(padLocal) - joint.position;
                Vector3 toGoal = goal - joint.position;
                Quaternion rotation = Quaternion.FromToRotation(toPad, toGoal);
                joint.rotation = Quaternion.RotateTowards(Quaternion.identity, rotation, 18f) * joint.rotation;
                joint.localRotation = Quaternion.RotateTowards(start[i], joint.localRotation, i == 0 ? 42f : 24f);
            }
        }

        private void Reset()
        {
            for (int i = 0; i < joints.Length; i++) joints[i].localRotation = start[i];
        }
    }
}
