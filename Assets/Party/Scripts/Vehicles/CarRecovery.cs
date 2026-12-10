using UnityEngine;

namespace Alarma.Vehicles
{
    // Red de seguridad del auto tomado: si queda volcado o por debajo del nivel de la calle (en el agua, en un hueco)
    // durante unos segundos, vuelve al último lugar donde estuvo derecho y con las cuatro ruedas en el piso.
    // Solo mira el estado del auto; no sabe nada del mapa ni de quién maneja.
    [RequireComponent(typeof(DrivableCar), typeof(Rigidbody))]
    public sealed class CarRecovery : MonoBehaviour
    {
        private const int Samples = 8;
        [SerializeField, Min(.5f), Tooltip("Segundos atrapado antes de volver.")] private float stuckSeconds = 3f;
        [SerializeField, Tooltip("Altura mínima del auto sano: la calle está a 0 m y el agua del río a -0,9 m.")] private float lowestY = -.3f;
        [SerializeField, Min(.1f), Tooltip("Cada cuánto se guarda un lugar seguro.")] private float sampleSeconds = .5f;

        private readonly Pose[] safe = new Pose[Samples];
        private DrivableCar car;
        private Rigidbody body;
        private WheelCollider[] wheels;
        private int count, next;
        private float sampleAt, stuckFor;

        private void Awake()
        {
            car = GetComponent<DrivableCar>();
            body = GetComponent<Rigidbody>();
        }

        private void FixedUpdate()
        {
            if (!car.Taken)
            {
                count = 0;
                stuckFor = 0f;
                return;
            }
            // Las ruedas físicas las crea DrivableCar al tomarlo.
            if (wheels == null || wheels.Length == 0) wheels = GetComponentsInChildren<WheelCollider>(false);
            bool upright = Vector3.Dot(transform.up, Vector3.up) > .6f;
            bool low = body.position.y < lowestY;
            if (!upright || low)
            {
                stuckFor += Time.fixedDeltaTime;
                if (stuckFor >= stuckSeconds && count > 0) Recover();
                return;
            }
            stuckFor = 0f;
            if (Time.time >= sampleAt && Grounded())
            {
                safe[next] = new Pose(body.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
                next = (next + 1) % Samples;
                count = Mathf.Min(count + 1, Samples);
                sampleAt = Time.time + sampleSeconds;
            }
        }

        private bool Grounded()
        {
            if (wheels == null || wheels.Length == 0) return false;
            foreach (var wheel in wheels)
                if (!wheel.enabled || !wheel.isGrounded) return false;
            return true;
        }

        // El más viejo de los guardados: unos segundos antes, lejos del borde por donde cayó.
        private void Recover()
        {
            var pose = safe[count < Samples ? 0 : next];
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = pose.position + Vector3.up * .4f;
            body.rotation = pose.rotation;
            transform.SetPositionAndRotation(body.position, body.rotation);
            count = 0;
            next = 0;
            stuckFor = 0f;
            sampleAt = Time.time + 1f;
        }
    }
}
