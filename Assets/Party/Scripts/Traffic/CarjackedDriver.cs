using Alarma.AI.CityLife;
using Alarma.Core.Events;
using Alarma.Vehicles;
using UnityEngine;

namespace Alarma.Traffic
{
    // El conductor de un auto de tráfico cuando lo roban. El ladrón lo saca por la puerta: deja la pose sentada y su cuerpo
    // de peatón sale arrastrado del asiento, de cara al ladrón, volcado hacia él y trastabillando hasta el piso. Después,
    // asustado, se da vuelta y huye corriendo (clip de correr, FleeSpeed) lejos del ladrón y, a los pocos segundos, llama a la policía (CrimeReportChannel). Al volver el auto
    // a la reserva se sienta otra vez. Con pánico por disparos también puede bajar solo y huir (Abandon).
    [RequireComponent(typeof(VehicleServiceDriver))]
    public sealed class CarjackedDriver : MonoBehaviour, ICarOccupant
    {
        private const float FleeSpeed = 4.2f, FleeDistance = 32f, FleeSeconds = 10f, CallAfter = 3f, LeanBack = 22f;
        [SerializeField] private CrimeReportChannel reports;
        private VehicleServiceDriver driver;
        private ServiceFootMovement motor;
        private PedestrianPresentation presentation;
        private Transform seatedChest, walkingChest;
        private enum Phase { Seated, Dragged, Fleeing, Gone }
        private Phase phase;
        private Vector3 start, sill, outside, thief, fleeFrom, fleeTarget;
        private float elapsed, duration, exitLean;
        private bool called;

        public void Configure(CrimeReportChannel crimeReports) => reports = crimeReports;

        public bool Present => phase == Phase.Seated && driver != null && !driver.Walking && driver.SeatedBody.activeSelf;
        public Vector3 GrabPoint
        {
            get
            {
                var chest = phase == Phase.Seated ? seatedChest : walkingChest;
                return chest != null ? chest.position : transform.position + Vector3.up * 1.1f;
            }
        }

        private void Awake()
        {
            driver = GetComponent<VehicleServiceDriver>();
            seatedChest = RigBones.Find(driver.SeatedBody.transform, HumanBodyBones.Chest)
                          ?? RigBones.Find(driver.SeatedBody.transform, HumanBodyBones.Spine);
            walkingChest = RigBones.Find(driver.WalkingBody.transform, HumanBodyBones.Chest)
                           ?? RigBones.Find(driver.WalkingBody.transform, HumanBodyBones.Spine);
            presentation = driver.WalkingBody.GetComponent<PedestrianPresentation>();
        }

        public void PullOut(Vector3 to, Vector3 by, float seconds)
        {
            if (!Present) return;
            Exit(to, by, by, seconds, LeanBack);
            called = false;
        }

        // Baja solo y huye del peligro (pánico por disparos, TrafficPanic): sale de cara a la vereda, sin que lo tironeen.
        // No llama a la policía: ya la llaman los peatones que oyeron los disparos.
        public void Abandon(Vector3 to, Vector3 danger, float seconds)
        {
            if (!Present) return;
            Vector3 seat = seatedChest != null ? seatedChest.position : transform.position;
            Vector3 outward = to - seat;
            outward.y = 0f;
            Exit(to, to + outward, danger, seconds, 0f);
            called = true;
        }

        private void Exit(Vector3 to, Vector3 face, Vector3 danger, float seconds, float lean)
        {
            var walking = driver.WalkingBody;
            // Sale del auto: si siguiera colgado del auto, se iría con él.
            walking.transform.SetParent(transform.parent, true);
            // Arranca hundido en el asiento (la carrocería lo tapa) y sube hasta pararse afuera.
            Vector3 seat = seatedChest != null ? seatedChest.position : transform.position;
            start = new Vector3(seat.x, to.y - .55f, seat.z);
            sill = Vector3.Lerp(start, to, .45f);
            sill.y = Mathf.Lerp(start.y, to.y, .7f);
            outside = to;
            thief = face;
            fleeFrom = danger;
            exitLean = lean;
            duration = Mathf.Max(.2f, seconds);
            elapsed = 0f;
            driver.SeatedBody.SetActive(false);
            walking.SetActive(true);
            motor ??= new ServiceFootMovement(walking, driver.WalkingAnimator);
            motor.ResetWalking();
            Place(0f);
            phase = Phase.Dragged;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            switch (phase)
            {
                case Phase.Dragged:
                    elapsed += dt;
                    float t = Mathf.Clamp01(elapsed / duration);
                    Place(t);
                    presentation?.WalkOnly(1.2f); // pasos cortos mientras lo arrastran
                    if (t < 1f) break;
                    Vector3 away = outside - fleeFrom;
                    away.y = 0f;
                    if (away.sqrMagnitude < .01f) away = -transform.forward;
                    // Huye alejándose del ladrón (o de los disparos), un poco en diagonal hacia atrás del auto.
                    fleeTarget = outside + (away.normalized - transform.forward * .5f).normalized * FleeDistance;
                    elapsed = 0f;
                    phase = Phase.Fleeing;
                    break;
                case Phase.Fleeing:
                    elapsed += dt;
                    bool arrived = motor.Walk(fleeTarget, dt, stopAtTarget: false, walkSpeed: FleeSpeed);
                    if (!called && elapsed >= CallAfter)
                    {
                        called = true;
                        // Denuncia dónde está ahora su auto (con el ladrón adentro).
                        if (reports != null) reports.Raise(transform.position, driver.WalkingBody);
                    }
                    if (arrived || elapsed >= FleeSeconds)
                    {
                        driver.WalkingBody.SetActive(false);
                        phase = Phase.Gone;
                    }
                    break;
            }
        }

        // Recorrido del arrastre: del asiento al umbral (0–0,4) y del umbral al piso afuera (0,4–1), de cara al ladrón
        // y volcado hacia él (lo tiran de la ropa) hasta recuperar el equilibrio.
        private void Place(float t)
        {
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .4f)), b = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - .4f) / .6f));
            Vector3 position = t < .4f ? Vector3.Lerp(start, sill, a) : Vector3.Lerp(sill, outside, b);
            Vector3 face = thief - position;
            face.y = 0f;
            Quaternion facing = face.sqrMagnitude > .01f ? Quaternion.LookRotation(face) : transform.rotation;
            float lean = exitLean * (1f - b) * Mathf.SmoothStep(0f, 1f, t / .15f);
            driver.WalkingBody.transform.SetPositionAndRotation(position, facing * Quaternion.Euler(lean, 0f, 0f));
        }

        // De vuelta a la reserva: el cuerpo de peatón vuelve dentro del auto y el conductor, al asiento.
        private void OnDisable()
        {
            if (phase == Phase.Seated || driver == null) return;
            phase = Phase.Seated;
            var walking = driver.WalkingBody;
            if (walking != null)
            {
                walking.transform.SetParent(transform, false);
                walking.SetActive(false);
            }
            driver.Board();
        }
    }
}
