using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Player.Items;

namespace Alarma.Animation
{
    // Único componente que cambia el Animator para los autos. Lee el paso de quien sube (ICarRidePose) y lo escribe en los
    // parámetros «Vehiculo» (qué clip) y «VehiculoTiempo» (por dónde va el clip), y sube o baja el peso de la capa
    // «Vehículo» (todo el cuerpo). Los clips son de la Universal Animation Library (CC0): AbrirPuerta, Sentarse, Manejar y
    // Pararse. Como son parámetros, NetworkAnimator podrá mostrarlos a los demás jugadores cuando llegue la red.
    [DefaultExecutionOrder(82)]
    public sealed class CarRideAnimator : MonoBehaviour
    {
        private const float BlendSeconds = .2f;
        private static readonly int PoseId = Animator.StringToHash(CarRideAnimation.PoseParameter);
        private static readonly int TimeId = Animator.StringToHash(CarRideAnimation.TimeParameter);
        [SerializeField, Tooltip("Componente que implementa ICarRidePose.")] private MonoBehaviour rideSource;
        [SerializeField, Tooltip("Componente que implementa ICharacterAnimator.")] private MonoBehaviour bodySource;
        private ICarRidePose ride;
        private ICharacterAnimator body;
        private Animator animator;
        private int layer = -1;
        private float weight;

        public void Configure(ICarRidePose rider, ICharacterAnimator character)
        {
            rideSource = rider as MonoBehaviour; bodySource = character as MonoBehaviour;
        }

        private void Start()
        {
            ride = rideSource as ICarRidePose;
            body = bodySource as ICharacterAnimator;
            if (ride == null || body == null)
            {
                Debug.LogWarning("Los clips de autos no tienen a quién seguir: usa Alarma > Crear y probar juego.", this);
                enabled = false;
                return;
            }
            body.RigChanged += Bind;
            Bind();
        }

        private void OnDestroy() { if (body != null) body.RigChanged -= Bind; }

        // Otro cuerpo (otro rol): se busca su capa de autos.
        private void Bind()
        {
            animator = body.Animator;
            weight = 0f;
            layer = animator != null ? animator.GetLayerIndex(CarRideAnimation.Layer) : -1;
            if (animator != null && layer < 0)
                Debug.LogWarning("El Animator del personaje no tiene la capa de autos: usa Alarma > Crear y probar juego.", this);
        }

        private void Update()
        {
            if (animator == null || layer < 0) return;
            CarRidePose pose = ride.RidePose;
            animator.SetInteger(PoseId, (int)pose);
            animator.SetFloat(TimeId, Mathf.Clamp(ride.RideProgress, 0f, .999f));
            weight = Mathf.MoveTowards(weight, pose != CarRidePose.None ? 1f : 0f, Time.deltaTime / BlendSeconds);
            animator.SetLayerWeight(layer, weight);
        }
    }
}
