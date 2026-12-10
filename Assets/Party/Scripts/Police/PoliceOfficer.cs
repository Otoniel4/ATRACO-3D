using System;
using UnityEngine;
using Alarma.AI.Security;
using Alarma.AI.Reactions;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Core.Sets;
using Alarma.Core.Sensing;

namespace Alarma.Police
{
    // Agente de policía a pie (Task 19). Es el contexto del patrón State: guarda el estado actual (PoliceStates.cs:
    // llegar, buscar, perseguir, apuntar, arrestar, caído, retirarse) y le ofrece lo que necesita: la percepción (a quién
    // ve), el movimiento (NpcFleeMotor), la postura (PoliceAnimator), la pistola (PoliceSidearm) y la caída (NpcRagdoll).
    // Encuentra a los sospechosos por el conjunto SuspectSet y los trata por sus interfaces (IDetectable, IArrestable):
    // no conoce al jugador. Con red, todo esto corre solo en el host.
    public sealed class PoliceOfficer : MonoBehaviour, IHitPointDamageable, IItemTarget, Alarma.Core.Contracts.IDescribable, IStrikeable, IVisionCone
    {
        // Lo que lo aturde: la granada aturdidora (en el radio de la explosión) y el dardo del táser.
        private const string FlashBang = "aturdidora", Taser = "taser";
        private const float FlashSeconds = 5f, TaserSeconds = 4f;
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
        // Gritó «¡Alto, policía!»: la central lo avisa en pantalla.
        public event Action<PoliceOfficer> Warned;
        // Ya le dio la voz de alto a su sospechoso (no la repite).
        public bool HasWarned { get; private set; }
        // Factor de la dificultad para el tiempo de la voz de alto (lo pone la central al despacharlo).
        public float WarnScale { get; set; } = 1f;
        // Sigue habiendo búsqueda: al terminar de revisar la zona vuelve a empezar en vez de retirarse.
        public bool CaseOpen { get; set; }
        // Lo trata como peligroso: lo vio con un arma en la mano o lo hirieron. Solo entonces dispara; a un sospechoso
        // desarmado lo persigue y lo reduce cuerpo a cuerpo, y a uno rendido o derribado lo encañona y lo arresta.
        public bool Hostile { get; private set; }
        private IArmed armed;
        public string DescribeTitle => "Policía";

        public string Describe(GameObject viewer)
        {
            if (Dead) return "Fuera de combate.";
            if (Stunned) return "Aturdido: tienes unos segundos para escapar.";
            return "Te da la voz de «¡Alto!». <b>Guarda el arma y pulsa X</b> para rendirte sin que te disparen.\n"
                + "Si estás armado o le disparas, dispara. <b>Táser o aturdidora:</b> lo derriban unos segundos. <b>Puños</b> (manos vacías, [Clic izq.]): cuatro seguidos lo noquean, pero responde con fuego.";
        }

        public bool Dead => state is DeadState;
        public bool Stunned => state is StunnedState;
        private StrikeTally punches;
        private BeatingTally beating;

        public bool Accepts(string itemId) => (itemId == FlashBang || itemId == Taser) && state != null && !Dead && !Stunned
                                              && !(state is DisembarkState);

        public string UseItem(string itemId, GameObject user)
        {
            if (!Accepts(itemId)) return "";
            Change(new StunnedState(user != null ? user.transform.position : transform.position - transform.forward,
                itemId == Taser ? TaserSeconds : FlashSeconds));
            return "Policía aturdido";
        }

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
            beating.Reset();
            motor.PushesDoors = true; // de servicio siempre va apurado: empuja las puertas en vez de abrirlas con la mano
            SetSuspect(null);
            HasWarned = Hostile = false;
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
            CaseOpen = false;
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

        // Puñetazo: lo vuelve hostil contra quien le pegó, varios seguidos lo noquean unos segundos y muchos lo matan
        // (noqueado en el piso cada golpe vale el doble). Muerto vuelve a la reserva y la central manda otro.
        public void Strike(float force, GameObject attacker, Vector3 point)
        {
            if (state == null || Dead || state is DisembarkState) return;
            if (beating.Hit(force, settings.PunchLethal, Stunned))
            {
                Change(new DeadState(attacker != null ? attacker.transform.position : transform.position - transform.forward));
                Casualties.Report(CasualtyKind.Officer, attacker);
                Killed?.Invoke(this);
                return;
            }
            if (Stunned) return;
            Hostile = true;
            if (attacker != null && attacker.GetComponent<IDetectable>() != null) { SetSuspect(attacker); LastKnown = attacker.transform.position; }
            if (!punches.Hit(force, settings.PunchToughness)) return;
            Change(new StunnedState(attacker != null ? attacker.transform.position : transform.position - transform.forward, settings.KnockoutSeconds));
        }

        // Un disparo lo mata desde cualquier estado; muerto no recibe más.
        public void TakeDamage(float amount, GameObject instigator) => TakeDamage(amount, instigator, transform.position + Vector3.up * 1.2f);

        // Cada disparo resta vida según la zona (la cabeza duele más); cae recién cuando se queda sin vida.
        public void TakeDamage(float amount, GameObject instigator, Vector3 point)
        {
            if (state == null || Dead) return;
            Hostile = true; // le dispararon: desde ahora responde con fuego
            if (vitality != null && !vitality.Hit(amount, point, out _)) return;
            Change(new DeadState(instigator != null ? instigator.transform.position : transform.position - transform.forward));
            Casualties.Report(CasualtyKind.Officer, instigator);
            Killed?.Invoke(this);
        }

        private void Update()
        {
            if (state == null) return;
            if (!Stunned && Time.time >= nextLook) { nextLook = Time.time + LookInterval; Look(); SuspectDriving = DrivingNow(); }
            else if (Stunned) SuspectVisible = false; // aturdido no ve a nadie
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

        // Ve hacia adelante, en su cono (SightAngle); de muy cerca lo nota igual. Lo que dibuja el radar es esto mismo.
        private bool Sees(IDetectable target)
        {
            if (!target.IsDetectable) return false;
            Vector3 eye = transform.position + Vector3.up * EyeHeight, point = target.DetectionPoint.position;
            Vector3 gap = point - eye;
            if (gap.sqrMagnitude > settings.SightRange * settings.SightRange) return false;
            Vector3 flat = new Vector3(gap.x, 0f, gap.z);
            bool close = flat.sqrMagnitude <= settings.CloseSense * settings.CloseSense;
            if (!close && Vector3.Angle(transform.forward, flat) > settings.SightAngle * .5f) return false;
            return SightLine.Clear(eye, point, WorldMask); // dentro de un auto se lo ve por los vidrios
        }

        public float ViewRange => settings != null ? settings.SightRange : 0f;
        public float ViewAngle => settings != null ? settings.SightAngle : 0f;
        public bool SeesTarget => SuspectVisible && !Dead && !Stunned;

        // Gritar «¡Alto, policía!» (ConfrontState): una sola vez por sospechoso.
        internal void Warn()
        {
            if (HasWarned) return;
            HasWarned = true;
            GameSounds.Play(SoundCue.Whistle, transform.position + Vector3.up * 1.6f);
            Warned?.Invoke(this);
        }

        // ¿El sospechoso tiene ahora un arma en la mano? Si la vio una vez, lo recuerda (Hostile).
        public bool SuspectArmed
        {
            get
            {
                bool drawn = armed != null && armed.WeaponDrawn;
                if (drawn && SuspectVisible) Hostile = true;
                return drawn;
            }
        }

        // Dispara solo a quien es peligroso (armado o le disparó) o a quien escapa manejando (al auto, para detenerlo).
        public bool MayShoot => Hostile || SuspectArmed || (SuspectDriving && SuspectVisible);

        // El sospechoso va manejando: no sirve darle la voz de alto, se le dispara al auto. Se revisa al mirar.
        public bool SuspectDriving { get; private set; }
        private static readonly Collider[] nearCars = new Collider[8];

        private bool DrivingNow()
        {
            if (Suspect == null) return false;
            int count = Physics.OverlapSphereNonAlloc(Suspect.transform.position + Vector3.up * .8f, 1.5f, nearCars, 1 << 28, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var car = nearCars[i].GetComponentInParent<Alarma.Vehicles.DrivableCar>();
                if (car != null && car.Driven) return true;
            }
            return false;
        }

        private void SetSuspect(GameObject suspect)
        {
            if (suspect != Suspect) HasWarned = false;
            Suspect = suspect;
            armed = suspect != null ? suspect.GetComponentInChildren<IArmed>() : null;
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
