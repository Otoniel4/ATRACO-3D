using UnityEngine;
using Alarma.AI.Reactions;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Core.Sets;

namespace Alarma.AI.Security
{
    // Guardia de un local (Task 14): cuida su puesto y, si ve a alguien con un arma en la mano o hay disparos o gritos
    // cerca, lo persigue y le pega con la porra; nunca dispara. Es el contexto del patrón State (GuardStates.cs: en el
    // puesto, perseguir, golpear, caído, volver). Encuentra a los sospechosos por SuspectSet y los trata por sus
    // interfaces (IDetectable, IArmed, IDamageable, IArrestable). No llama a la policía: la llaman los testigos con
    // celular, el personal del local (botón o alarma) o la cámara que ve el delito. Con red, corre solo en el host.
    public sealed class SecurityGuard : MonoBehaviour, IHitPointDamageable
    {
        private const float LookInterval = .25f, EyeHeight = 1.6f;
        [SerializeField] private GuardSettings settings;
        [SerializeField] private NpcVitality vitality;
        [SerializeField] private NpcFleeMotor motor;
        [SerializeField] private GuardBody body;
        [SerializeField] private NpcRagdoll ragdoll;
        [SerializeField] private SentryLook sentry;
        [SerializeField] private SuspectSet suspects;
        [SerializeField] private NoiseChannel noise;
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
        public IDamageable Victim { get; private set; }
        public IArrestable Arrestable { get; private set; }
        public IKnockable Knockable { get; private set; }

        public void Configure(GuardSettings guardSettings, NpcFleeMotor movement, GuardBody visual, NpcRagdoll fall, SentryLook look,
            SuspectSet set, NoiseChannel noiseChannel, NpcVitality health = null)
        {
            vitality = health; settings = guardSettings; motor = movement; body = visual; ragdoll = fall; sentry = look; suspects = set; noise = noiseChannel;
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

        // Un disparo lo mata; muerto no recibe más.

        // El cuerpo desaparece: se pone de pie en su puesto, oculto y sin chocar con nada, hasta Reappear.
        public void Vanish()
        {
            ragdoll.Restore();
            motor.Stop();
            transform.SetPositionAndRotation(Post, PostFacing);
            Suspect = null; detectable = null; Victim = null; Arrestable = null; Knockable = null;
            hiddenRenderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(), r => r.enabled);
            hiddenColliders = System.Array.FindAll(GetComponentsInChildren<Collider>(), c => c.enabled);
            foreach (var shown in hiddenRenderers) shown.enabled = false;
            foreach (var solid in hiddenColliders) solid.enabled = false;
        }

        // Llega el guardia nuevo: vuelve a verse y a ocupar lugar tal como estaba antes de Vanish.
        public void Reappear()
        {
            if (vitality != null) vitality.Restore(); // el guardia nuevo llega con la vida completa
            foreach (var shown in hiddenRenderers) if (shown != null) shown.enabled = true;
            foreach (var solid in hiddenColliders) if (solid != null) solid.enabled = true;
            hiddenRenderers = System.Array.Empty<Renderer>();
            hiddenColliders = System.Array.Empty<Collider>();
        }

        public void TakeDamage(float amount, GameObject instigator) => TakeDamage(amount, instigator, transform.position + Vector3.up * 1.2f);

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
                Engage(candidate);
                Change(new GuardDrawState());
                return;
            }
        }

        // Disparos y gritos cerca de su puesto: va por quien los causó.
        private void Hear(NoiseEvent sound)
        {
            if (state == null || !state.Watches || sound.Source == null) return;
            if ((sound.Position - Post).sqrMagnitude > settings.HearRange * settings.HearRange) return;
            var seen = sound.Source.GetComponent<IDetectable>();
            if (seen == null || !seen.IsDetectable) return; // un agente de policía disparando no es un sospechoso
            Engage(sound.Source);
            Change(new GuardDrawState());
        }

        private void Engage(GameObject suspect)
        {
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
