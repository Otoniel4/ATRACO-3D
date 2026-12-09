using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Player.Items;

namespace Alarma.Animation
{
    // Único componente que cambia el Animator para la postura con armas: escribe «Arma» (qué clip) y sube o baja el
    // peso de la capa «Armas». Al correr la postura se suelta (el arma va baja y pegada al cuerpo, HoldPoseLibrary).
    [DefaultExecutionOrder(82)]
    public sealed class WeaponPostureAnimator : MonoBehaviour
    {
        private const float BlendSeconds = .18f;
        // Peso total: con menos, el balanceo de brazos de la marcha se cuela y los brazos van y vienen con el arma.
        private const float MaxWeight = 1f;
        private const float RunFrom = 3f, RunTo = 4.5f;  // m/s: entre estas velocidades la postura se suelta
        private static readonly int PostureId = Animator.StringToHash(WeaponAnimation.Parameter);
        private static readonly int TimeId = Animator.StringToHash(WeaponAnimation.TimeParameter);
        [SerializeField, Tooltip("Componente que implementa IWeaponPosture.")] private MonoBehaviour postureSource;
        [SerializeField, Tooltip("Componente que implementa ICharacterAnimator.")] private MonoBehaviour bodySource;
        private IWeaponPosture weapon;
        private ICharacterAnimator body;
        private Animator animator;
        private int layer = -1;
        private float weight, speed;
        private Vector3 lastPosition;

        public void Configure(IWeaponPosture holder, ICharacterAnimator character)
        {
            postureSource = holder as MonoBehaviour; bodySource = character as MonoBehaviour;
        }

        private void Start()
        {
            weapon = postureSource as IWeaponPosture;
            body = bodySource as ICharacterAnimator;
            if (weapon == null || body == null)
            {
                Debug.LogWarning("La postura con armas no tiene a quién seguir: usa Alarma > Crear y probar juego.", this);
                enabled = false;
                return;
            }
            lastPosition = transform.position;
            body.RigChanged += Bind;
            Bind();
        }

        private void OnDestroy() { if (body != null) body.RigChanged -= Bind; }

        private void Bind()
        {
            animator = body.Animator;
            weight = 0f;
            layer = animator != null ? animator.GetLayerIndex(WeaponAnimation.Layer) : -1;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || animator == null || layer < 0) return;
            Vector3 moved = transform.position - lastPosition;
            moved.y = 0f;
            lastPosition = transform.position;
            speed = Mathf.Lerp(speed, moved.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
            WeaponPosture posture = weapon.Posture;
            if (posture != WeaponPosture.None) animator.SetInteger(PostureId, (int)posture);
            if (WeaponAnimation.IsTimed(posture)) animator.SetFloat(TimeId, weapon.PostureTime);
            // Apuntar, recargar y sacar el arma no se sueltan al correr.
            bool aiming = posture is WeaponPosture.PistolAim or WeaponPosture.LongAim || WeaponAnimation.IsTimed(posture);
            float running = aiming ? 0f : Mathf.InverseLerp(RunFrom, RunTo, speed);
            float target = posture != WeaponPosture.None ? MaxWeight * (1f - running) : 0f;
            weight = Mathf.MoveTowards(weight, target, dt / BlendSeconds);
            animator.SetLayerWeight(layer, weight);
        }
    }
}
