using Alarma.AI.CityLife;
using Alarma.AI.Reactions;
using UnityEngine;

namespace Alarma.AI.Security
{
    // Posturas del guardia; cada una es un estado del Animator con el mismo nombre (GuardAssets).
    public enum GuardPose { Quieto = 0, Caminar = 1, Correr = 2, Golpear = 3, LevantarseEspalda = 4, LevantarseBoca = 5, Desenfundar = 6, Enfundar = 7 }

    // Lo que se ve del guardia: su postura (único lugar que cambia el Animator, con el parámetro «Guardia», para que
    // NetworkAnimator pueda sincronizarlo) y dónde está la porra: colgada del cinturón o en la mano. Al desenfundar y
    // enfundar cambia de lugar en el instante en que la mano la toma (GrabAt), no antes.
    [DefaultExecutionOrder(80)]
    public sealed class GuardBody : MonoBehaviour
    {
        public const string Parameter = "Guardia";
        // Parte de la animación de desenfundar en que la mano llega al mango (al enfundar, el mismo instante al revés).
        public const float GrabAt = .5f;
        private static readonly int ParameterId = Animator.StringToHash(Parameter);
        [SerializeField] private Animator animator;
        [SerializeField, Tooltip("Porra en la mano (hija del agarre de la mano derecha), apagada en el puesto.")] private Transform baton;
        [SerializeField, Tooltip("Porra colgada en el aro del cinturón, visible mientras no está en la mano.")] private Transform holstered;
        [SerializeField] private CivilianLocomotion locomotion;
        [SerializeField] private CivilianLocomotion.Clip[] actions;
        [SerializeField] private NpcRagdoll ragdoll;
        [SerializeField] private GuardSettings settings;
        [SerializeField] private Transform head;
        private Vector3 previousPosition;
        private float elapsed, lookPhase;
        internal GuardPose CurrentPose { get; private set; }

        public void Configure(Animator body, Transform batonInHand) { animator = body; baton = batonInHand; }

        public void ConfigureNative(Animator body, Transform batonInHand, Transform batonOnBelt, CivilianLocomotion movement,
            CivilianLocomotion.Clip[] poses, NpcRagdoll fall, GuardSettings rules)
        {
            Configure(body, batonInHand);
            holstered = batonOnBelt;
            locomotion = movement;
            actions = poses;
            ragdoll = fall;
            settings = rules;
            head = body.GetBoneTransform(HumanBodyBones.Head);
        }

        private void OnEnable()
        {
            previousPosition = transform.position;
            lookPhase = Random.Range(0f, Mathf.PI * 2f);
        }

        public void Show(GuardPose pose)
        {
            if (locomotion)
            {
                if (CurrentPose == pose) return;
                locomotion.CaptureTransition();
                CurrentPose = pose;
                elapsed = 0f;
                return;
            }
            if (animator != null && animator.isActiveAndEnabled) animator.SetInteger(ParameterId, (int)pose);
        }

        // Al volver de la caída: el Animator se reactiva directo en la postura, sin transición (la mezcla la hace NpcRagdoll).
        public void Resume(GuardPose pose)
        {
            if (locomotion)
            {
                CurrentPose = pose;
                elapsed = 0f;
                previousPosition = transform.position;
                return;
            }
            if (animator == null) return;
            animator.enabled = true;
            animator.SetInteger(ParameterId, (int)pose);
            animator.Play(pose.ToString(), 0, 0f);
        }

        // Pone la porra en la mano o en el cinturón al instante (al morir, al volver a aparecer, en el puesto).
        public void DrawBaton(bool drawn)
        {
            if (baton != null) baton.gameObject.SetActive(drawn);
            if (holstered != null) holstered.gameObject.SetActive(!drawn);
        }

        private void LateUpdate()
        {
            if (!locomotion) return;
            Vector3 travel = transform.position - previousPosition;
            previousPosition = transform.position;
            if (ragdoll.Fallen) return;
            elapsed += Time.deltaTime;
            bool recovering = CurrentPose is GuardPose.LevantarseBoca or GuardPose.LevantarseEspalda;
            if (CurrentPose is GuardPose.Caminar or GuardPose.Correr)
            {
                travel.y = 0f;
                float speed = Time.deltaTime > 0f && travel.sqrMagnitude < .36f
                    ? Mathf.Min(6f, travel.magnitude / Time.deltaTime) : 0f;
                locomotion.Travel(speed, CurrentPose == GuardPose.Correr);
            }
            else
            {
                float duration = CurrentPose switch
                {
                    GuardPose.LevantarseBoca or GuardPose.LevantarseEspalda => settings.GetUpSeconds,
                    GuardPose.Desenfundar => settings.DrawSeconds,
                    GuardPose.Enfundar => settings.HolsterSeconds,
                    _ => settings.StrikeSeconds
                };
                float phase = CurrentPose == GuardPose.Quieto ? 0f : Mathf.Clamp01(elapsed / Mathf.Max(.2f, duration));
                locomotion.Sample(actions[(int)CurrentPose], phase);
                if (CurrentPose == GuardPose.Desenfundar && phase >= GrabAt) DrawBaton(true);
                if (CurrentPose == GuardPose.Enfundar && phase >= 1f - GrabAt) DrawBaton(false);
                if (CurrentPose == GuardPose.Quieto)
                    head.rotation = Quaternion.AngleAxis(Mathf.Sin(Time.time * .67f + lookPhase) * 24f, transform.up) * head.rotation;
            }
            if (!recovering) locomotion.BlendTransition(Mathf.SmoothStep(0f, 1f, elapsed / .15f));
        }
    }
}
