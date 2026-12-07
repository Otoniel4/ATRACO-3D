using Alarma.AI.CityLife;
using Alarma.AI.Reactions;
using UnityEngine;

namespace Alarma.Police
{
    // Posturas del agente; cada una es un estado del Animator con el mismo nombre (PoliceAssets).
    public enum PolicePose { Quieto = 0, Caminar = 1, Correr = 2, Apuntar = 3, Esposar = 4, LevantarseEspalda = 5, LevantarseBoca = 6, Empujar = 7 }

    // Único componente que cambia el Animator del agente: pide la postura con el parámetro «Policia». Así
    // NetworkAnimator podrá sincronizarla cuando llegue la red.
    [DefaultExecutionOrder(80)]
    public sealed class PoliceAnimator : MonoBehaviour
    {
        public const string Parameter = "Policia";
        private static readonly int ParameterId = Animator.StringToHash(Parameter);
        [SerializeField] private Animator animator;
        [SerializeField] private bool hasCloseControl;
        [SerializeField] private CivilianLocomotion locomotion;
        [SerializeField] private CivilianLocomotion.Clip[] actions;
        [SerializeField] private NpcRagdoll ragdoll;
        [SerializeField] private PoliceSettings settings;
        private PolicePose current;
        private float elapsed;
        private Vector3 previousPosition;

        internal bool HasCloseControl => hasCloseControl;

        public void Configure(Animator body, bool closeControl = false)
        {
            animator = body;
            hasCloseControl = closeControl;
        }

        public void ConfigureNative(Animator body, CivilianLocomotion movement, CivilianLocomotion.Clip[] poses,
            NpcRagdoll physics, PoliceSettings rules)
        {
            Configure(body, closeControl: true);
            locomotion = movement;
            actions = poses;
            ragdoll = physics;
            settings = rules;
        }

        private void OnEnable()
        {
            previousPosition = transform.position;
            current = PolicePose.Quieto;
            elapsed = 0f;
        }

        public void Show(PolicePose pose)
        {
            if (locomotion)
            {
                if (pose == current) return;
                locomotion.CaptureTransition();
                current = pose;
                elapsed = 0f;
                return;
            }
            if (animator != null && animator.isActiveAndEnabled) animator.SetInteger(ParameterId, (int)pose);
        }

        // Al volver de la caída: el Animator se reactiva directo en la postura, sin transición (la mezcla la hace NpcRagdoll).
        public void Resume(PolicePose pose)
        {
            if (locomotion)
            {
                current = pose;
                elapsed = 0f;
                previousPosition = transform.position;
                return;
            }
            if (animator == null) return;
            animator.enabled = true;
            animator.SetInteger(ParameterId, (int)pose);
            animator.Play(pose.ToString(), 0, 0f);
        }

        private void LateUpdate()
        {
            if (!locomotion) return;
            Vector3 delta = transform.position - previousPosition;
            previousPosition = transform.position;
            if (ragdoll.Fallen) return;

            elapsed += Time.deltaTime;
            bool recovering = current is PolicePose.LevantarseEspalda or PolicePose.LevantarseBoca;
            if (current is PolicePose.Caminar or PolicePose.Correr)
            {
                delta.y = 0f;
                float speed = Time.deltaTime > 0f && delta.sqrMagnitude < .36f
                    ? Mathf.Min(6f, delta.magnitude / Time.deltaTime) : 0f;
                locomotion.Travel(speed, current == PolicePose.Correr);
            }
            else if (current == PolicePose.Quieto) locomotion.SampleIdle();
            else
            {
                float duration = current switch
                {
                    PolicePose.Empujar => Mathf.Max(.3f, settings.CloseSeconds),
                    PolicePose.Esposar => Mathf.Max(.3f, settings.ArrestSeconds),
                    _ => Mathf.Max(.01f, settings.GetUpSeconds)
                };
                var clip = actions[(int)current];
                locomotion.Sample(clip, current == PolicePose.Apuntar ? 0f : Mathf.Clamp01(elapsed / duration));
            }
            if (!recovering) locomotion.BlendTransition(Mathf.SmoothStep(0f, 1f, elapsed / .15f));
        }
    }
}
