using UnityEngine;

namespace Alarma.City.Playtest
{
    // Inclina el torso hacia adelante cuando la mano tiene que llegar lejos (inclinarse sobre el mostrador para sacar el
    // dinero del cajón). Dobla la columna y el pecho después de copiar la pose del personaje (orden 70) y antes de la
    // mano (PedestrianReach, orden 100), así el brazo sale ya desde el hombro adelantado. Sube y baja de a poco.
    [DefaultExecutionOrder(95)]
    public sealed class ReviewReachLean : MonoBehaviour
    {
        private const float MaxAngle = 42f, Speed = 2.5f; // grados de inclinación máxima y fracción por segundo
        [SerializeField] private ReviewCharacterView rig;
        private Transform spine, chest;
        private Quaternion spinePose, chestPose;
        private float wanted, current, requestedUntil;

        public ReviewReachLean ConfigureAndReturn(ReviewCharacterView character) { rig = character; return this; }

        // 0 erguido, 1 inclinado del todo. Hay que pedirlo cada cuadro: si se deja de pedir, se endereza.
        public void Request(float amount)
        {
            wanted = Mathf.Clamp01(amount);
            requestedUntil = Time.time + .1f;
        }

        private void Update() => Restore();

        private void LateUpdate()
        {
            current = Mathf.MoveTowards(current, Time.time <= requestedUntil ? wanted : 0f, Speed * Time.deltaTime);
            if (current <= .001f || rig == null || rig.Spine == null) return;
            float angle = MaxAngle * Mathf.SmoothStep(0f, 1f, current);
            Vector3 axis = transform.right; // hacia adelante: gira sobre el eje de los hombros
            spine = rig.Spine;
            spinePose = spine.localRotation;
            spine.rotation = Quaternion.AngleAxis(angle * .55f, axis) * spine.rotation;
            chest = rig.Chest != null && rig.Chest != spine ? rig.Chest : null;
            if (chest == null) return;
            chestPose = chest.localRotation;
            chest.rotation = Quaternion.AngleAxis(angle * .45f, axis) * chest.rotation;
        }

        // Devuelve la pose antes de que la animación del cuadro siguiente la vuelva a escribir.
        private void Restore()
        {
            if (chest != null) chest.localRotation = chestPose;
            if (spine != null) spine.localRotation = spinePose;
            chest = spine = null;
        }

        private void OnDisable() => Restore();
    }
}
