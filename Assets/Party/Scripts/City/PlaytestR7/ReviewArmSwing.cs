using UnityEngine;
using Alarma.AI.CityLife;

namespace Alarma.City.Playtest
{
    // Balanceo natural de los brazos del jugador. El clip de caminar deja los brazos casi quietos; al andar, cada brazo
    // va hacia adelante junto con la pierna contraria. La fase sale de los pies que dejó la animación (no de un reloj),
    // así nunca se desincroniza. Al correr no agrega nada (ese clip ya los balancea), y agachado o peleando tampoco: esos
    // clips (capas «Agachado» y «Combate») ya ponen los brazos. Lo que el jugador lleva en la mano (armas, bolsa,
    // herramientas) corre después (orden 90+) y manda sobre este brazo.
    // Corre después de copiar la pose (70) y rendirse (76). Devuelve la pose en Update.
    [DefaultExecutionOrder(77)]
    public sealed class ReviewArmSwing : MonoBehaviour
    {
        private const float WalkSwing = 16f, WalkElbow = 10f, ForwardElbow = 14f;
        private const float Outward = 5f, ChestTwist = 5f;
        private const float MinStride = .12f, Settle = 6f;
        [SerializeField] private ReviewCharacterView rig;
        [SerializeField] private ReviewPlayerMotor motor;
        private Transform leftFoot, rightFoot, chest;
        private Alarma.Core.Contracts.IMeleePose melee;
        private readonly Quaternion[] saved = new Quaternion[5];
        private bool posed;
        private float stride = .3f, weight, phase;

        public void Configure(ReviewCharacterView character, ReviewPlayerMotor movement) { rig = character; motor = movement; }

        private void OnEnable() { melee = GetComponent<Alarma.Core.Contracts.IMeleePose>(); if (rig != null) rig.RigChanged += Bind; Bind(); }
        private void OnDisable() { if (rig != null) rig.RigChanged -= Bind; Restore(); }

        private void Bind()
        {
            posed = false;
            var root = rig != null ? rig.BodyRoot : null;
            leftFoot = root != null ? RigBones.Find(root, HumanBodyBones.LeftFoot) : null;
            rightFoot = root != null ? RigBones.Find(root, HumanBodyBones.RightFoot) : null;
            chest = rig != null ? rig.Chest : null;
        }

        private void Update() => Restore();

        private void LateUpdate()
        {
            if (rig == null || motor == null || leftFoot == null || rightFoot == null || rig.LeftUpperArm == null || rig.RightUpperArm == null) return;
            bool fighting = melee != null && melee.Pose != Alarma.Core.Contracts.MeleePose.None;
            bool free = !motor.Blocked && !motor.HoldStill && !motor.Seated && !motor.Hoisting && !fighting && motor.CrouchBlend < .01f;
            float speed = free ? motor.Speed : 0f;
            weight = Mathf.MoveTowards(weight, free ? 1f : 0f, Time.deltaTime * Settle);
            if (weight <= .001f) return;
            float moving = Mathf.InverseLerp(.25f, 1.1f, speed);
            float run = Mathf.InverseLerp(motor.AppearanceWalkSpeed * 1.05f, motor.AppearanceWalkSpeed * 2f, speed);
            if (moving <= .001f) return;

            // Fase: cuánto adelanta el pie derecho al izquierdo, medido contra el largo de paso que se viene viendo.
            Vector3 forward = transform.forward, right = transform.right, up = transform.up;
            float ahead = Vector3.Dot(rightFoot.position - leftFoot.position, forward);
            stride = Mathf.Max(MinStride, Mathf.Lerp(stride, Mathf.Abs(ahead), Time.deltaTime * 2f), Mathf.Abs(ahead));
            phase = Mathf.Lerp(phase, Mathf.Clamp(ahead / stride, -1f, 1f), Time.deltaTime * 18f);

            // El clip de correr ya balancea los brazos con los codos doblados: el agregado se apaga al correr.
            float swing = WalkSwing * (1f - run) * moving;
            float elbow = WalkElbow * (1f - run) * moving;
            Save();
            // Brazo izquierdo adelante cuando adelanta el pie derecho (phase > 0), y al revés.
            Arm(rig.LeftUpperArm, rig.LeftLowerArm, phase, swing, elbow, -1f, forward, right, up);
            Arm(rig.RightUpperArm, rig.RightLowerArm, -phase, swing, elbow, 1f, forward, right, up);
            // Los hombros giran un poco al revés que la cadera, como al caminar de verdad.
            if (chest != null) chest.rotation = Quaternion.AngleAxis(-ChestTwist * phase * moving * weight, up) * chest.rotation;
        }

        // reach: +1 brazo adelante, -1 atrás. side: -1 izquierdo, +1 derecho.
        private void Arm(Transform upper, Transform lower, float reach, float swing, float elbow, float side, Vector3 forward, Vector3 right, Vector3 up)
        {
            // Girar con ángulo negativo sobre la derecha lleva el brazo colgado hacia adelante.
            float pitch = -reach * swing * weight;
            float spread = side * Outward * Mathf.Abs(reach) * weight;
            upper.rotation = Quaternion.AngleAxis(spread, forward) * Quaternion.AngleAxis(pitch, right) * upper.rotation;
            if (lower == null) return;
            float bend = (elbow + ForwardElbow * Mathf.Max(0f, reach) * (swing > 0f ? 1f : 0f)) * weight;
            lower.rotation = Quaternion.AngleAxis(-bend, right) * lower.rotation;
        }

        private void Save()
        {
            saved[0] = rig.LeftUpperArm.localRotation;
            saved[1] = rig.LeftLowerArm != null ? rig.LeftLowerArm.localRotation : Quaternion.identity;
            saved[2] = rig.RightUpperArm.localRotation;
            saved[3] = rig.RightLowerArm != null ? rig.RightLowerArm.localRotation : Quaternion.identity;
            saved[4] = chest != null ? chest.localRotation : Quaternion.identity;
            posed = true;
        }

        // Devuelve la pose antes de que la animación del cuadro siguiente la vuelva a escribir.
        private void Restore()
        {
            if (!posed || rig == null || rig.LeftUpperArm == null) return;
            posed = false;
            rig.LeftUpperArm.localRotation = saved[0];
            if (rig.LeftLowerArm != null) rig.LeftLowerArm.localRotation = saved[1];
            rig.RightUpperArm.localRotation = saved[2];
            if (rig.RightLowerArm != null) rig.RightLowerArm.localRotation = saved[3];
            if (chest != null) chest.localRotation = saved[4];
        }
    }
}
