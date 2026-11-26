using UnityEngine;

namespace Alarma.Police
{
    public sealed class PolicePatrolCrew : MonoBehaviour
    {
        [SerializeField] private Transform rightDoor, rightExit;
        [SerializeField] private GameObject driver, passenger;
        [SerializeField] private Renderer red, blue;
        private static AudioClip sirenClip;
        private int emission;
        private MaterialPropertyBlock lamps;
        private AudioSource siren;
        private Quaternion rightClosed;
        private bool flashing, doorsOpen;
        private float openAmount;

        public Transform Exit => rightExit;

        public void Configure(Transform right, Transform passengerExit,
            GameObject driverVisual, GameObject passengerVisual, Renderer redLight, Renderer blueLight)
        {
            rightDoor = right;
            rightExit = passengerExit;
            driver = driverVisual; passenger = passengerVisual;
            red = redLight; blue = blueLight;
        }

        private void Awake()
        {
            emission = Shader.PropertyToID("_EmissionColor");
            lamps = new MaterialPropertyBlock();
            rightClosed = rightDoor.localRotation;
        }

        public void SetDispatch()
        {
            doorsOpen = false;
            openAmount = 0f;
            rightDoor.localRotation = rightClosed;
            driver.SetActive(true);
            passenger.SetActive(true);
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

        public void OpenDoors()
        {
            doorsOpen = true;
            siren?.Stop();
        }

        public void CrewOutside()
        {
            passenger.SetActive(false);
            doorsOpen = false;
        }

        public void EndLights() => flashing = false;

        private void LateUpdate()
        {
            openAmount = Mathf.MoveTowards(openAmount, doorsOpen ? 1f : 0f, Time.deltaTime * 2.8f);
            float angle = Mathf.SmoothStep(0f, 54f, openAmount);
            if (rightDoor != null)
                rightDoor.localRotation = Quaternion.AngleAxis(-angle, rightDoor.parent.InverseTransformDirection(Vector3.up)) * rightClosed;
            bool redOn = flashing && Mathf.Repeat(Time.time * 4f, 2f) < 1f;
            Lamp(red, new Color(1f, .07f, .035f), redOn ? 6f : .08f);
            Lamp(blue, new Color(.07f, .29f, 1f), flashing && !redOn ? 6f : .08f);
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
