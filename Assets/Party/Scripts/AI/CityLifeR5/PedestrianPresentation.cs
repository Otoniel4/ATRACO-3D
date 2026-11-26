using UnityEngine;

namespace Alarma.AI.CityLife
{
    public sealed class PedestrianPresentation : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private GameObject bag;
        // Giro de la bolsa respecto del cuerpo en la pose de reposo, cuando cuelga bien de la mano.
        [SerializeField] private Quaternion bagRest = Quaternion.identity;
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int Rate = Animator.StringToHash("WalkRate");
        private static readonly int Browse = Animator.StringToHash("Browse");
        private static readonly int Carry = Animator.StringToHash("Carry");
        public void Configure(Animator target, GameObject shoppingBag)
        {
            animator = target; bag = shoppingBag;
            if (animator != null) animator.applyRootMotion = false;
            if (bag != null) bagRest = Quaternion.Inverse(transform.rotation) * bag.transform.rotation;
        }
        public void WalkOnly(float speed) => WalkOnly(speed, false);

        public void WalkOnly(float speed, bool turning)
        {
            if (bag != null) bag.SetActive(false);
            if (animator == null) return;
            bool moving = speed > .08f;
            float blend = moving ? 1.6f : turning ? .68f : 0f;
            animator.SetFloat(Speed, blend);
            animator.speed = moving ? speed / 1.6f : turning ? .74f : 1f;
            animator.SetFloat(Rate, speed);
            animator.SetBool(Browse, false);
            animator.SetBool(Carry, false);
        }
        public void Refresh(PedestrianRoutine routine, float speed, bool showBag = true, bool smoothLocomotion = false)
        {
            if (bag != null) bag.SetActive(routine.HoldingBag && showBag);
            if (animator == null) return;
            float animationSpeed = routine.Interaction ? 0f : speed;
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
        // La bolsa cuelga del agarre de la mano. Algunos clips (como Idle) la animan hacia la espalda, así que después
        // del Animator se vuelve a colocar en la palma con el giro que tenía colgando en reposo.
        private void LateUpdate()
        {
            if (bag == null || !bag.activeSelf || bag.transform.parent == null) return;
            bag.transform.SetPositionAndRotation(bag.transform.parent.position, transform.rotation * bagRest);
        }
        public void ResetView() { if (bag != null) bag.SetActive(false); if (animator != null && animator.gameObject.activeInHierarchy) { animator.speed=1;animator.Rebind(); animator.Update(0); } }
    }
}
