using UnityEngine;
using Alarma.Core.Events;
using Alarma.Vehicles;

namespace Alarma.Traffic
{
    // Pánico del conductor de un auto de tráfico: escucha el canal de ruido y, si hay un disparo o una explosión cerca,
    // le pide a TrafficCar que se apure (más rápido, sin esperar la luz). Toca la bocina, más seguido si está atascado.
    // Si queda detenido muy cerca de los disparos, a veces baja por su puerta y huye a pie (CarjackedDriver): el auto queda
    // abierto y frenado, y se puede tomar con «Subir al auto». Con red, esto corre solo en el host.
    [RequireComponent(typeof(TrafficCar))]
    public sealed class TrafficPanic : MonoBehaviour
    {
        private const float DoorSeconds = .5f, StuckSpeed = .5f;
        private static AudioClip hornClip;
        [SerializeField] private TrafficPanicSettings settings;
        [SerializeField] private NoiseChannel noise;
        private TrafficCar car;
        private DrivableCar drivable;
        private CarjackedDriver driver;
        private AudioSource horn;
        private Vector3 danger;
        private float stuck, nextHorn, hornEnds, door;
        private bool willAbandon, abandoned, opening;

        public void Configure(TrafficPanicSettings panicSettings, NoiseChannel channel)
        {
            settings = panicSettings; noise = channel;
        }

        private void Awake()
        {
            car = GetComponent<TrafficCar>();
            drivable = GetComponent<DrivableCar>();
            driver = GetComponent<CarjackedDriver>();
            horn = gameObject.AddComponent<AudioSource>();
            horn.clip = Horn();
            horn.loop = true;
            horn.playOnAwake = false;
            horn.spatialBlend = 1f;
            horn.rolloffMode = AudioRolloffMode.Linear;
            horn.minDistance = 3f;
            horn.maxDistance = 70f;
            horn.volume = .5f;
            horn.pitch = Random.Range(.85f, 1.15f); // cada auto con su bocina
        }

        private void OnEnable()
        {
            if (noise != null) noise.Raised += Heard;
            stuck = 0f; abandoned = opening = willAbandon = false;
        }

        private void OnDisable()
        {
            if (noise != null) noise.Raised -= Heard;
            if (horn != null) horn.Stop();
        }

        private void Heard(NoiseEvent heard)
        {
            if (settings == null || abandoned || !car.enabled || !heard.Reaches(transform.position)) return;
            if (heard.Kind != NoiseKind.Gunshot && heard.Kind != NoiseKind.Explosion) return;
            float reach = Mathf.Min(settings.Radius, heard.Radius);
            if ((heard.Position - transform.position).sqrMagnitude > reach * reach) return;
            if (!car.Panicked) willAbandon = Random.value < settings.AbandonChance; // se decide una vez por susto
            danger = heard.Position;
            car.Panic(settings.Seconds * Random.Range(.8f, 1.2f));
            nextHorn = Mathf.Min(nextHorn, Time.time + Random.Range(.1f, .5f));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (horn.isPlaying && Time.time >= hornEnds) horn.Stop();
            if (abandoned) { OpenDoor(dt); return; }
            if (!car.Panicked || !car.enabled) { stuck = 0f; return; }
            stuck = car.Speed < StuckSpeed ? stuck + dt : 0f;
            if (Time.time >= nextHorn)
            {
                // Atascado: bocinazos largos y seguidos; andando: alguno corto de vez en cuando.
                bool blocked = stuck > .4f;
                Honk(blocked ? Random.Range(.5f, 1.1f) : Random.Range(.15f, .3f));
                Vector2 pause = settings.HornPause;
                nextHorn = Time.time + Random.Range(pause.x, pause.y) * (blocked ? 1f : 3f);
            }
            if (willAbandon && stuck >= settings.StuckBeforeAbandon && CanAbandon()) Abandon();
        }

        private bool CanAbandon()
            => driver != null && drivable != null && driver.Present && !drivable.Taken
               && (danger - transform.position).sqrMagnitude <= settings.AbandonRadius * settings.AbandonRadius;

        // Frena con el freno de mano (el auto pasa a física, como al robarlo) y el conductor baja y huye.
        private void Abandon()
        {
            abandoned = opening = true;
            door = 0f;
            horn.Stop();
            drivable.Claim();
            driver.Abandon(drivable.StandPoint, danger, settings.ExitSeconds);
        }

        // Abre la puerta mientras baja y la deja abierta; después no la toca (el jugador puede subir y cerrarla).
        private void OpenDoor(float dt)
        {
            if (!opening) return;
            door = Mathf.Min(1f, door + dt / DoorSeconds);
            drivable.SetDoor(Mathf.SmoothStep(0f, 1f, door));
            if (door >= 1f) opening = false;
        }

        private void Honk(float seconds)
        {
            hornEnds = Time.time + seconds;
            if (!horn.isPlaying) horn.Play();
        }

        // Bocina de dos tonos (tercera mayor, como las de los autos), con armónicos para que suene áspera.
        private static AudioClip Horn()
        {
            if (hornClip != null) return hornClip;
            const int rate = 22050;
            const float low = 400f, high = 500f, tau = Mathf.PI * 2f; // 1 s exacto: el bucle no hace clic
            var samples = new float[rate];
            for (int k = 0; k < samples.Length; k++)
            {
                float time = k / (float)rate, sum = 0f;
                for (int harmonic = 1; harmonic <= 7; harmonic += 2)
                    sum += (Mathf.Sin(tau * low * harmonic * time) + Mathf.Sin(tau * high * harmonic * time)) / harmonic;
                samples[k] = sum * .22f;
            }
            hornClip = AudioClip.Create("Bocina de auto", samples.Length, 1, rate, false);
            hornClip.SetData(samples, 0);
            return hornClip;
        }
    }
}
