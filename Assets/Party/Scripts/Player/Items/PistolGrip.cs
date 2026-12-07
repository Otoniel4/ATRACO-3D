using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Player.Items
{
    // Contactos visuales del FBX de la pistola, en los ejes visibles del objeto.
    internal sealed class PistolGrip
    {
        private static readonly Vector3 RaisedRightFingers = new Vector3(0f, .24f, 1f);
        private static readonly Vector3 LowRightFingers = new Vector3(.08f, .19f, 1f);
        private static readonly Vector3 LowPalmNormal = new Vector3(-1f, .52f, 0f);
        private static readonly Vector3 LowRightOffset = new Vector3(.017f, -.018f, -.003f);
        private static readonly Vector3 RaisedRightOffset = new Vector3(.043f, .005f, .010f);
        private static readonly Vector3 DefaultLeftFingers = new Vector3(0f, -.10f, 1f).normalized;
        private static readonly Vector3 RocketboxLeftFingers = new Vector3(0f, -.24f, 1f).normalized;
        private const float RaiseDuration = .27f, LowerDuration = .22f;
        internal const float AimElbowOut = .18f;
        internal bool UseRocketboxHands { private get; set; }
        internal float SurfaceDetail { get; private set; }
        internal Vector3 LeftOffset => UseRocketboxHands ? new Vector3(-.028f, -.016f, .021f) : new Vector3(-.016f, -.010f, .006f);
        internal Vector3 LeftFingers => UseRocketboxHands ? RocketboxLeftFingers : DefaultLeftFingers;

        internal readonly struct RightHandContact
        {
            public readonly Vector3 Offset, Fingers, PalmNormal;
            public readonly float IndexCurl, FingerPadding, IndexSplay;

            public RightHandContact(Vector3 offset, Vector3 fingers, Vector3 palmNormal, float indexCurl, float fingerPadding,
                float indexSplay = 0f)
            {
                Offset = offset;
                Fingers = fingers;
                PalmNormal = palmNormal;
                IndexCurl = indexCurl;
                FingerPadding = fingerPadding;
                IndexSplay = indexSplay;
            }
        }

        internal RightHandContact RightContact(float raised)
        {
            if (!UseRocketboxHands)
                return new RightHandContact(new Vector3(.021f, .009f, .006f), RaisedRightFingers, Vector3.left, .08f, .008f);

            // Al girar la empuñadura, las falanges necesitan más holgura que en los dos extremos.
            float padding = .0065f + .012f * raised * (1f - raised);
            return new RightHandContact(Vector3.Lerp(LowRightOffset, RaisedRightOffset, raised),
                Vector3.Lerp(LowRightFingers, RaisedRightFingers, raised),
                Vector3.Lerp(LowPalmNormal, Vector3.left, raised), .56f, padding, 18f);
        }

        internal static float AdvanceRaise(float current, float target, float deltaTime)
            => Mathf.MoveTowards(current, target, deltaTime / (target >= current ? RaiseDuration : LowerDuration));

        private struct Part
        {
            public readonly Bounds Bounds;
            public readonly PropContactContour Contour;
            private readonly Matrix4x4 modelToPart;
            public Matrix4x4 WorldToPart;
            public Vector3 UnitsPerMeter;

            public Part(MeshFilter mesh, Transform item)
            {
                Bounds = mesh.sharedMesh.bounds;
                Contour = mesh.sharedMesh.isReadable && mesh.sharedMesh.vertexCount > 0
                    ? new PropContactContour(mesh.sharedMesh) : null;
                modelToPart = mesh.transform.worldToLocalMatrix * item.localToWorldMatrix;
                WorldToPart = default;
                UnitsPerMeter = default;
            }

            public void UpdateFrame(Matrix4x4 worldToModel, float detail)
            {
                WorldToPart = modelToPart * worldToModel;
                UnitsPerMeter = new Vector3(RowLength(WorldToPart, 0), RowLength(WorldToPart, 1), RowLength(WorldToPart, 2));
                if (detail > .001f) Contour?.UpdateFrame(WorldToPart, detail);
            }
        }

        private readonly Transform model;
        private readonly Part[] parts;

        public PistolGrip(Transform model)
        {
            this.model = model;
            var volumes = new List<Part>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
                if (filter.sharedMesh != null) volumes.Add(new Part(filter, model));
            parts = volumes.ToArray();
        }

        internal bool TryAimTarget(ICharacterRig rig, HandGripPose rightHand, HandGripPose leftHand,
            Quaternion orientation, RightHandContact contact, Vector3 forward, Vector3 supportOffset, out Vector3 target)
        {
            target = default;
            if (!TryContactSpace(rig, rightHand, leftHand, orientation, contact, supportOffset, out var right, out var left))
                return false;
            Vector3 origin = (rig.RightUpperArm.position + rig.LeftUpperArm.position - supportOffset) * .5f
                + Vector3.up * .035f;
            if (!TryReachInterval(origin, forward, right.center, right.reach * .93f, out var rightRange) ||
                !TryReachInterval(origin, forward, left.center, left.reach * .93f, out var leftRange))
                return false;

            float far = Mathf.Min(rightRange.y, leftRange.y);
            float near = Mathf.Max(0f, Mathf.Max(rightRange.x, leftRange.x));
            if (far <= near) return false;
            target = origin + forward * far;
            return true;
        }

        internal bool TryFitFinalContacts(ICharacterRig rig, HandGripPose rightHand, HandGripPose leftHand,
            Quaternion orientation, RightHandContact contact, Vector3 supportOffset, Vector3 preferred, out Vector3 fitted)
        {
            fitted = preferred;
            return TryContactSpace(rig, rightHand, leftHand, orientation, contact, supportOffset, out var right, out var left)
                && PropContactFit.TryNearest(preferred, right.center, right.reach * .965f,
                    left.center, left.reach * .965f, out fitted);
        }

        private bool TryContactSpace(ICharacterRig rig, HandGripPose rightHand, HandGripPose leftHand,
            Quaternion orientation, RightHandContact contact, Vector3 supportOffset,
            out (Vector3 center, float reach) right, out (Vector3 center, float reach) left)
        {
            right = left = default;
            var rightShoulder = rig.RightUpperArm;
            var leftShoulder = rig.LeftUpperArm;
            if (!rightShoulder || !leftShoulder || !rig.RightLowerArm || !rig.LeftLowerArm) return false;

            Quaternion rightWrist = rightHand.WristRotation(orientation, contact.Fingers, contact.PalmNormal);
            Quaternion leftWrist = leftHand.WristRotation(orientation, LeftFingers, Vector3.right);
            right = (rightShoulder.position + rightHand.PalmOffset(rightWrist),
                ArmLength(rightShoulder, rig.RightLowerArm, rightHand.Palm.parent));
            left = (leftShoulder.position + leftHand.PalmOffset(leftWrist) - supportOffset,
                ArmLength(leftShoulder, rig.LeftLowerArm, leftHand.Palm.parent));
            return right.reach > .001f && left.reach > .001f;
        }

        private static float ArmLength(Transform shoulder, Transform elbow, Transform wrist)
            => Vector3.Distance(shoulder.position, elbow.position) + Vector3.Distance(elbow.position, wrist.position);

        private static bool TryReachInterval(Vector3 origin, Vector3 forward, Vector3 center, float radius, out Vector2 range)
        {
            Vector3 span = center - origin;
            float along = Vector3.Dot(span, forward);
            float square = radius * radius - (span - forward * along).sqrMagnitude;
            range = default;
            if (square <= 0f) return false;
            float half = Mathf.Sqrt(square);
            range = new Vector2(along - half, along + half);
            return true;
        }

        public void UpdateFrame(float detail)
        {
            SurfaceDetail = detail;
            Matrix4x4 worldToModel = model.worldToLocalMatrix;
            for (int i = 0; i < parts.Length; i++) parts[i].UpdateFrame(worldToModel, detail);
        }

        public bool Intersects(Vector3 start, Vector3 end, float radius)
        {
            radius += .0008f * SurfaceDetail;
            foreach (var part in parts)
            {
                Vector3 localStart = part.WorldToPart.MultiplyPoint3x4(start);
                Vector3 segment = part.WorldToPart.MultiplyVector(end - start);
                var bounds = part.Bounds;
                bounds.Expand(2f * radius * part.UnitsPerMeter);
                bool overlapsBounds = bounds.Contains(localStart) || (segment.sqrMagnitude > 1e-12f &&
                    bounds.IntersectRay(new Ray(localStart, segment.normalized), out float distance) &&
                    distance >= 0f && distance <= segment.magnitude);
                if (overlapsBounds && (SurfaceDetail <= .001f || part.Contour == null ||
                    part.Contour.Intersects(localStart, segment, radius)))
                    return true;
            }
            return false;
        }

        private static float RowLength(Matrix4x4 matrix, int row)
            => new Vector3(matrix[row, 0], matrix[row, 1], matrix[row, 2]).magnitude;
    }
}
