using UnityEngine;
using Alarma.AI.CityLife;
using Alarma.Player.Items;

namespace Alarma.City.Playtest
{
    // Postura agachada del jugador, según ReviewPlayerMotor.CrouchBlend. Baja la cadera y la echa un poco atrás,
    // inclina el torso, endereza la cabeza y dobla cada pierna con IK de dos huesos (TwoBoneIk) hasta el tobillo que
    // dejó la animación. Así camina agachado sin que los pies se hundan ni se estiren los huesos. La cámara baja con él.
    // Corre después de copiar la pose (ReviewHumanoidVisual, orden 70) y antes de la inclinación y las manos (95+).
    // Devuelve la pose en Update para que no se acumule de un cuadro a otro.
    [DefaultExecutionOrder(75)]
    public sealed class ReviewCrouchPose : MonoBehaviour
    {
        private const float HipDrop = .40f, HipBack = .07f; // fracción del largo de la pierna y metros hacia atrás
        private const float SpineLean = 15f, ChestLean = 10f, HeadLift = 16f, KneeOut = .3f, CameraDrop = .5f;
        [SerializeField] private ReviewCharacterView rig;
        [SerializeField] private ReviewPlayerMotor motor;
        [SerializeField] private ReviewCamera view;
        private Transform hips, spine, chest, head;
        private readonly Transform[] leg = new Transform[6]; // muslo, rodilla y tobillo izquierdos; después los derechos
        private readonly Quaternion[] savedRotation = new Quaternion[9];
        private Vector3 savedHips;
        private float legLength;
        private bool posed;

        public void Configure(ReviewCharacterView character, ReviewPlayerMotor movement, ReviewCamera camera)
        {
            rig = character; motor = movement; view = camera;
        }

        private void OnEnable() { if (rig != null) rig.RigChanged += Bind; Bind(); }
        private void OnDisable() { if (rig != null) rig.RigChanged -= Bind; Restore(); if (view != null) view.Lower = 0f; }

        // Cambió el personaje: busca sus huesos y mide la pierna.
        private void Bind()
        {
            posed = false;
            hips = spine = chest = head = null;
            var root = rig != null ? rig.BodyRoot : null;
            if (root == null) return;
            Transform Bone(HumanBodyBones bone) => RigBones.Find(root, bone);
            hips = Bone(HumanBodyBones.Hips);
            spine = rig.Spine;
            chest = rig.Chest != rig.Spine ? rig.Chest : null;
            head = Bone(HumanBodyBones.Head);
            leg[0] = Bone(HumanBodyBones.LeftUpperLeg); leg[1] = Bone(HumanBodyBones.LeftLowerLeg); leg[2] = Bone(HumanBodyBones.LeftFoot);
            leg[3] = Bone(HumanBodyBones.RightUpperLeg); leg[4] = Bone(HumanBodyBones.RightLowerLeg); leg[5] = Bone(HumanBodyBones.RightFoot);
            foreach (var bone in leg) if (bone == null) { hips = null; return; }
            legLength = Vector3.Distance(leg[0].position, leg[1].position) + Vector3.Distance(leg[1].position, leg[2].position);
        }

        private void Update() => Restore();

        private void LateUpdate()
        {
            float blend = motor != null ? Mathf.SmoothStep(0f, 1f, motor.CrouchBlend) : 0f;
            // Derribado, arrestado o en una acción de cuerpo completo: manda esa animación.
            if (motor != null && (motor.Blocked || motor.HoldStill)) blend = 0f;
            if (view != null) view.Lower = CameraDrop * blend;
            if (blend <= .001f || hips == null) return;
            Save();
            Vector3 up = transform.up, forward = transform.forward, right = transform.right;
            // Los tobillos tal como los dejó la animación: ahí tienen que seguir después de bajar la cadera.
            Vector3 leftAnkle = leg[2].position, rightAnkle = leg[5].position;
            Quaternion leftFoot = leg[2].rotation, rightFoot = leg[5].rotation;

            hips.position += (-up * (HipDrop * legLength) - forward * HipBack) * blend;
            if (spine != null) spine.rotation = Quaternion.AngleAxis(SpineLean * blend, right) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(ChestLean * blend, right) * chest.rotation;
            if (head != null) head.rotation = Quaternion.AngleAxis(-HeadLift * blend, right) * head.rotation;

            // Rodillas hacia adelante y un poco afuera, como al agacharse de verdad.
            TwoBoneIk.Solve(leg[0], leg[1], leg[2], leftAnkle, forward - right * KneeOut, 1f);
            TwoBoneIk.Solve(leg[3], leg[4], leg[5], rightAnkle, forward + right * KneeOut, 1f);
            leg[2].rotation = leftFoot;
            leg[5].rotation = rightFoot;
        }

        private void Save()
        {
            savedHips = hips.localPosition;
            for (int i = 0; i < leg.Length; i++) savedRotation[i] = leg[i].localRotation;
            savedRotation[6] = spine != null ? spine.localRotation : Quaternion.identity;
            savedRotation[7] = chest != null ? chest.localRotation : Quaternion.identity;
            savedRotation[8] = head != null ? head.localRotation : Quaternion.identity;
            posed = true;
        }

        // Devuelve la pose antes de que la animación del cuadro siguiente la vuelva a escribir.
        private void Restore()
        {
            if (!posed || hips == null) return;
            posed = false;
            hips.localPosition = savedHips;
            for (int i = 0; i < leg.Length; i++) leg[i].localRotation = savedRotation[i];
            if (spine != null) spine.localRotation = savedRotation[6];
            if (chest != null) chest.localRotation = savedRotation[7];
            if (head != null) head.localRotation = savedRotation[8];
        }
    }
}
