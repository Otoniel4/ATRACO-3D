using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Alarma.AI.Reactions
{
    // Caída con física (ragdoll): al recibir un disparo o el táser, el Animator se apaga y cada parte del cuerpo cae con
    // su peso y sus articulaciones, empujada desde donde vino el golpe. Al levantarse, el cuerpo se acomoda boca arriba o
    // boca abajo, vuelve el Animator con el clip de levantarse y la pose pasa de la caída al clip sin saltos.
    // Las partes las arma el editor sobre la pose de reposo (Build), así las articulaciones nacen con el cuerpo de pie.
    [DefaultExecutionOrder(200)] // después del Animator y del resto: la mezcla al levantarse tiene la última palabra
    public sealed class NpcRagdoll : MonoBehaviour
    {
        private const float BlendSeconds = .45f;
        [SerializeField] private Animator animator;
        [SerializeField, Tooltip("Cápsula del cuerpo de pie: se apaga mientras está en el suelo.")] private Collider standing;
        [SerializeField] private Collider[] standingContacts = Array.Empty<Collider>();
        [SerializeField] private Rigidbody[] bodies = Array.Empty<Rigidbody>();
        [SerializeField] private Transform pelvis, head, chest;
        [SerializeField] private bool nativeRecovery;
        [SerializeField, Tooltip("Frente del cuerpo en ejes del pecho (para saber si cayó boca arriba).")] private Vector3 chestFront = Vector3.forward;
        private Transform[] bones = Array.Empty<Transform>();
        private Vector3[] fromPosition = Array.Empty<Vector3>();
        private Quaternion[] fromRotation = Array.Empty<Quaternion>();
        private bool[] moves = Array.Empty<bool>();
        private Pose[] idlePose;
        private Pose[] restPose = Array.Empty<Pose>();
        private bool animatorWasEnabled;
        private bool[] contactsWereEnabled = Array.Empty<bool>();
        private float blend = -1f;

        public bool Fallen { get; private set; }

        private void Awake()
        {
            bones = animator != null ? animator.GetComponentsInChildren<Transform>(true) : Array.Empty<Transform>();
            var leftFoot = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
            var rightFoot = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightFoot) : null;
            moves = bones.Select(b => b == pelvis || b == leftFoot || b == rightFoot || b.name == "Foot.L" || b.name == "Foot.R").ToArray();
            if (nativeRecovery || animator != null && animator.isHuman && animator.runtimeAnimatorController != null
                && animator.runtimeAnimatorController.animationClips.Length == 0)
                idlePose = bones.Select(b => new Pose(b.localPosition, b.localRotation)).ToArray();
            fromPosition = new Vector3[bones.Length];
            fromRotation = new Quaternion[bones.Length];
            // Pose de pie y estado inicial: Restore los devuelve cuando el cuerpo se reutiliza (reaparece).
            restPose = bones.Select(b => new Pose(b.localPosition, b.localRotation)).ToArray();
            animatorWasEnabled = animator != null && animator.enabled;
            contactsWereEnabled = standingContacts.Select(c => c != null && c.enabled).ToArray();
        }

        // Cae empujado por «impulse» en «point» (si el golpe vino de lejos, casi no empuja).
        public void Fall(Vector3 impulse, Vector3 point)
        {
            if (animator == null || bodies.Length == 0) return;
            blend = -1f;
            animator.enabled = false;
            if (standing != null) standing.enabled = false;
            foreach (var shape in standingContacts) if (shape != null) shape.enabled = false;
            foreach (var body in bodies)
            {
                body.isKinematic = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.GetComponent<Collider>().enabled = true;
            }
            var hit = bodies.OrderBy(b => (b.worldCenterOfMass - point).sqrMagnitude).First();
            hit.AddForceAtPosition(impulse, point, ForceMode.Impulse);
            Fallen = true;
        }

        // Se acomoda para levantarse: true si quedó boca arriba (elige el clip). La raíz va bajo la cadera, mirando hacia
        // donde quedarán sus pies (boca arriba) o su cabeza (boca abajo), como empiezan los clips.
        public bool BeginGetUp()
        {
            for (int i = 0; i < bones.Length; i++) { fromPosition[i] = bones[i].position; fromRotation[i] = bones[i].rotation; }
            bool faceUp = chest.TransformDirection(chestFront).y > 0f;
            foreach (var body in bodies)
            {
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;
                body.GetComponent<Collider>().enabled = false;
            }
            Vector3 along = faceUp ? pelvis.position - head.position : head.position - pelvis.position;
            along.y = 0f;
            Vector3 floor = pelvis.position;
            if (Physics.Raycast(floor + Vector3.up, Vector3.down, out var ground, 3f, ~((1 << 29) | (1 << 30) | (1 << 31)), QueryTriggerInteraction.Ignore)) floor = ground.point;
            transform.SetPositionAndRotation(new Vector3(pelvis.position.x, floor.y, pelvis.position.z),
                along.sqrMagnitude > .001f ? Quaternion.LookRotation(along) : transform.rotation);
            blend = 0f;
            Fallen = false;
            return faceUp;
        }

        // Deja el cuerpo de pie como nació, sin física: lo usa quien reaparece desde una reserva tras morir.
        public void Restore()
        {
            blend = -1f;
            foreach (var body in bodies)
            {
                if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;
                body.GetComponent<Collider>().enabled = false;
            }
            for (int i = 0; i < bones.Length && i < restPose.Length; i++)
                bones[i].SetLocalPositionAndRotation(restPose[i].position, restPose[i].rotation);
            if (animator != null) animator.enabled = animatorWasEnabled;
            if (standing != null) standing.enabled = true;
            for (int i = 0; i < standingContacts.Length && i < contactsWereEnabled.Length; i++)
                if (standingContacts[i] != null) standingContacts[i].enabled = contactsWereEnabled[i];
            Fallen = false;
        }

        // Mezcla de la pose caída (guardada en el mundo) a la del clip, de padre a hijo, en BlendSeconds.
        private void LateUpdate()
        {
            if (blend < 0f) return;
            blend += Time.deltaTime / BlendSeconds;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blend));
            if (idlePose != null)
                for (int i = 0; i < bones.Length; i++)
                {
                    if (!nativeRecovery) bones[i].SetLocalPositionAndRotation(idlePose[i].position, idlePose[i].rotation);
                    else if (bones[i] != pelvis) bones[i].localPosition = idlePose[i].position;
                }
            for (int i = 0; i < bones.Length; i++)
            {
                if (nativeRecovery ? bones[i] == pelvis : moves[i])
                    bones[i].position = Vector3.Lerp(fromPosition[i], bones[i].position, t);
                bones[i].rotation = Quaternion.Slerp(fromRotation[i], bones[i].rotation, t);
            }
            if (blend < 1f) return;
            blend = -1f;
            if (standing != null) standing.enabled = true;
        }

        // Lo llama el editor sobre la pose de reposo: una parte con peso, forma y articulación por zona del cuerpo
        // (pelvis, abdomen, pecho, cabeza, brazos, antebrazos, muslos, piernas y pies), todas quietas hasta caer.
        public void Build(Animator body, Collider capsule, Collider[] poseContacts = null)
            => Build(body, capsule, poseContacts, false);

        public void BuildNative(Animator body, Collider capsule, Collider[] poseContacts = null) => Build(body, capsule, poseContacts, true);

        private void Build(Animator body, Collider capsule, Collider[] poseContacts, bool useNativeRecovery)
        {
            animator = body; standing = capsule; standingContacts = poseContacts ?? Array.Empty<Collider>();
            nativeRecovery = useNativeRecovery;
            var hierarchy = body.GetComponentsInChildren<Transform>(true);
            Transform Bone(string name, HumanBodyBones human) => (body.isHuman ? body.GetBoneTransform(human)
                : hierarchy.FirstOrDefault(t => t.name == name))
                ?? throw new InvalidOperationException("Falta el hueso " + human + " en " + body.name);
            Vector3 right = body.transform.right;
            var parts = new List<Rigidbody>();
            Rigidbody Part(Transform t, Transform tip, float radius, float mass, Rigidbody parent, Vector2 twist, float swing, Vector3 twistAxis)
            {
                var rigid = t.gameObject.AddComponent<Rigidbody>();
                rigid.mass = mass; rigid.isKinematic = true; rigid.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                float scale = Mathf.Max(.0001f, t.lossyScale.x);
                if (tip == null)
                {
                    var ball = t.gameObject.AddComponent<SphereCollider>();
                    ball.radius = radius / scale; ball.center = t.InverseTransformDirection(Vector3.up) * (radius * .6f / scale); ball.enabled = false;
                }
                else
                {
                    Vector3 end = t.InverseTransformPoint(tip.position);
                    int axis = Mathf.Abs(end.x) > Mathf.Abs(end.y) ? (Mathf.Abs(end.x) > Mathf.Abs(end.z) ? 0 : 2) : (Mathf.Abs(end.y) > Mathf.Abs(end.z) ? 1 : 2);
                    var shape = t.gameObject.AddComponent<CapsuleCollider>();
                    shape.direction = axis; shape.center = end * .5f; shape.radius = radius / scale;
                    shape.height = Mathf.Abs(end[axis]) + 2f * radius / scale; shape.enabled = false;
                }
                if (parent != null)
                {
                    var joint = t.gameObject.AddComponent<CharacterJoint>();
                    joint.connectedBody = parent; joint.enableProjection = true;
                    joint.axis = t.InverseTransformDirection(twistAxis).normalized;
                    joint.swingAxis = t.InverseTransformDirection(Vector3.Cross(twistAxis, Vector3.up).sqrMagnitude > .01f ? Vector3.up : Vector3.forward).normalized;
                    joint.lowTwistLimit = new SoftJointLimit { limit = twist.x };
                    joint.highTwistLimit = new SoftJointLimit { limit = twist.y };
                    joint.swing1Limit = new SoftJointLimit { limit = swing };
                    joint.swing2Limit = new SoftJointLimit { limit = swing };
                }
                parts.Add(rigid);
                return rigid;
            }
            // Rodillas: doblar es girar positivo sobre el eje derecho del cuerpo; codos, negativo (regla de la mano izquierda).
            pelvis = Bone("Body", HumanBodyBones.Hips);
            var abdomen = Bone("Abdomen", HumanBodyBones.Spine);
            chest = Bone("Chest", HumanBodyBones.Chest);
            var neck = Bone("Neck", HumanBodyBones.Neck);
            head = Bone("Head", HumanBodyBones.Head);
            var hips = Part(pelvis, abdomen, .14f, 10f, null, Vector2.zero, 0f, right);
            var belly = Part(abdomen, chest, .13f, 8f, hips, new Vector2(-20f, 20f), 15f, right);
            var torso = Part(chest, neck, .15f, 10f, belly, new Vector2(-20f, 20f), 15f, right);
            Part(head, null, .11f, 4f, torso, new Vector2(-35f, 35f), 30f, right);
            foreach (bool left in new[] { true, false })
            {
                string side = left ? ".L" : ".R";
                var upperArm = Bone("UpperArm" + side, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var lowerArm = Bone("LowerArm" + side, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var wrist = Bone("Wrist" + side, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var upperLeg = Bone("UpperLeg" + side, left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                var lowerLeg = Bone("LowerLeg" + side, left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                var foot = Bone("Foot" + side, left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                var arm = Part(upperArm, lowerArm, .05f, 2f, torso, new Vector2(-60f, 60f), 75f, right);
                Part(lowerArm, wrist, .045f, 1.5f, arm, new Vector2(-130f, 5f), 10f, right);
                var thigh = Part(upperLeg, lowerLeg, .075f, 6f, hips, new Vector2(-40f, 90f), 35f, right);
                var shin = Part(lowerLeg, foot, .06f, 4f, thigh, new Vector2(-5f, 130f), 5f, right);
                Part(foot, null, .06f, 1f, shin, new Vector2(-30f, 30f), 20f, right);
            }
            bodies = parts.ToArray();
            chestFront = chest.InverseTransformDirection(body.transform.forward);
        }
    }
}
