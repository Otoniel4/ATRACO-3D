using Alarma.Core.Contracts;
using UnityEngine;

namespace Alarma.Police
{
    // Lo que se ve de una patrulla: conductor y acompañante sentados, puertas delanteras, luces y sirena.
    // Asiento 0: conductor (puerta izquierda); asiento 1: acompañante (puerta derecha). Cada puerta se abre y se cierra
    // por su cuenta; al bajar un agente su figura sentada se oculta y al volver a subir (Board) aparece otra vez.
    public sealed class PolicePatrolCrew : MonoBehaviour, IVisionCone
    {
        public const int Seats = 2;
        // Cono de visión desde el parabrisas: lo ajusta y lo actualiza PolicePatrolTransport cada vez que mira.
        public float ViewRange { get; private set; } = 30f;
        public float ViewAngle { get; private set; } = 120f;
        public bool SeesTarget { get; private set; }
        internal void Watch(float range, float angle, bool sees) { ViewRange = range; ViewAngle = angle; SeesTarget = sees; }
        [SerializeField] private Transform rightDoor, rightExit, leftDoor, leftExit;
        [SerializeField] private GameObject driver, passenger;
        [SerializeField] private Renderer red, blue;
        private static AudioClip sirenClip;
        private int emission;
        private MaterialPropertyBlock lamps;
        private AudioSource siren;
        private Quaternion rightClosed, leftClosed;
        private bool flashing;
        private readonly bool[] open = new bool[Seats];
        private readonly float[] amount = new float[Seats];
        private readonly float[] closeAt = { float.PositiveInfinity, float.PositiveInfinity };

        public void Configure(Transform right, Transform passengerExit, Transform left, Transform driverExit,
            GameObject driverVisual, GameObject passengerVisual, Renderer redLight, Renderer blueLight)
        {
            rightDoor = right; rightExit = passengerExit; leftDoor = left; leftExit = driverExit;
            driver = driverVisual; passenger = passengerVisual;
            red = redLight; blue = blueLight;
        }

        private void Awake()
        {
            emission = Shader.PropertyToID("_EmissionColor");
            lamps = new MaterialPropertyBlock();
            rightClosed = rightDoor.localRotation;
            leftClosed = leftDoor.localRotation;
        }

        // Punto junto a la puerta donde queda parado el agente al bajar.
        public Transform Exit(int seat) => seat == 0 ? leftExit : rightExit;
        // Dónde está sentado el agente (la figura que se ve por la ventana).
        public Vector3 SeatPoint(int seat) => (seat == 0 ? driver : passenger).transform.position;
        public bool Occupied(int seat) => (seat == 0 ? driver : passenger).activeSelf;

        // Sale de servicio con «crew» agentes a bordo (1: solo el conductor), luces y sirena.
        public void SetDispatch(int crew)
        {
            for (int i = 0; i < Seats; i++) { open[i] = false; amount[i] = 0f; closeAt[i] = float.PositiveInfinity; }
            rightDoor.localRotation = rightClosed;
            leftDoor.localRotation = leftClosed;
            driver.SetActive(true);
            passenger.SetActive(crew >= 2);
            flashing = true;
            if (siren == null)
            {
                siren = gameObject.AddComponent<AudioSource>();
                siren.playOnAwake = false;
                siren.spatialBlend = 1f;
                siren.loop = true;
                siren.volume = .12f;
                siren.minDistance = 4f;
                siren.maxDistance = 100f;
                siren.clip = Siren();
            }
            siren.Play();
        }

        // Patrulla de ronda por la ciudad: dos agentes, luces apagadas y sin sirena.
        public void Cruise()
        {
            for (int i = 0; i < Seats; i++) { open[i] = false; amount[i] = 0f; closeAt[i] = float.PositiveInfinity; }
            rightDoor.localRotation = rightClosed;
            leftDoor.localRotation = leftClosed;
            driver.SetActive(true);
            passenger.SetActive(true);
            flashing = false;
            siren?.Stop();
        }

        // Pasa a servicio con los dos que ya van a bordo: luces y sirena.
        public void Alarm() => SetDispatch(Seats);

        // Llegó: apaga la sirena (las luces siguen) y abre las puertas de quienes van a bajar.
        public void OpenDoors()
        {
            siren?.Stop();
            for (int i = 0; i < Seats; i++) open[i] = Occupied(i);
        }

        // El agente de ese asiento empieza a bajar: su figura sentada desaparece y la puerta se cierra cuando ya salió.
        public void Leave(int seat, float closeAfter)
        {
            (seat == 0 ? driver : passenger).SetActive(false);
            closeAt[seat] = Time.time + closeAfter;
        }

        // Vuelve a subir el conductor para irse (fin del servicio).
        public void Board()
        {
            driver.SetActive(true);
            for (int i = 0; i < Seats; i++) open[i] = false;
        }

        public void EndLights() => flashing = false;

        private void LateUpdate()
        {
            for (int i = 0; i < Seats; i++)
                if (Time.time >= closeAt[i]) { open[i] = false; closeAt[i] = float.PositiveInfinity; }
            for (int i = 0; i < Seats; i++)
                amount[i] = Mathf.MoveTowards(amount[i], open[i] ? 1f : 0f, Time.deltaTime * (open[i] ? 2.8f : 1.6f));
            // La derecha abre girando hacia la derecha y la izquierda hacia la izquierda (bisagra adelante).
            Swing(leftDoor, leftClosed, Mathf.SmoothStep(0f, 58f, amount[0]));
            Swing(rightDoor, rightClosed, -Mathf.SmoothStep(0f, 58f, amount[1]));
            bool redOn = flashing && Mathf.Repeat(Time.time * 4f, 2f) < 1f;
            Lamp(red, new Color(1f, .07f, .035f), redOn ? 6f : .08f);
            Lamp(blue, new Color(.07f, .29f, 1f), flashing && !redOn ? 6f : .08f);
        }

        private static void Swing(Transform door, Quaternion closed, float angle)
        {
            if (door != null) door.localRotation = Quaternion.AngleAxis(angle, door.parent.InverseTransformDirection(Vector3.up)) * closed;
        }

        private void Lamp(Renderer lens, Color color, float level)
        {
            if (lens == null) return;
            lamps.SetColor(emission, color * level);
            lens.SetPropertyBlock(lamps);
        }

        private static AudioClip Siren()
        {
            if (sirenClip != null) return sirenClip;
            const int rate = 22050;
            var samples = new float[rate * 2];
            const float tau = Mathf.PI * 2f;
            for (int k = 0; k < samples.Length; k++)
            {
                float time = k / (float)rate;
                float phase = 690f * time - (155f / Mathf.PI) * Mathf.Sin(Mathf.PI * time);
                samples[k] = Mathf.Sin(tau * phase) * .6f + Mathf.Sin(tau * phase * 2f) * .12f;
            }
            sirenClip = AudioClip.Create("Sirena de Villa Alarma", samples.Length, 1, rate, false);
            sirenClip.SetData(samples, 0);
            return sirenClip;
        }
    }
}
