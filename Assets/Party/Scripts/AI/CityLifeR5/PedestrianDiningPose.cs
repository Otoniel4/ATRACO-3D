using System.Linq;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    [DefaultExecutionOrder(80)]
    internal sealed class PedestrianDiningPose : MonoBehaviour
    {
        private Transform visual, hips, head;
        private Leg left, right;
        private ShopDiningSeat seat;
        private float weight;
        private Vector3 originalVisual;
        private bool posed;
        private CapsuleCollider capsule;
        private Vector3 capsuleCenter;
        private float capsuleHeight;
        private bool capsuleAltered;

        internal void Blend(ShopDiningSeat target, float amount)
        {
            seat = target;
            weight = amount;
            if (amount <= 0f)
            {
                Restore();
                RestoreCapsule();
            }
        }

        internal Vector3 Mouth(Transform cushion)
        {
            Vector3 headPoint = head != null ? head.position : cushion.position + cushion.up * .80f;
            return headPoint + cushion.forward * .080f - cushion.up * .065f;
        }

        private void Awake()
        {
            var bones = GetComponentsInChildren<Transform>(true);
            capsule = GetComponent<CapsuleCollider>();
            Transform Bone(HumanBodyBones human, string name)
                => RigBones.Find(transform, human) ?? bones.FirstOrDefault(bone => bone.name == name);
            hips = Bone(HumanBodyBones.Hips, "Hips");
            head = Bone(HumanBodyBones.Head, "Head");
            left = new Leg(Bone(HumanBodyBones.LeftUpperLeg, "UpperLeg.L"), Bone(HumanBodyBones.LeftLowerLeg, "LowerLeg.L"),
                Bone(HumanBodyBones.LeftFoot, "Foot.L"));
            right = new Leg(Bone(HumanBodyBones.RightUpperLeg, "UpperLeg.R"), Bone(HumanBodyBones.RightLowerLeg, "LowerLeg.R"),
                Bone(HumanBodyBones.RightFoot, "Foot.R"));
            // El archivo del elenco tiene cadera y muslos en ramas distintas de la misma armadura.
            // El desplazamiento pertenece al modelo animado completo.
            visual = hips;
            while (visual != null && visual.parent != transform) visual = visual.parent;
        }

        private void Update() => Restore();

        private void LateUpdate()
        {
            if (seat == null || weight <= 0f || visual == null || !left.Available || !right.Available) return;
            posed = true;
            originalVisual = visual.localPosition;
            left.Capture();
            right.Capture();

            Transform cushion = seat.Seat;
            Vector3 seatedHip = cushion.position + cushion.up * .10f;
            Vector3 offset = seatedHip - hips.position;
            float across = CounterChoreography.Blend(Mathf.InverseLerp(0f, .76f, weight));
            float down = CounterChoreography.Blend(Mathf.InverseLerp(.34f, 1f, weight));
            visual.position += new Vector3(offset.x * across, offset.y * down, offset.z * across);
            MoveCapsule(hips.position, down);
            left.Sit(cushion, hips.position, seat.Approach.position.y, weight);
            right.Sit(cushion, hips.position, seat.Approach.position.y, weight);
        }

        private void Restore()
        {
            if (!posed) return;
            visual.localPosition = originalVisual;
            left.Restore();
            right.Restore();
            posed = false;
        }

        private void MoveCapsule(Vector3 seatedHip, float down)
        {
            if (capsule == null) return;
            if (!capsuleAltered)
            {
                capsuleCenter = capsule.center;
                capsuleHeight = capsule.height;
                capsuleAltered = true;
            }
            Vector3 center = transform.InverseTransformPoint(seatedHip);
            float height = Mathf.Lerp(capsuleHeight, capsuleHeight * .76f, down);
            capsule.height = height;
            capsule.center = new Vector3(center.x, capsuleCenter.y - (capsuleHeight - height) * .5f, center.z);
        }

        private void RestoreCapsule()
        {
            if (!capsuleAltered) return;
            capsule.center = capsuleCenter;
            capsule.height = capsuleHeight;
            capsuleAltered = false;
        }

        private void OnDisable()
        {
            Restore();
            Blend(null, 0f);
        }

        private sealed class Leg
        {
            private readonly Transform thigh, shin, foot;
            private Quaternion thighRest, shinRest, footRest, ankleRotation;
            private Vector3 ankle, shinRestPosition, footRestPosition;

            internal Leg(Transform thigh, Transform shin, Transform foot)
            {
                this.thigh = thigh;
                this.shin = shin;
                this.foot = foot;
            }

            internal bool Available => thigh != null && shin != null && foot != null;

            internal void Capture()
            {
                thighRest = thigh.localRotation;
                shinRest = shin.localRotation;
                footRest = foot.localRotation;
                shinRestPosition = shin.localPosition;
                footRestPosition = foot.localPosition;
                ankleRotation = foot.rotation;
                ankle = foot.position;
            }

            internal void Sit(Transform seat, Vector3 pelvis, float floor, float blend)
            {
                float side = Mathf.Clamp(Vector3.Dot(thigh.position - pelvis, seat.right), -.16f, .16f);
                Vector3 underKnee = seat.position + seat.forward * .34f + seat.right * side;
                underKnee.y = floor + Mathf.Clamp(ankle.y - floor, .035f, .15f);
                float step = side < 0f ? Mathf.InverseLerp(.04f, .65f, blend) : Mathf.InverseLerp(.30f, .98f, blend);
                Vector3 target = Vector3.Lerp(ankle, underKnee, CounterChoreography.Blend(step));
                target.y += Mathf.Sin(step * Mathf.PI) * .085f;
                float upper = Vector3.Distance(thigh.position, shin.position);
                float lower = Vector3.Distance(shin.position, foot.position);
                Vector3 shinDirection = shin.InverseTransformDirection(foot.position - shin.position);
                Vector3 delta = target - thigh.position;
                float length = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
                Vector3 axis = delta.normalized;
                float projection = (upper * upper - lower * lower + length * length) / (2f * length);
                float bend = Mathf.Sqrt(Mathf.Max(0f, upper * upper - projection * projection));
                Vector3 knee = thigh.position + axis * projection + Vector3.ProjectOnPlane(seat.forward, axis).normalized * bend;
                thigh.rotation = Quaternion.FromToRotation(shin.position - thigh.position, knee - thigh.position) * thigh.rotation;
                Vector3 end = thigh.position + axis * length;
                // Algunos tobillos del FBX cuelgan de Root. Cada articulación conserva su destino de forma explícita.
                shin.SetPositionAndRotation(knee, Quaternion.FromToRotation(shin.TransformDirection(shinDirection), end - knee) * shin.rotation);
                foot.SetPositionAndRotation(end, ankleRotation);
            }

            internal void Restore()
            {
                thigh.localRotation = thighRest;
                shin.localRotation = shinRest;
                shin.localPosition = shinRestPosition;
                foot.localRotation = footRest;
                foot.localPosition = footRestPosition;
            }
        }
    }
}
