using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.AI.CityLife;

namespace Alarma.AI.Reactions
{
    public enum ReactionState { Cowering, Surrendered, OfferingWrists, Tied, Fleeing, Recording, Stunned, GettingUp, Leaving, Startled, SneakRecording, Dead, Staggered, Fighting }

    // Cerebro del doble de reacción de un civil (Task 13 y parte de Task 18), con una máquina de estados:
    // - Oye un disparo o el grito de alguien a quien le apuntan: pierde valentía; si queda con poca se agacha pidiendo
    //   piedad, si no huye corriendo. Algunos, si están lejos, se quedan grabando con el celular y después llaman a la
    //   policía: al terminar la llamada avisan por el canal de denuncias y huyen. Apuntarles o acercarse la corta.
    //   Los de la calle ven el atraco (también por la vidriera): se sorprenden, miran un momento y la mayoría graba;
    //   son los que más llaman. Los clientes de adentro salen corriendo y algunos graban ya afuera. El personal no
    //   alcanza a correr: se agacha en su puesto y, si la amenaza deja de mirarlo un rato, alguno saca el celular a
    //   escondidas; lo guarda apenas lo vuelven a mirar.
    // - Le apuntan de frente: se arrodilla con las manos atrás y la cabeza gacha; de espaldas: huye. Si dejan de
    //   apuntarle, a los pocos segundos se levanta y escapa; antes si quien le apuntaba guardó el arma.
    // - Arrodillado o agachado acepta las bridas: junta las muñecas en la espalda, quien lo amarra se pone detrás y
    //   queda amarrado.
    // - El táser lo tumba con física (NpcRagdoll); aturdido un rato, se levanta y se va.
    // - Un disparo lo mata: cae con física, el cuerpo queda unos segundos y desaparece. El civil original ya estaba
    //   oculto, así que la población lo recicla y aparece otro en su ruta, lejos de aquí.
    // - Huir: siempre por un camino que rodea muebles y paredes (NpcFleeMotor con GridPathfinder). Dentro de un local va
    //   primero a la acera frente a su puerta (ShopEscape da el lugar) y recién ahí se aleja. Si no hay camino, está al
    //   fondo o la amenaza le tapa la salida, no corre: se queda agachado hasta que la amenaza se vaya.
    // Percepción (ruido, mira, golpes), decisión (aquí), movimiento (NpcFleeMotor), postura (NpcReactionAnimator) y
    // caída (NpcRagdoll) están separados.
    public sealed class NpcReactions : MonoBehaviour, IIntimidatable, IDamageable, IItemTarget, IUseAnchor, IVigilant, IDescribable, IStrikeable, IProvokable, IAbleToAct
    {
        private const string ZipTies = "bridas", Taser = "taser", FlashBang = "aturdidora";
        private const float OfferSeconds = 4f, LeaveSeconds = 25f;
        [SerializeField] private NpcReactionSettings settings;
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private NpcReactionAnimator body;
        [SerializeField] private NpcFleeMotor motor;
        [SerializeField] private NpcRagdoll ragdoll;
        [SerializeField] private CrimeReportChannel reports;
        [SerializeField] private WitnessPhone phone;
        private readonly HashSet<GameObject> aimers = new HashSet<GameObject>();
        private NpcBravery bravery;
        private Transform threat;
        private Vector3 threatPoint;
        private float timer, call, callSeconds;
        private bool reported;
        private bool sawWeapon;    // oyó un disparo o una explosión, o le apuntaron: no fue solo una pelea a puños
        private IArmed armedThreat;
        private bool tiedBeforeFall;
        private bool filmsOutside; // estaba dentro de un local: grabará cuando ya esté en la calle
        private bool staff;        // personal en su puesto: se agacha ahí en vez de correr
        private bool sneaky;       // se anima a grabar agachado cuando no lo miran
        private bool willFilm;     // después de la sorpresa graba (si no, huye)
        private float distracted;  // segundos seguidos sin que la amenaza lo mire
        private bool trapped;      // no encontró por dónde irse: sigue agachado mientras la amenaza ande cerca
        // Pelea a puños: aguante, si se defiende (se decide al primer golpe) y su golpe en curso.
        private StrikeTally punches;
        private BeatingTally beating;
        private bool? fighter;
        private bool punchLanded;
        private float punchTime = float.PositiveInfinity, nextPunch;
        private ReactionPose punchPose;
        private const float PunchDuration = .55f, PunchContact = .45f, FightReach = 1.15f, FightClose = .82f, GuardWalkRange = 2.6f;

        public ReactionState State { get; private set; } = ReactionState.Leaving;
        // Muerto, atado o aturdido ya no puede apretar una alarma ni llamar.
        public bool CanAct => State != ReactionState.Dead && State != ReactionState.Tied && State != ReactionState.Stunned && State != ReactionState.GettingUp;
        // El doble aparece porque la persona se asustó: ya no vigila su mostrador.
        public bool Watching => false;

        public void Configure(NpcReactionSettings reactionSettings, NoiseChannel channel, NpcReactionAnimator animatorDriver, NpcFleeMotor flee, NpcRagdoll fall,
            CrimeReportChannel crimeReports, WitnessPhone witnessPhone)
        {
            settings = reactionSettings; noise = channel; body = animatorDriver; motor = flee; ragdoll = fall;
            reports = crimeReports; phone = witnessPhone;
        }

        private void Awake()
        {
            bravery = new NpcBravery(Random.Range(settings.BraveryRange.x, settings.BraveryRange.y), settings.CowerBelow);
            sneaky = Random.value < settings.IndoorWitnessChance;
            callSeconds = Random.Range(settings.CallSeconds.x, settings.CallSeconds.y); // cada testigo tarda distinto
        }

        // Lo avisa el civil original cuando es personal de un local (NpcReactionTrigger).
        public void MarkStaff() => staff = true;
        private void OnEnable() { if (noise != null) noise.Raised += Hear; }
        private void OnDisable() { if (noise != null) noise.Raised -= Hear; }

        // Copia la pose del civil que reemplaza (mismos huesos por nombre) para que el cambio no se note.
        public void CopyPose(Transform original)
        {
            var source = new Dictionary<string, Transform>();
            foreach (var t in original.GetComponentsInChildren<Transform>(true)) source[t.name] = t;
            foreach (var t in body.Body.GetComponentsInChildren<Transform>(true))
                if (t != body.Body.transform && source.TryGetValue(t.name, out var match)) t.SetPositionAndRotation(match.position, match.rotation);
            original.GetComponentInParent<CommercialUniform>()?.CopyTo(body.Body);
        }

        // ---- Percepción ----

        public void Hear(NoiseEvent sound)
        {
            float distance = Vector3.Distance(sound.Position, transform.position);
            float radius = NoiseReach.RadiusAt(sound, transform.position); // con una pared en medio llega menos o nada
            if (distance > radius || State == ReactionState.Dead || State == ReactionState.Tied || State == ReactionState.Stunned
                || State == ReactionState.GettingUp || State == ReactionState.Staggered || State == ReactionState.Fighting) return;
            bravery.Frighten(NpcBravery.FearAt(distance, radius, sound.Kind == NoiseKind.Scream ? settings.AimFear : settings.GunshotFear));
            if (sound.Kind is NoiseKind.Gunshot or NoiseKind.Explosion) sawWeapon = true;
            threatPoint = sound.Position;
            if (sound.Source != null) threat = sound.Source.transform;
            if (State == ReactionState.Surrendered || State == ReactionState.OfferingWrists) return; // ya está rendido
            if (State == ReactionState.Fleeing) { timer = settings.FleeSeconds; return; }
            if (State == ReactionState.Recording || State == ReactionState.Startled || State == ReactionState.SneakRecording) return; // sigue en lo suyo
            // Personal: no le da tiempo a correr, se agacha en su puesto.
            if (staff) { if (State != ReactionState.Cowering) Enter(ReactionState.Cowering); return; }
            bool indoors = ShopEscape.TryFind(transform.position, ThreatPosition, out _, out _);
            bool far = distance >= settings.WitnessMinDistance;
            // En la calle y a distancia (también si lo ve por la vidriera): se sorprende, mira y después graba o huye.
            if (!indoors && far && !reported)
            {
                willFilm = Random.value < settings.WitnessChance;
                Enter(ReactionState.Startled);
                return;
            }
            // Cliente dentro de un local: sale corriendo y quizá grabe ya afuera. Un disparo cerca paraliza a los miedosos.
            filmsOutside = !reported && indoors && Random.value < settings.IndoorWitnessChance;
            bool freezes = sound.Kind != NoiseKind.Scream && bravery.Cowers;
            Enter(freezes ? ReactionState.Cowering : ReactionState.Fleeing);
        }

        public void BeginIntimidation(GameObject instigator)
        {
            if (instigator == null || State == ReactionState.Dead || !aimers.Add(instigator)) return;
            threat = instigator.transform;
            threatPoint = threat.position;
            armedThreat = instigator.GetComponentInParent<IArmed>();
            sawWeapon = true; // le apuntaron con un arma
            bravery.Frighten(settings.AimFear);
            if (State == ReactionState.Tied || State == ReactionState.Stunned || State == ReactionState.GettingUp
                || State == ReactionState.OfferingWrists || State == ReactionState.Surrendered) return;
            Vector3 toAimer = instigator.transform.position - transform.position;
            toAimer.y = 0f;
            bool front = Vector3.Angle(transform.forward, toAimer) <= settings.FrontAngle;
            // De frente, ya agachado o en su puesto: se arrodilla mirando a quien le apunta. De espaldas: sale corriendo.
            if (front || staff || State == ReactionState.Cowering || State == ReactionState.SneakRecording)
            {
                if (toAimer.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(toAimer);
                Enter(ReactionState.Surrendered);
            }
            else Enter(ReactionState.Fleeing);
            // Grita: los civiles cercanos se enteran (huyen, se agachan o graban).
            if (noise != null) noise.Raise(transform.position, settings.AimAlarmRadius, NoiseKind.Scream, instigator);
        }

        public void EndIntimidation(GameObject instigator)
        {
            if (!aimers.Remove(instigator) || aimers.Count > 0) return;
            if (State == ReactionState.Surrendered) timer = settings.SurrenderSeconds;
        }

        public void TakeDamage(float amount, GameObject instigator)
        {
            if (State == ReactionState.Dead) return;
            Knock(instigator, settings.HitImpulse);
            State = ReactionState.Dead;
            Casualties.Report(CasualtyKind.Civilian, instigator);
            timer = Random.Range(settings.CorpseSeconds.x, settings.CorpseSeconds.y);
        }

        // Se le plantan en guardia: el que se defiende se pone en guardia y pelea; el resto se aleja (el personal se agacha).
        public void Provoke(GameObject instigator)
        {
            if (instigator == null || State is ReactionState.Dead or ReactionState.Tied or ReactionState.Stunned or ReactionState.GettingUp
                or ReactionState.OfferingWrists or ReactionState.Surrendered or ReactionState.Staggered or ReactionState.Fighting) return;
            threat = instigator.transform;
            threatPoint = threat.position;
            fighter ??= !staff && Random.value < settings.FightBackChance;
            if (phone != null && State is ReactionState.Recording or ReactionState.SneakRecording) phone.Stow(false);
            if (fighter == true && body.CanShow(ReactionPose.Guardia)) Enter(ReactionState.Fighting);
            else if (State != ReactionState.Fleeing) Enter(staff ? ReactionState.Cowering : ReactionState.Leaving);
        }

        // Un golpe lo hace retroceder tambaleándose (clip real); varios seguidos lo tumban unos segundos. Al primero decide
        // si se defiende a puños o huye. Amarrado, aturdido o sin poses de pelea, cae al primer golpe como antes.
        public void Strike(float force, GameObject attacker, Vector3 point)
        {
            if (State == ReactionState.Dead) return;
            bool helpless = State is ReactionState.Tied or ReactionState.Stunned or ReactionState.GettingUp or ReactionState.OfferingWrists;
            // Muchos golpes lo matan (el cuerpo queda y después desaparece; el barrio trae otra persona).
            if (beating.Hit(force, settings.PunchLethal, State is ReactionState.Stunned or ReactionState.GettingUp))
            {
                TakeDamage(0f, attacker);
                return;
            }
            if (helpless || !body.CanShow(ReactionPose.Golpeado) || punches.Hit(force, settings.PunchToughness))
            {
                Stun(attacker, settings.HitImpulse * .22f * force, settings.PunchSeconds);
                return;
            }
            if (attacker != null) threat = attacker.transform;
            fighter ??= !staff && Random.value < settings.FightBackChance;
            if (phone != null && State is ReactionState.Recording or ReactionState.SneakRecording) phone.Stow(false);
            State = ReactionState.Staggered;
            motor.FaceTarget = threat; // retrocede de espaldas, mirando a quien le pegó (no se da vuelta)
            timer = settings.StaggerSeconds;
            punchTime = float.PositiveInfinity; // su golpe se corta
            motor.MoveAwayFrom(ThreatPosition, settings.StaggerSpeed);
            body.Show(point.y - transform.position.y > 1.45f ? ReactionPose.GolpeadoCabeza : ReactionPose.Golpeado);
        }

        public string DescribeTitle => staff ? "Empleado" : "Persona";

        public string Describe(GameObject viewer) => CivilianText.For(State, staff);

        public bool Accepts(string itemId)
            => State == ReactionState.Dead ? false
             : itemId == Taser || itemId == FlashBang ? State != ReactionState.Stunned
             : itemId == ZipTies && (State == ReactionState.Surrendered || State == ReactionState.Cowering || State == ReactionState.OfferingWrists);

        public string UseItem(string itemId, GameObject user)
        {
            if (!Accepts(itemId)) return itemId == ZipTies ? "Tiene que estar rendido para amarrarlo" : "";
            if (itemId == Taser) { Stun(user, settings.HitImpulse * .3f, settings.TaserSeconds); return "Aturdido con el táser"; }
            if (itemId == FlashBang) { Stun(user, settings.HitImpulse * .15f, settings.TaserSeconds); return "Aturdido"; }
            Enter(ReactionState.Tied);
            return "Amarrado";
        }

        // Antes de amarrarlo: lleva las manos a la espalda y pide que lo amarren desde atrás, mirando hacia donde mira él.
        public bool PrepareUse(string itemId, GameObject user, out Pose standAt)
        {
            standAt = default;
            if (itemId != ZipTies || !Accepts(itemId)) return false;
            standAt = new Pose(transform.position - transform.forward * settings.TieDistance, transform.rotation);
            Enter(ReactionState.OfferingWrists);
            return true;
        }

        // ---- Decisión ----

        private void Stun(GameObject instigator, float impulse, Vector2 seconds)
        {
            if (State != ReactionState.Stunned) tiedBeforeFall = State == ReactionState.Tied;
            Knock(instigator, impulse);
            State = ReactionState.Stunned;
            timer = Random.Range(seconds.x, seconds.y);
        }

        // Lo tumba con física empujado desde quien lo golpeó; suelta el celular y olvida a quien le apuntaba.
        private void Knock(GameObject instigator, float impulse)
        {
            Vector3 from = instigator != null ? instigator.transform.position : transform.position - transform.forward;
            Vector3 push = transform.position - from;
            push.y = 0f;
            Vector3 hit = transform.position + Vector3.up * 1.2f;
            motor.Stop();
            if (phone != null) phone.Drop(transform.right * .42f + push.normalized * Mathf.Min(1f, impulse * .18f));
            ragdoll.Fall((push.sqrMagnitude > .001f ? push.normalized : -transform.forward) * impulse + Vector3.up * impulse * .15f, hit);
            if (instigator != null) threat = instigator.transform;
            aimers.Clear();
        }

        // Empieza a correr: dentro de un local, primero por un camino hasta la calle.
        private void RunAway()
        {
            if (ShopEscape.TryFind(transform.position, ThreatPosition, out var route, out _))
            {
                motor.MoveThrough(route, ThreatPosition, FleeSpeed, settings.MaxEscapePath, settings.ExitClearance);
            }
            else motor.MoveAwayFrom(ThreatPosition, FleeSpeed);
        }

        private float FleeSpeed => phone != null && !Near(settings.WitnessMinDistance * .5f)
            ? Mathf.Lerp(settings.WalkSpeed, settings.RunSpeed, phone.RunBlend) : settings.RunSpeed;

        private void Face(Vector3 point, float dt)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > .01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 240f * dt);
        }

        private void Enter(ReactionState next, bool completedCall = false)
        {
            bool filming = State == ReactionState.Recording || State == ReactionState.SneakRecording;
            if (filming && next != State && phone != null) phone.Stow(completedCall);
            State = next;
            // Peleando, mira siempre a su rival aunque se acerque o retroceda.
            motor.FaceTarget = next == ReactionState.Fighting ? threat : null;
            switch (next)
            {
                case ReactionState.Cowering:
                    motor.Stop(); body.Show(ReactionPose.Suplicar);
                    timer = Random.Range(settings.CowerSeconds.x, settings.CowerSeconds.y);
                    distracted = 0f;
                    break;
                case ReactionState.Startled:
                    motor.Stop(); body.Show(ReactionPose.Sorprendido); timer = settings.StartleSeconds;
                    break;
                case ReactionState.SneakRecording:
                    motor.Stop(); body.Show(ReactionPose.GrabarAgachado); timer = float.PositiveInfinity;
                    break;
                case ReactionState.Surrendered:
                    motor.Stop(); body.Show(ReactionPose.Rendido);
                    timer = aimers.Count > 0 ? float.PositiveInfinity : settings.SurrenderSeconds; // mientras le apunten, espera
                    break;
                case ReactionState.OfferingWrists:
                case ReactionState.Tied:
                    motor.Stop(); body.Show(ReactionPose.Amarrado); timer = OfferSeconds;
                    break;
                case ReactionState.Fleeing:
                    RunAway(); body.Show(ReactionPose.Correr); timer = settings.FleeSeconds;
                    break;
                case ReactionState.Recording:
                    motor.Stop(); body.Show(ReactionPose.Grabar); timer = float.PositiveInfinity;
                    break;
                case ReactionState.Leaving:
                    motor.MoveAwayFrom(ThreatPosition, settings.WalkSpeed); body.Show(ReactionPose.Caminar); timer = LeaveSeconds;
                    break;
                case ReactionState.Fighting:
                    motor.Stop(); body.Show(ReactionPose.Guardia); timer = settings.FightSeconds;
                    nextPunch = Time.time + Random.Range(.3f, .7f);
                    break;
            }
        }

        // Se defiende: se acerca en guardia, tira jab o cross de cerca y le pega al jugador (IStrikeable) en el contacto.
        // Se va si el otro saca un arma, se aleja o pasa el tiempo.
        private void Fight(float dt)
        {
            if (threat == null || timer <= 0f || !Near(12f)) { Enter(ReactionState.Leaving); return; }
            if (threat.TryGetComponent(out IArmed armed) && armed.WeaponDrawn) { Enter(ReactionState.Fleeing); return; }
            Face(ThreatPosition, dt * 2f);
            float distance = Vector3.Distance(new Vector3(threat.position.x, 0f, threat.position.z), new Vector3(transform.position.x, 0f, transform.position.z));
            if (punchTime < PunchDuration)
            {
                punchTime += dt;
                if (!punchLanded && punchTime >= PunchDuration * PunchContact)
                {
                    punchLanded = true;
                    var victim = threat.GetComponentInParent<IStrikeable>();
                    float height = punchPose == ReactionPose.PunoJab ? 1.6f : 1.3f; // el jab a la cara, el cross al pecho
                    Vector3 aim = threat.position - transform.position;
                    aim.y = 0f;
                    if (victim != null && distance <= FightReach && Vector3.Angle(transform.forward, aim) < 45f) // de frente y a un brazo
                        victim.Strike(settings.FightPunchForce, gameObject, threat.position + Vector3.up * height);
                }
                if (punchTime >= PunchDuration) body.Show(ReactionPose.Guardia);
                return;
            }
            if (distance > FightClose)
            {
                // Lejos camina; ya cerca se acerca en guardia, con los puños arriba.
                bool close = distance < GuardWalkRange;
                motor.MoveTowards(threat.position, settings.WalkSpeed * (close ? .9f : 1.4f), FightClose * .9f);
                body.Show(close ? ReactionPose.Guardia : ReactionPose.Caminar);
                return;
            }
            motor.Stop();
            body.Show(ReactionPose.Guardia);
            // Solo pega de frente: si todavía está girando hacia él, espera a tenerlo delante.
            Vector3 toThreat = threat.position - transform.position;
            toThreat.y = 0f;
            if (Time.time < nextPunch || Vector3.Angle(transform.forward, toThreat) > 20f) return;
            punchPose = Random.value < .55f ? ReactionPose.PunoJab : ReactionPose.PunoCross;
            punchTime = 0f;
            punchLanded = false;
            nextPunch = Time.time + Random.Range(settings.FightPunchEvery.x, settings.FightPunchEvery.y);
            body.Show(punchPose);
        }

        // Lo que denuncia: si vio un arma (o la oyó), un delito; si solo vio golpes de puño, una pelea (1 estrella como mucho).
        private CrimeReportSource ReportKind()
        {
            bool armedNow = threat != null && threat.TryGetComponent(out IArmed weapon) && weapon.WeaponDrawn;
            return sawWeapon || armedNow ? CrimeReportSource.Witness : CrimeReportSource.Fight;
        }

        private bool SeesThreat() => Sightline.Clear(transform.position + Vector3.up * 1.5f, ThreatPosition + Vector3.up * 1.2f);

        private Vector3 ThreatPosition => threat != null ? threat.position : threatPoint;

        private void Update()
        {
            float dt = Time.deltaTime;
            timer -= dt;
            switch (State)
            {
                case ReactionState.Cowering:
                    // Agachado, si la amenaza lleva un rato sin mirarlo, saca el celular a escondidas.
                    distracted = ThreatDistracted() ? distracted + dt : 0f;
                    if (sneaky && !reported && threat != null && distracted >= settings.DistractedSeconds) { Enter(ReactionState.SneakRecording); break; }
                    if ((staff || trapped) && Near(settings.StaffStayDistance)) break; // el personal y quien no tiene salida no se mueven mientras la amenaza siga cerca
                    trapped = false;
                    if (timer <= 0f) Enter(bravery.Cowers && Near(12f) ? ReactionState.Cowering : ReactionState.Leaving);
                    break;
                case ReactionState.Startled:
                    Face(ThreatPosition, dt);
                    if (Near(settings.WitnessMinDistance * .5f)) { Enter(ReactionState.Fleeing); break; }
                    // Solo graba y llama quien ve al tirador: un disparo oído tras una pared (un escondite) no es una denuncia.
                    if (timer <= 0f) Enter(willFilm && SeesThreat() ? ReactionState.Recording : ReactionState.Fleeing);
                    break;
                case ReactionState.SneakRecording:
                    if (!ThreatDistracted()) { Enter(ReactionState.Cowering); break; } // lo miran: esconde el celular
                    call += dt / callSeconds;
                    if (phone != null) phone.Show(call, false);
                    if (call < 1f) break;
                    reported = true;
                    if (reports != null) reports.Raise(ThreatPosition, gameObject, ReportKind());
                    Enter(ReactionState.Cowering);
                    break;
                case ReactionState.Surrendered:
                    if (aimers.Count > 0)
                    {
                        aimers.RemoveWhere(aimer => !aimer || !aimer.activeInHierarchy);
                        if (aimers.Count > 0) break;
                        timer = settings.SurrenderSeconds;
                    }
                    bravery.Recover(settings.BraveryRecovery * dt);
                    // Ya no le apuntan: espera y escapa. Si el arma ya no está a la vista, le basta con menos espera.
                    bool armed = armedThreat != null && armedThreat.WeaponDrawn;
                    // El personal no huye: vuelve a agacharse en su puesto.
                    if (timer <= (armed ? 0f : settings.SurrenderSeconds - settings.SurrenderSecondsUnarmed))
                        Enter(staff ? ReactionState.Cowering : ReactionState.Fleeing);
                    break;
                case ReactionState.OfferingWrists:
                    if (timer <= 0f) Enter(ReactionState.Surrendered); // nadie lo amarró
                    break;
                case ReactionState.Fleeing:
                    motor.MoveAwayFrom(ThreatPosition, FleeSpeed);
                    // Sin salida (encerrado, al fondo o con la amenaza en la puerta): no corre contra los muebles, se agacha.
                    if (motor.Blocked) { trapped = true; Enter(ReactionState.Cowering); break; }
                    // Salió del local y ya está lejos, con la amenaza a la vista: se detiene a grabar y llamar.
                    if (filmsOutside && !motor.OnRoute && !Near(settings.WitnessMinDistance)
                        && Sightline.Clear(transform.position + Vector3.up * 1.5f, ThreatPosition + Vector3.up * 1.2f))
                    {
                        filmsOutside = false;
                        Enter(ReactionState.Recording);
                        break;
                    }
                    if (timer <= 0f) Enter(ReactionState.Leaving);
                    break;
                case ReactionState.Recording:
                    Face(ThreatPosition, dt);
                    if (Near(settings.WitnessMinDistance * .5f)) { Enter(ReactionState.Fleeing); break; } // la amenaza se le viene encima: corta y corre
                    call += dt / callSeconds;
                    if (phone != null) phone.Show(call, call >= settings.FilmShare);
                    // Primero graba con el celular en alto; después se lo lleva a la oreja y habla con la policía.
                    body.Show(call < settings.FilmShare ? ReactionPose.Grabar : ReactionPose.Llamar);
                    if (call < 1f) break; // la denuncia sale solo con la barra llena: si lo matan antes, no llama
                    reported = true;
                    if (reports != null) reports.Raise(ThreatPosition, gameObject, ReportKind());
                    Enter(staff ? ReactionState.Cowering : ReactionState.Fleeing, completedCall: true);
                    break;
                case ReactionState.Staggered:
                    if (timer > 0f) break;
                    motor.Stop();
                    bool armedThreatNow = threat != null && threat.TryGetComponent(out IArmed weapon) && weapon.WeaponDrawn;
                    Enter(fighter == true && !armedThreatNow && body.CanShow(ReactionPose.PunoJab) ? ReactionState.Fighting : ReactionState.Fleeing);
                    break;
                case ReactionState.Fighting:
                    Fight(dt);
                    break;
                case ReactionState.Stunned:
                    if (timer > 0f) break;
                    State = ReactionState.GettingUp;
                    timer = settings.GetUpSeconds;
                    body.Resume(ragdoll.BeginGetUp() ? ReactionPose.LevantarseEspalda : ReactionPose.LevantarseBoca);
                    break;
                case ReactionState.GettingUp:
                    if (timer <= 0f) Enter(tiedBeforeFall ? ReactionState.Tied : ReactionState.Leaving);
                    break;
                case ReactionState.Leaving:
                    if (motor.Blocked) { trapped = true; Enter(ReactionState.Cowering); break; }
                    if (timer <= 0f || !Near(settings.DespawnDistance)) Destroy(gameObject);
                    break;
                case ReactionState.Dead:
                    if (timer <= 0f) Destroy(gameObject);
                    break;
                case ReactionState.Tied:
                    if (!Near(settings.DespawnDistance * 1.5f)) Destroy(gameObject);
                    break;
            }
        }

        // La amenaza no lo está mirando: le da la espalda o el costado, o hay algo que le tapa la vista.
        private bool ThreatDistracted()
        {
            if (threat == null) return true;
            Vector3 toMe = transform.position - threat.position;
            toMe.y = 0f;
            return Vector3.Angle(threat.forward, toMe) > settings.DistractedAngle
                   || !Sightline.Clear(threat.position + Vector3.up * 1.6f, transform.position + Vector3.up * .9f);
        }

        private bool Near(float meters) => threat != null && (threat.position - transform.position).sqrMagnitude < meters * meters;
    }
}
