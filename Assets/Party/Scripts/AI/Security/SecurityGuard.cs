using UnityEngine;
using Alarma.AI.Reactions;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Core.Sets;
using Alarma.Core.Settings;

namespace Alarma.AI.Security
{
    // Guardia de un local (Task 14): cuida su puesto y, si ve a alguien con un arma en la mano o hay disparos o gritos
    // cerca, lo persigue y le pega con la porra; nunca dispara. Es el contexto del patrón State (GuardStates.cs: en el
    // puesto, perseguir, golpear, caído, volver). Encuentra a los sospechosos por SuspectSet y los trata por sus
    // interfaces (IDetectable, IArmed, IDamageable, IArrestable). No llama a la policía: la llaman los testigos con
    // celular, el personal del local (botón o alarma) o la cámara que ve el delito. Con red, corre solo en el host.
    public sealed class SecurityGuard : MonoBehaviour, IHitPointDamageable, IItemTarget, IIntimidatable, IDescribable, IStrikeable
    {
        // Lo que lo aturde: la granada aturdidora y el dardo del táser (el táser del GDD sirve contra guardias).
        private const string FlashBang = "aturdidora", Taser = "taser", ZipTies = "bridas";
        private const float FlashSeconds = 5f, TaserSeconds = 6f, TiedSeconds = 120f;
        private const float LookInterval = .25f, EyeHeight = 1.6f;
        [SerializeField] private GuardSettings settings;
        [SerializeField] private NpcVitality vitality;
        [SerializeField] private NpcFleeMotor motor;
        [SerializeField] private GuardBody body;
        [SerializeField] private NpcRagdoll ragdoll;
        [SerializeField] private SentryLook sentry;
        [SerializeField] private SuspectSet suspects;
        [SerializeField] private NoiseChannel noise;
        [SerializeField, Tooltip("Dificultad: cuánto sigue rendido después de que le dejan de apuntar.")] private DifficultySelection difficulty;
        private readonly System.Collections.Generic.HashSet<GameObject> aimers = new System.Collections.Generic.HashSet<GameObject>();
        private GuardHandsUp hands;
        private GuardState state;
        private IDetectable detectable;
        private float nextLook;
        private Renderer[] hiddenRenderers = System.Array.Empty<Renderer>();
        private Collider[] hiddenColliders = System.Array.Empty<Collider>();

        public GuardSettings Settings => settings;
        public NpcFleeMotor Motor => motor;
        public GuardBody Body => body;
        public NpcRagdoll Ragdoll => ragdoll;
        public SentryLook Sentry => sentry;
        public Vector3 Post { get; private set; }
        public Quaternion PostFacing { get; private set; }
        public GameObject Suspect { get; private set; }
        public bool Provoked { get; private set; }
        internal void Calm() => Provoked = false;
        public IDamageable Victim { get; private set; }
        public IArrestable Arrestable { get; private set; }
        public IKnockable Knockable { get; private set; }
        public GuardHandsUp Hands => hands;
        // Alguien le está apuntando con un arma ahora mismo.
        public bool Aimed { get { aimers.RemoveWhere(a => a == null); return aimers.Count > 0; } }
        public float ComplianceSeconds => difficulty != null ? difficulty.GuardComplianceSeconds : 6f;
        public bool Complying => state is GuardComplyState;
        private StrikeTally punches;
        private BeatingTally beating;
        public bool Tied => state is GuardTiedState;
        public bool Down => state is GuardDeadState || state is GuardStunnedState;

        public void Configure(GuardSettings guardSettings, NpcFleeMotor movement, GuardBody visual, NpcRagdoll fall, SentryLook look,
            SuspectSet set, NoiseChannel noiseChannel, NpcVitality health = null)
        {
            vitality = health; settings = guardSettings; motor = movement; body = visual; ragdoll = fall; sentry = look; suspects = set; noise = noiseChannel;
        }

        public string DescribeTitle => "Guardia de seguridad";

        public string Describe(GameObject viewer)
        {
            if (Tied) return "Amarrado: no puede dar la alarma ni atacarte por un buen rato.";
            if (Down) return "En el piso: aprovecha para robar o amarrarlo cuando se levante y le apuntes.";
            if (Complying) return "Rendido mientras le apuntes. <b>Bridas:</b> amárralo antes de que vuelva a la carga.";
            return "Te ataca con la porra si te ve armado o robando.\n<b>Apúntale de cerca:</b> levanta las manos.\n"
                + "<b>Táser o aturdidora:</b> lo derriban unos segundos. <b>Puños</b> (manos vacías, [Clic izq.]): tres seguidos lo noquean. <b>Bridas</b> (rendido): lo amarras.";
        }

        public void UseDifficulty(DifficultySelection selection) => difficulty = selection;

        private void Awake()
        {
            hands = GetComponent<GuardHandsUp>();
            if (hands == null) { hands = gameObject.AddComponent<GuardHandsUp>(); hands.Configure(GetComponentInChildren<Animator>()); }
        }

        private void Start()
        {
            Post = transform.position;
            PostFacing = transform.rotation;
            Change(new PostState());
        }

        private void OnEnable() { if (noise != null) noise.Raised += Hear; }
        private void OnDisable() { if (noise != null) noise.Raised -= Hear; }

        public void Change(GuardState next)
        {
            state?.Exit(this);
            state = next;
            state.Enter(this);
        }

        private void Update()
        {
            if (state == null) return;
            if (state.Watches && Time.time >= nextLook) { nextLook = Time.time + LookInterval; Watch(); }
            state.Tick(this, Time.deltaTime);
        }

        public bool Accepts(string itemId)
            => state != null && !Down && !Tied && ((itemId == FlashBang || itemId == Taser) || (itemId == ZipTies && Complying));

        public string UseItem(string itemId, GameObject user)
        {
            if (!Accepts(itemId)) return "";
            if (itemId == ZipTies) { Change(new GuardTiedState(TiedSeconds)); return "Guardia amarrado"; }
            if (user != null && user.GetComponent<IDetectable>() != null) Engage(user);
            Change(new GuardStunnedState(user != null ? user.transform.position : transform.position - transform.forward,
                itemId == Taser ? TaserSeconds : FlashSeconds));
            return "Guardia aturdido";
        }

        // Un arma apuntándole de cerca: si lo ve, levanta las manos (GuardComplyState) en vez de atacar. Con la porra contra
        // una pistola, un guardia real obedece; cuando le dejan de apuntar, espera unos segundos y vuelve a la carga.
        public void BeginIntimidation(GameObject instigator)
        {
            if (instigator == null) return;
            aimers.Add(instigator);
            if (state == null || Down || Tied || Complying) return;
            if (state is StrikeState) return; // a mitad del golpe no se frena
            var seen = instigator.GetComponent<IDetectable>();
            if (seen == null || !seen.IsDetectable) return;
            Vector3 eye = transform.position + Vector3.up * EyeHeight;
            if ((seen.DetectionPoint.position - eye).sqrMagnitude > settings.SightRange * settings.SightRange || !Sightline.Clear(eye, seen.DetectionPoint.position)) return;
            Engage(instigator);
            Change(new GuardComplyState());
        }

        public void EndIntimidation(GameObject instigator) => aimers.Remove(instigator);


        // El cuerpo desaparece: se pone de pie en su puesto, oculto y sin chocar con nada, hasta Reappear.
        public void Vanish()
        {
            ragdoll.Restore();
            motor.Stop();
            transform.SetPositionAndRotation(Post, PostFacing);
            Suspect = null; detectable = null; Victim = null; Arrestable = null; Knockable = null;
            aimers.Clear();
            Provoked = false;
            hiddenRenderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(), r => r.enabled);
            hiddenColliders = System.Array.FindAll(GetComponentsInChildren<Collider>(), c => c.enabled);
            foreach (var shown in hiddenRenderers) shown.enabled = false;
            foreach (var solid in hiddenColliders) solid.enabled = false;
        }

        // Llega el guardia nuevo: vuelve a verse y a ocupar lugar tal como estaba antes de Vanish.
        public void Reappear()
        {
            if (vitality != null) vitality.Restore(); // el guardia nuevo llega con la vida completa
            beating.Reset();
            foreach (var shown in hiddenRenderers) if (shown != null) shown.enabled = true;
            foreach (var solid in hiddenColliders) if (solid != null) solid.enabled = true;
            hiddenRenderers = System.Array.Empty<Renderer>();
            hiddenColliders = System.Array.Empty<Collider>();
        }

        public void TakeDamage(float amount, GameObject instigator) => TakeDamage(amount, instigator, transform.position + Vector3.up * 1.2f);

        // Puñetazo: no quita vida. Lo provoca (va por quien le pegó) y si recibe varios seguidos cae noqueado. Rendido o
        // amarrado, un golpe lo tumba igual.
        public void Strike(float force, GameObject attacker, Vector3 point)
        {
            if (state == null || state is GuardDeadState) return;
            Vector3 from = attacker != null ? attacker.transform.position : transform.position - transform.forward;
            // Muchos golpes lo matan, también noqueado en el piso (ahí cada golpe vale el doble).
            if (beating.Hit(force, settings.PunchLethal, Down))
            {
                Casualties.Report(CasualtyKind.Guard, attacker);
                Change(new GuardDeadState(from));
                return;
            }
            if (Down) return;
            if (attacker != null && attacker.GetComponent<IDetectable>() != null) Engage(attacker);
            if (Tied || Complying || punches.Hit(force, settings.PunchToughness))
            {
                Change(new GuardStunnedState(from, settings.KnockoutSeconds));
                return;
            }
            if (state.Watches && Suspect != null) Change(new GuardDrawState());
        }

        // Cada disparo resta vida según la zona; cae recién cuando se queda sin vida. Herido, va por quien le disparó.
        public void TakeDamage(float amount, GameObject instigator, Vector3 point)
        {
            if (state == null || state is GuardDeadState) return;
            if (instigator != null && instigator.GetComponent<IDetectable>() != null) Engage(instigator);
            if (vitality != null && !vitality.Hit(amount, point, out _))
            {
                if (state.Watches && Suspect != null) Change(new GuardDrawState());
                return;
            }
            Casualties.Report(CasualtyKind.Guard, instigator);
            Change(new GuardDeadState(instigator != null ? instigator.transform.position : transform.position - transform.forward));
        }

        // ---- Percepción ----

        // En el puesto: a quien vea con un arma en la mano o una bolsa de botín, lo enfrenta.
        private void Watch()
        {
            if (suspects == null) return;
            foreach (var candidate in suspects.Items)
            {
                if (candidate == null) continue;
                var seen = candidate.GetComponent<IDetectable>();
                if (seen == null || !seen.IsDetectable || !Suspicious.Looks(candidate)) continue;
                Vector3 eye = transform.position + Vector3.up * EyeHeight, point = seen.DetectionPoint.position;
                if ((point - eye).sqrMagnitude > settings.SightRange * settings.SightRange || !Sightline.Clear(eye, point)) continue;
                Engage(candidate, false);
                Change(new GuardDrawState());
                return;
            }
        }

        // Disparos y gritos cerca de su puesto: va por quien los causó.
        private void Hear(NoiseEvent sound)
        {
            if (state == null || !state.Watches || sound.Source == null || !sound.Reaches(Post)) return;
            if ((sound.Position - Post).sqrMagnitude > settings.HearRange * settings.HearRange) return;
            var seen = sound.Source.GetComponent<IDetectable>();
            if (seen == null || !seen.IsDetectable) return; // un agente de policía disparando no es un sospechoso
            Engage(sound.Source);
            Change(new GuardDrawState());
        }

        // provoked: atacó, robó, disparó o le apuntó. Si solo se veía sospechoso (arma a la vista, bolsa), el guardia
        // lo deja ir cuando guarda el arma; una provocación no se olvida hasta que el guardia vuelve a su puesto.
        private void Engage(GameObject suspect, bool provoked = true)
        {
            Provoked = provoked || (Provoked && Suspect == suspect);
            Suspect = suspect;
            detectable = suspect.GetComponent<IDetectable>();
            Victim = suspect.GetComponent<IDamageable>();
            Arrestable = suspect.GetComponent<IArrestable>();
            Knockable = suspect.GetComponent<IKnockable>();
        }

        // Sigue habiendo a quién enfrentar: detectable, de pie y sin haberse ido demasiado lejos del local.
        public bool SuspectActive
            => Suspect != null && detectable != null && detectable.IsDetectable && !(Arrestable != null && Arrestable.CanBeArrested)
               && (Suspect.transform.position - Post).sqrMagnitude <= settings.LeashDistance * settings.LeashDistance;

        // Lo ve ahora: sin paredes en medio (los vidrios de la vidriera no tapan) y dentro de su alcance de vista.
        public bool SeesSuspect()
        {
            if (Suspect == null || detectable == null) return false;
            Vector3 eye = transform.position + Vector3.up * EyeHeight, point = detectable.DetectionPoint.position;
            return (point - eye).sqrMagnitude <= settings.SightRange * settings.SightRange && Sightline.Clear(eye, point);
        }

        internal bool CanStrike(float reach)
        {
            if (!SuspectActive || DistanceTo(Suspect.transform.position) > reach ||
                Mathf.Abs(Suspect.transform.position.y - transform.position.y) > .5f) return false;
            const int solids = ~((1 << 29) | (1 << 30) | (1 << 31));
            return !Physics.Linecast(transform.position + Vector3.up * 1.3f, detectable.DetectionPoint.position,
                solids, QueryTriggerInteraction.Ignore);
        }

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
            if (to.sqrMagnitude > .01f)
                SetFacing(Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 420f * dt));
        }

        internal void SetFacing(Quaternion facing)
        {
            if (motor.AllowsPose(transform.position, facing)) transform.rotation = facing;
        }
    }
}
