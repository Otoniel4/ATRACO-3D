using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Player.Items;

namespace Alarma.Animation
{
    // Único componente que cambia el Animator para agacharse. El peso de la capa «Agachado» sigue a ICrouchPose.CrouchBlend
    // y «AgachadoPaso» mezcla quieto y caminando; «AgachadoRitmo» ajusta el ciclo al paso real para que los pies no
    // patinen. Clips AgachadoQuieto y AgachadoCaminar de la Universal Animation Library (CC0).
    [DefaultExecutionOrder(82)]
    public sealed class CrouchAnimator : MonoBehaviour
    {
        private static readonly int WalkId = Animator.StringToHash(CrouchAnimation.WalkParameter);
        private static readonly int RateId = Animator.StringToHash(CrouchAnimation.RateParameter);
        [SerializeField, Tooltip("Componente que implementa ICrouchPose.")] private MonoBehaviour poseSource;
        [SerializeField, Tooltip("Componente que implementa ICharacterAnimator.")] private MonoBehaviour bodySource;
        private ICrouchPose crouch;
        private ICharacterAnimator body;
        private Animator animator;
        private int layer = -1;

        public void Configure(ICrouchPose pose, ICharacterAnimator character)
        {
            poseSource = pose as MonoBehaviour; bodySource = character as MonoBehaviour;
        }

        private void Start()
        {
            crouch = poseSource as ICrouchPose;
            body = bodySource as ICharacterAnimator;
            if (crouch == null || body == null)
            {
                Debug.LogWarning("Los clips de agachado no tienen a quién seguir: usa Alarma > Crear y probar juego.", this);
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
            layer = animator != null ? animator.GetLayerIndex(CrouchAnimation.Layer) : -1;
            if (animator != null && layer < 0)
                Debug.LogWarning("El Animator del personaje no tiene la capa de agachado: usa Alarma > Crear y probar juego.", this);
        }

        private void Update()
        {
            if (animator == null || layer < 0) return;
            float walk = crouch.CrouchWalk;
            animator.SetFloat(WalkId, walk, .1f, Time.deltaTime);
            animator.SetFloat(RateId, walk > .05f ? Mathf.Clamp(walk, .6f, 1.4f) : 1f);
            animator.SetLayerWeight(layer, Mathf.SmoothStep(0f, 1f, crouch.CrouchBlend));
        }
    }
}
