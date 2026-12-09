using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Player.Items;

namespace Alarma.Animation
{
    // Único componente que cambia el Animator para la pelea a puño limpio. Lee la pose de IMeleePose y la escribe en
    // «Combate» (qué clip) y «CombateTiempo» (por dónde va), y sube o baja el peso de la capa «Combate». Los clips son de
    // la Universal Animation Library (CC0): Guardia, PunoJab, PunoCross, GolpePecho y GolpeCabeza.
    [DefaultExecutionOrder(82)]
    public sealed class MeleeAnimator : MonoBehaviour
    {
        private const float BlendSeconds = .12f;
        private static readonly int PoseId = Animator.StringToHash(CombatAnimation.PoseParameter);
        private static readonly int TimeId = Animator.StringToHash(CombatAnimation.TimeParameter);
        [SerializeField, Tooltip("Componente que implementa IMeleePose.")] private MonoBehaviour poseSource;
        [SerializeField, Tooltip("Componente que implementa ICharacterAnimator.")] private MonoBehaviour bodySource;
        private IMeleePose melee;
        private ICharacterAnimator body;
        private Animator animator;
        private int layer = -1;
        private float weight;

        public void Configure(IMeleePose fighter, ICharacterAnimator character)
        {
            poseSource = fighter as MonoBehaviour; bodySource = character as MonoBehaviour;
        }

        private void Start()
        {
            melee = poseSource as IMeleePose;
            body = bodySource as ICharacterAnimator;
            if (melee == null || body == null)
            {
                Debug.LogWarning("Los clips de pelea no tienen a quién seguir: usa Alarma > Crear y probar juego.", this);
                enabled = false;
                return;
            }
            body.RigChanged += Bind;
            Bind();
        }

        private void OnDestroy() { if (body != null) body.RigChanged -= Bind; }

        private void Bind()
        {
            animator = body.Animator;
            weight = 0f;
            layer = animator != null ? animator.GetLayerIndex(CombatAnimation.Layer) : -1;
            if (animator != null && layer < 0)
                Debug.LogWarning("El Animator del personaje no tiene la capa de pelea: usa Alarma > Crear y probar juego.", this);
        }

        private void Update()
        {
            if (animator == null || layer < 0) return;
            MeleePose pose = melee.Pose;
            animator.SetInteger(PoseId, (int)pose);
            animator.SetFloat(TimeId, Mathf.Clamp(melee.PoseProgress, 0f, .999f));
            weight = Mathf.MoveTowards(weight, pose != MeleePose.None ? 1f : 0f, Time.deltaTime / BlendSeconds);
            animator.SetLayerWeight(layer, weight);
        }
    }
}
