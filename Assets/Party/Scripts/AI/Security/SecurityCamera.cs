using UnityEngine;
using Alarma.AI.Reactions;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Core.Sets;

namespace Alarma.AI.Security
{
    // Cámara de seguridad de un local (Task 15): barre de lado a lado y, si dentro de su cono ve a alguien con un arma
    // en la mano o una bolsa de botín (Suspicious, con línea de visión), lo sigue y va llenando su sospecha; al completarse
    // avisa por el canal de cámaras (CameraSightingChannel): no llama a la policía, la alarma la da el personal (StaffAlarm). La luz del cono muestra qué mira y cuánto sospecha: verde, amarillo,
    // rojo. Encuentra a los sospechosos por SuspectSet, igual que guardias y policías. Con red, decide solo el host.
    // La tablet de hackeo (mirándola) y el pulso EMP (en su radio) la apagan un rato (IItemTarget): deja de barrer,
    // apaga el cono y no sospecha de nadie hasta que vuelve sola.
    public sealed class SecurityCamera : MonoBehaviour, ISuspicionSource, IItemTarget, IDescribable
    {
        private const float LookInterval = .2f, HackSeconds = 45f, EmpSeconds = 30f, ReachRadius = .35f;
        private const string Hack = "hackeo", Emp = "emp";
        private static readonly Color Calm = new Color(.3f, 1f, .45f), Alert = new Color(1f, .25f, .2f), Wary = new Color(1f, .85f, .25f);
        [SerializeField] private SecurityCameraSettings settings;
        [SerializeField, Tooltip("Parte que gira (el lente mira hacia su +Z).")] private Transform head;
        [SerializeField, Tooltip("Luz del cono de visión.")] private Light beam;
        [SerializeField] private SuspectSet suspects;
        [SerializeField] private CameraSightingChannel sightings;
        private Quaternion rest;
        private Transform watched;
        private float suspicion, phase, nextLook, nextReport, offUntil;

        // Apagada por hackeo o EMP (la lee la vista del local para avisar).
        public string DescribeTitle => "Cámara de seguridad";

        public string Describe(GameObject viewer)
        {
            if (Disabled) return $"Apagada: vuelve en {Mathf.CeilToInt(offUntil - Time.time)} s.";
            return "Si te graba con un arma o robando, el local da la alarma.\n<b>Hackeo:</b> la apaga 45 s. <b>EMP:</b> 30 s.\n<b>Humo:</b> no ve a través. <b>Disparar:</b> la rompe (hace ruido).";
        }

        public bool Disabled => Time.time < offUntil;

        // Sospecha de 0 a 1: la lee la alerta del local (ShopAlert) por ISuspicionSource.
        public float Suspicion => suspicion;

        public void Configure(SecurityCameraSettings cameraSettings, Transform turningHead, Light cone, SuspectSet set, CameraSightingChannel cameraSightings)
        {
            settings = cameraSettings; head = turningHead; beam = cone; suspects = set; sightings = cameraSightings;
        }

        private void Awake()
        {
            rest = head.localRotation;
            phase = Random.value * settings.Period;
            if (beam != null) { beam.range = settings.Range; beam.spotAngle = settings.HalfAngle * 2f; }
            // El modelo no trae colisión (se le quita al instalarla): una esfera invisible deja apuntarle con la tablet
            // y que el pulso EMP la encuentre. Es trigger: no frena balas ni personas.
            var reach = head.gameObject.AddComponent<SphereCollider>();
            reach.isTrigger = true;
            reach.radius = ReachRadius / Mathf.Max(.01f, head.lossyScale.x);
        }

        public bool Accepts(string itemId) => (itemId == Hack || itemId == Emp) && !Disabled;

        public string UseItem(string itemId, GameObject user)
        {
            if (!Accepts(itemId)) return "";
            float seconds = itemId == Hack ? HackSeconds : EmpSeconds;
            offUntil = Time.time + seconds;
            suspicion = 0f;
            watched = null;
            if (beam != null) beam.enabled = false;
            return $"Cámara apagada {seconds:0} s";
        }

        private void Update()
        {
            if (Disabled)
            {
                // Apagada: el lente cae un poco hacia el piso y no mira a nadie.
                Quaternion down = head.parent.rotation * rest * Quaternion.Euler(25f, 0f, 0f);
                head.rotation = Quaternion.RotateTowards(head.rotation, down, 40f * Time.deltaTime);
                return;
            }
            if (beam != null && !beam.enabled) beam.enabled = true;
            if (Time.time >= nextLook) { nextLook = Time.time + LookInterval; watched = Find(); }
            float dt = Time.deltaTime;
            suspicion = Mathf.Clamp01(suspicion + (watched != null ? dt / settings.DetectSeconds : -dt / settings.ForgetSeconds));
            if (watched != null)
            {
                // Lo sigue con el lente en vez de seguir barriendo.
                Vector3 to = watched.position - head.position;
                if (to.sqrMagnitude > .01f) head.rotation = Quaternion.RotateTowards(head.rotation, Quaternion.LookRotation(to), 90f * dt);
                if (suspicion >= 1f && Time.time >= nextReport)
                {
                    nextReport = Time.time + settings.ReportCooldown;
                    if (sightings != null) sightings.Raise(head.position, watched.position);
                }
            }
            else
            {
                float turn = Mathf.Sin((Time.time + phase) / settings.Period * Mathf.PI * 2f) * settings.Sweep;
                // El giro es alrededor de la vertical del mundo aunque el lente mire inclinado hacia abajo.
                Quaternion sweep = head.parent.rotation * Quaternion.Euler(0f, turn, 0f) * rest;
                head.rotation = Quaternion.RotateTowards(head.rotation, sweep, 60f * dt);
            }
            if (beam != null) beam.color = suspicion < .5f ? Color.Lerp(Calm, Wary, suspicion * 2f) : Color.Lerp(Wary, Alert, suspicion * 2f - 1f);
        }

        // El punto del cuerpo del primer sospechoso armado que cae dentro del cono, a la vista.
        private Transform Find()
        {
            if (suspects == null) return null;
            foreach (var candidate in suspects.Items)
            {
                if (candidate == null) continue;
                var seen = candidate.GetComponent<IDetectable>();
                if (seen == null || !seen.IsDetectable || !Suspicious.Looks(candidate)) continue;
                Vector3 to = seen.DetectionPoint.position - head.position;
                // Mientras lo sigue, el cono es un poco más ancho: no lo pierde por un paso al costado.
                float angle = settings.HalfAngle * (watched != null ? 1.3f : 1f);
                if (to.sqrMagnitude > settings.Range * settings.Range || Vector3.Angle(head.forward, to) > angle) continue;
                if (Sightline.Clear(head.position, seen.DetectionPoint.position)) return seen.DetectionPoint;
            }
            return null;
        }
    }
}
