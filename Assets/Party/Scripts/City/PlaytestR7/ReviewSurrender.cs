using UnityEngine;
using Alarma.AI.CityLife;
using Alarma.Player.Health;
using Alarma.Player.Items;

namespace Alarma.City.Playtest
{
    // Rendirse ante la policía (X): guarda el arma, se queda quieto con las manos en alto y la policía lo arresta sin
    // dispararle (PlayerHealth.Surrender). X otra vez o moverse lo levanta. La pose sube los brazos con IK de dos huesos
    // (TwoBoneIk) hasta arriba de la cabeza, con los codos hacia afuera; corre después de copiar la pose (orden 70) y
    // antes de las manos (95+). No se puede rendir manejando, en un menú, derribado o preso.
    [DefaultExecutionOrder(76)]
    public sealed class ReviewSurrender : MonoBehaviour
    {
        private const float RaiseSeconds = .35f, AboveHead = .22f, Apart = .2f, Forward = .06f;
        [SerializeField] private ReviewInput input;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private ReviewCharacterView rig;
        [SerializeField] private ReviewPlayerMotor motor;
        private Transform head;
        private float blend;

        public void Configure(ReviewInput controls, PlayerHealth life, PlayerInventory items, ReviewCharacterView character, ReviewPlayerMotor body)
        {
            input = controls; health = life; inventory = items; rig = character; motor = body;
        }

        private void OnEnable() { if (rig != null) rig.RigChanged += Bind; Bind(); }
        private void OnDisable() { if (rig != null) rig.RigChanged -= Bind; }

        private void Bind()
        {
            var root = rig != null ? rig.BodyRoot : null;
            head = root != null ? RigBones.Find(root, HumanBodyBones.Head) : null;
        }

        private void Update()
        {
            if (input == null || health == null || !input.Active) return;
            if (health.Surrendered)
            {
                // Moverse o volver a pulsar X: se levanta y sigue (la policía lo vuelve a perseguir).
                if (input.SurrenderPressed || input.Move.sqrMagnitude > .25f) health.StandUp();
                return;
            }
            if (!input.SurrenderPressed || (motor != null && motor.Seated)) return;
            if (health.Surrender() && inventory != null && inventory.Inventory != null) inventory.Inventory.Holster();
        }

        private void LateUpdate()
        {
            bool raised = health != null && health.Surrendered;
            blend = Mathf.MoveTowards(blend, raised ? 1f : 0f, Time.deltaTime / RaiseSeconds);
            if (blend <= .001f || head == null || rig == null) return;
            Vector3 up = transform.up, right = transform.right, forward = transform.forward;
            Vector3 top = head.position + up * AboveHead + forward * Forward;
            float weight = Mathf.SmoothStep(0f, 1f, blend);
            // Codos afuera y un poco abajo: brazos en «U», palmas a la vista.
            TwoBoneIk.Solve(rig.LeftUpperArm, rig.LeftLowerArm, rig.LeftPalm, top - right * Apart, -right - up * .3f, weight);
            TwoBoneIk.Solve(rig.RightUpperArm, rig.RightLowerArm, rig.RightPalm, top + right * Apart, right - up * .3f, weight);
        }
    }
}
