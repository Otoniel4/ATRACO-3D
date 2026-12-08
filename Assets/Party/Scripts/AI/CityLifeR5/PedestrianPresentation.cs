using UnityEngine;

namespace Alarma.AI.CityLife
{
    public sealed class PedestrianPresentation : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private GameObject bag;
        [SerializeField] private CivilianLocomotion nativeWalk;
        private Vector3 previousPosition;
        private int walkRequestFrame = -1;
        private bool requestsWalk, walkBlending;
        private float requestedSpeed;
        // Giro de la bolsa respecto del cuerpo en la pose de reposo, cuando cuelga bien de la mano.
        [SerializeField] private Quaternion bagRest = Quaternion.identity;
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int Rate = Animator.StringToHash("WalkRate");
        private static readonly int Browse = Animator.StringToHash("Browse");
        private static readonly int Carry = Animator.StringToHash("Carry");
        public bool UsesNativeWalk => nativeWalk != null;
        private const float RunFrom = 2.6f; // desde esta velocidad (m/s) corre en vez de caminar

        public void Configure(Animator target, GameObject shoppingBag) => Configure(target, shoppingBag, null);

        public void Configure(Animator target, GameObject shoppingBag, CivilianLocomotion walk)
        {
            animator = target; bag = shoppingBag;
            nativeWalk = walk;
            if (animator != null) animator.applyRootMotion = false;
            if (bag != null) bagRest = Quaternion.Inverse(transform.rotation) * bag.transform.rotation;
        }
        public void WalkOnly(float speed) => WalkOnly(speed, false);

        public void WalkOnly(float speed, bool turning)
        {
            if (bag != null) bag.SetActive(false);
            if (SetNativeWalk(speed)) return;
            if (animator == null || !animator.isActiveAndEnabled) return;
            bool moving = speed > .08f, running = speed > RunFrom;
            // Rápido (huir) usa el clip de correr del Blend Tree (umbral 3,6 m/s), no el de caminar acelerado.
            float gait = running ? 3.6f : 1.6f;
            float blend = moving ? gait : turning ? .68f : 0f;
            animator.SetFloat(Speed, blend);
            animator.speed = moving ? speed / gait : turning ? .74f : 1f;
            animator.SetFloat(Rate, speed);
            animator.SetBool(Browse, false);
            animator.SetBool(Carry, false);
        }
        public void Refresh(PedestrianRoutine routine, float speed, bool showBag = true, bool smoothLocomotion = false)
        {
            if (bag != null) bag.SetActive(routine.HoldingBag && showBag);
            float animationSpeed = routine.Interaction ? 0f : speed;
            if (SetNativeWalk(routine.AtTable ? 0f : animationSpeed)) return;
            if (animator == null || !animator.isActiveAndEnabled) return;
            float motion = animationSpeed > .08f ? 1.6f : 0f;
            if (smoothLocomotion) animator.SetFloat(Speed, motion, .14f, Time.deltaTime);
            else animator.SetFloat(Speed, motion);
            animator.speed=animationSpeed>.08f?animationSpeed/1.6f:1;animator.SetFloat(Rate,animationSpeed);
            // Los clips de zancada (Browse, Pay) no se usan mientras el alcance mueve el cuerpo: al tomar el producto y en
            // todo el mostrador la persona queda parada (Idle) y PedestrianReach inclina el tronco y lleva la mano. Sumar
            // las dos cosas dejaba las piernas abiertas dentro del mueble y el torso doblado dos veces.
            // Mirar una vitrina no usa el clip de manipular. La rutina orienta al cliente hacia lo que mira.
            animator.SetBool(Browse, false);
            // Con la bolsa colgando usa el estado de llevar; con un producto en la mano camina con el clip normal y la mano
            // la sostiene el alcance (el clip viejo de llevar daba zancadas de un metro).
            animator.SetBool(Carry, routine.Carrying && routine.HoldingBag && showBag);
        }
        private bool SetNativeWalk(float speed)
        {
            if (!nativeWalk) return false;
            walkRequestFrame = Time.frameCount;
            requestsWalk = speed > .08f;
            requestedSpeed = speed;
            return true;
        }

        private void OnEnable()
        {
            previousPosition = transform.position;
            walkRequestFrame = -1;
        }

        private void OnDisable()
        {
            if (walkBlending && nativeWalk) nativeWalk.SampleIdle();
            walkBlending = false;
        }

        private void LateUpdate()
        {
            if (nativeWalk)
            {
                Vector3 current = transform.position;
                Vector3 displacement = current - previousPosition;
                displacement.y = 0f;
                previousPosition = current;
                bool requested = walkRequestFrame == Time.frameCount && requestsWalk;
                if (requested || walkBlending)
                {
                    // La zancada sigue el desplazamiento de este cuadro, sin contar alturas ni teletransportes.
                    // Pidió ir rápido (huye): marcha de carrera con su zancada; si no, la caminata.
                    bool running = requested && requestedSpeed > RunFrom;
                    float distance = displacement.magnitude;
                    float speed = requested && distance <= .3f && Time.deltaTime > 0f
                        ? Mathf.Min(running ? 6f : 2.2f, distance / Time.deltaTime) : 0f;
                    if (running) { nativeWalk.Travel(speed, true); walkBlending = true; }
                    else walkBlending = nativeWalk.AdvanceWalk(speed);
                }
            }
            if (bag == null || !bag.activeSelf || bag.transform.parent == null) return;
            // Conserva la bolsa en la palma después de animar al peatón.
            bag.transform.SetPositionAndRotation(bag.transform.parent.position, transform.rotation * bagRest);
        }
        public void ResetView()
        {
            if (bag != null) bag.SetActive(false);
            if (animator == null || !animator.isActiveAndEnabled) return;
            animator.speed = 1f;
            if (animator.runtimeAnimatorController != null && animator.runtimeAnimatorController.animationClips.Length > 0)
            {
                animator.Rebind();
                animator.Update(0f);
            }
        }
    }
}
