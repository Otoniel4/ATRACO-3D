using System;
using UnityEngine;
using Alarma.AI.Security;
using Alarma.AI.Reactions;
using Alarma.Core.Contracts;
using Alarma.Core.Sets;
using Alarma.Core.Sensing;

namespace Alarma.Police
{
    // Agente de policía a pie (Task 19). Es el contexto del patrón State: guarda el estado actual (PoliceStates.cs:
    // llegar, buscar, perseguir, apuntar, arrestar, caído, retirarse) y le ofrece lo que necesita: la percepción (a quién
    // ve), el movimiento (NpcFleeMotor), la postura (PoliceAnimator), la pistola (PoliceSidearm) y la caída (NpcRagdoll).
    // Encuentra a los sospechosos por el conjunto SuspectSet y los trata por sus interfaces (IDetectable, IArrestable):
    // no conoce al jugador. Con red, todo esto corre solo en el host.
    public sealed class PoliceOfficer : MonoBehaviour, IHitPointDamageable
    {
        private const int WorldMask = ~((1 << 29) | (1 << 30) | (1 << 31)); // lo que tapa la vista: todo menos personajes e interfaz
        private const float EyeHeight = 1.6f, LookInterval = .2f;
        [SerializeField] private PoliceSettings settings;
        [SerializeField] private NpcVitality vitality;
        [SerializeField] private NpcFleeMotor motor;
        [SerializeField] private PoliceAnimator body;
        [SerializeField] private NpcRagdoll ragdoll;
        [SerializeField] private PoliceSidearm sidearm;
        [SerializeField] private SuspectSet suspects;
        private PoliceState state;
        private IDetectable detectable;
        private float nextLook;

        public PoliceSettings Settings => settings;
        public NpcFleeMotor Motor => motor;
        public PoliceAnimator Body => body;
        public NpcRagdoll Ragdoll => ragdoll;
        public PoliceSidearm Sidearm => sidearm;
        // Sospechoso que persigue (el último que vio) y si lo está viendo ahora.
        public GameObject Suspect { get; private set; }
        public IArrestable Arrestable { get; private set; }
        public bool SuspectVisible { get; private set; }
        public Vector3 LastKnown { get; private set; }
        // Terminó su trabajo (arrestó, se cansó de buscar o su cuerpo ya se retira): la central lo devuelve a la reserva.
        public event Action<PoliceOfficer> Finished;
        // Lo mató un disparo: la central manda refuerzos.
        public event Action<PoliceOfficer> Killed;
        // Arrestó a su sospechoso: la central decide si el caso se cierra.
        public event Action<PoliceOfficer> Arrested;
        public bool Dead => state is DeadState;

        public void Configure(PoliceSettings policeSettings, NpcFleeMotor movement, PoliceAnimator poses, NpcRagdoll fall, PoliceSidearm pistol, SuspectSet set,
            NpcVitality health = null)
        {
            vitality = health; settings = policeSettings; motor = movement; body = poses; ragdoll = fall; sidearm = pistol; suspects = set;
        }

        // Sale hacia el lugar de la denuncia.
        public void Dispatch(Vector3 reported)
        {
            ragdoll.Restore(); // puede venir de la reserva después de morir
            if (vitality != null) vitality.Restore();
            motor.PushesDoors = true; // de servicio siempre va apurado: empuja las puertas en vez de abrirlas con la mano
            SetSuspect(null);
            LastKnown = reported;
            Change(new ArriveState());
        }

        // Llega en patrulla: baja del asiento «seat» por la puerta hasta «exit» y después sale hacia el lugar.
        public void DispatchFromCar(Vector3 reported, Pose seat, Vector3 exit)
        {
            Dispatch(reported);
            Change(new DisembarkState(seat, exit));
        }

        // Otra denuncia mientras trabaja: si no está viendo a nadie, va al lugar nuevo.
        public void Report(Vector3 position) { if (!SuspectVisible) LastKnown = position; }

        public void Change(PoliceState next)
        {
            state?.Exit(this);
            state = next;
            state.Enter(this);
        }

        // Lo da por arrestado (lo llama CoverState al cumplir el tiempo encañonándolo) y avisa a la central.
        internal void ReportArrest()
        {
            if (Arrestable == null || !Arrestable.CanBeArrested) return;
            Arrestable.Arrest(gameObject);
            Arrested?.Invoke(this);
        }

        // Caso cerrado: deja lo que esté haciendo y se retira sin perseguir a nadie. Los que encañonan al arrestado
        // terminan de cubrirlo por su cuenta (CoverState) y los caídos siguen su caída.
        public void StandDown()
        {
            if (state == null || Dead || state is CoverState) return;
            Change(new LeaveState(caseClosed: true));
        }

        public void Finish()
        {
            state?.Exit(this);
            state = null;
            motor.Stop();
            sidearm.Holster();
            Finished?.Invoke(this);
        }

        // Un disparo lo mata desde cualquier estado; muerto no recibe más.
        public void TakeDamage(float amount, GameObject instigator) => TakeDamage(amount, instigator, transform.position + Vector3.up * 1.2f);

        // Cada disparo resta vida según la zona (la cabeza duele más); cae recién cuando se queda sin vida.
        public void TakeDamage(float amount, GameObject instigator, Vector3 point)
        {
            if (state == null || Dead) return;
            if (vitality != null && !vitality.Hit(amount, point, out _)) return;
            Change(new DeadState(instigator != null ? instigator.transform.position : transform.position - transform.forward));
            Killed?.Invoke(this);
        }

        private void Update()
        {
            if (state == null) return;
            if (Time.time >= nextLook) { nextLook = Time.time + LookInterval; Look(); }
            state.Tick(this, Time.deltaTime);
        }

        // ---- Percepción ----

        // Sigue al que ya perseguía si lo ve; si no, al más cercano que vea.
        private void Look()
        {
            if (detectable != null && Sees(detectable)) { SuspectVisible = true; LastKnown = Suspect.transform.position; return; }
            SuspectVisible = false;
            float best = float.PositiveInfinity;
            GameObject found = null;
            if (suspects != null)
                foreach (var candidate in suspects.Items)
                {
                    if (candidate == null) continue;
                    var seen = candidate.GetComponent<IDetectable>();
                    float distance = (candidate.transform.position - transform.position).sqrMagnitude;
                    if (seen == null || distance >= best || !Sees(seen)) continue;
                    best = distance; found = candidate;
                }
            if (found == null) return;
            SetSuspect(found);
            SuspectVisible = true;
            LastKnown = found.transform.position;
        }

        private bool Sees(IDetectable target)
        {
            if (!target.IsDetectable) return false;
            Vector3 eye = transform.position + Vector3.up * EyeHeight, point = target.DetectionPoint.position;
            return (point - eye).sqrMagnitude <= settings.SightRange * settings.SightRange
                   && SightLine.Clear(eye, point, WorldMask); // dentro de un auto se lo ve por los vidrios
        }

        private void SetSuspect(GameObject suspect)
        {
            Suspect = suspect;
            detectable = suspect != null ? suspect.GetComponent<IDetectable>() : null;
            Arrestable = suspect != null ? suspect.GetComponent<IArrestable>() : null;
            SuspectVisible = false;
        }

        // Sigue habiendo a quién buscar (no arrestado) y, si persigue a alguien, todavía se lo puede detectar.
        public bool SuspectAtLarge => detectable != null && Suspect != null && detectable.IsDetectable;

        internal IDamageable CloseTarget()
        {
            if (!body.HasCloseControl || !SuspectAtLarge || !SuspectVisible ||
                (Arrestable != null && Arrestable.CanBeArrested)) return null;
            Vector3 target = Suspect.transform.position;
            if (DistanceTo(target) > settings.CloseRange || Mathf.Abs(target.y - transform.position.y) > .5f) return null;
            return Physics.Linecast(transform.position + Vector3.up * 1.3f, detectable.DetectionPoint.position,
                WorldMask, QueryTriggerInteraction.Ignore) ? null : Suspect.GetComponent<IDamageable>();
        }
        public bool AnyoneAtLarge
        {
            get
            {
                if (suspects == null) return false;
                foreach (var candidate in suspects.Items)
                {
                    var seen = candidate != null ? candidate.GetComponent<IDetectable>() : null;
                    if (seen != null && seen.IsDetectable) return true;
                }
                return false;
            }
        }
        // Adónde apuntar: el pecho del sospechoso.
        public Vector3 AimPoint => detectable != null ? detectable.DetectionPoint.position : LastKnown + Vector3.up * 1.2f;

        // ---- Ayudas para los estados ----

        public float DistanceTo(Vector3 point)
        {
            Vector3 gap = point - transform.position;
            gap.y = 0f;
            return gap.magnitude;
        }

        public void Face(Vector3 point, float dt)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > .01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 360f * dt);
        }

    }
}
