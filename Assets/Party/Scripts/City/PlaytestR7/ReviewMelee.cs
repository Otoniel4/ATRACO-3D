using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Player.Health;
using Alarma.Player.Items;
using UnityEngine;

namespace Alarma.City.Playtest
{
    // Pelea a puño limpio, solo con las manos vacías (sin nada elegido en la barra o con el objeto guardado):
    // - Clic derecho sostenido: guardia (puños frente a la cara). En guardia, un golpe de frente quita mucha menos vida.
    // - Clic izquierdo: golpe. Seguidos forman un combo: jab, cross, gancho y uppercut, y vuelve a empezar.
    // Elige a la persona más cercana delante, gira hacia ella y da un paso corto si está a un brazo y medio; el golpe
    // solo conecta de cerca. El cuerpo usa clips de Mixamo (capa «Combate», MeleeAnimator); el uppercut curva el brazo
    // con IK sobre el clip del cross. También recibe golpes (IStrikeable): retrocede, se dobla y pierde vida.
    // Pegar hace ruido: los civiles cerca se asustan y pueden llamar.
    [DefaultExecutionOrder(98)] // después de las poses de manos (95–97): el golpe manda sobre los brazos
    public sealed class ReviewMelee : MonoBehaviour, IMeleePose, IStrikeable
    {
        private enum Move { Jab, Cross, Hook, Uppercut }

        private const int PeopleLayer = 29;
        private const float Reach = 1.0f, StepReach = 1.6f, SearchRadius = 1.9f, LungeSpeed = 2.6f;
        private const float ComboSeconds = .6f, NoiseRadius = 14f, TurnSpeed = 900f;
        private const float ProvokeReach = 2.4f, ProvokeEvery = .25f;
        private const float PunchDamage = 7f, GuardShare = .25f, FlinchSeconds = .38f, KnockSpeed = 2.4f;
        [SerializeField] private ReviewInput input;
        [SerializeField] private ReviewPlayerMotor motor;
        [SerializeField] private ReviewCharacterView rig;
        [SerializeField] private ReviewCamera view;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private PlayerInventory inventory;
        private readonly Collider[] nearby = new Collider[24];
        private readonly System.Collections.Generic.HashSet<IProvokable> provoked = new();
        private float nextProvoke;
        private readonly Transform[] posed = new Transform[4];
        private readonly Quaternion[] poses = new Quaternion[4];
        private int posedCount, comboStep;
        private float time = float.PositiveInfinity, lastPunch = -10f, flinch = float.PositiveInfinity;
        private bool landed, guarding, flinchHead;
        private Move move;
        private IStrikeable target;
        private Transform targetBody;

        // Verdadero mientras dura el golpe: otros sistemas pueden esperar a que termine.
        public bool Punching => time < Duration;

        public MeleePose Pose => flinch < FlinchSeconds ? (flinchHead ? MeleePose.HitHead : MeleePose.HitChest)
            : Punching ? move switch { Move.Jab => MeleePose.Jab, Move.Hook => MeleePose.Hook, _ => MeleePose.Cross }
            : guarding ? MeleePose.Guard : MeleePose.None;

        public float PoseProgress => flinch < FlinchSeconds ? flinch / FlinchSeconds : Punching ? time / Duration : 0f;

        // Duración y momento del contacto de cada golpe (en segundos), ajustados a los clips: el jab es el más rápido.
        // Clips de Mixamo: el puño llega a la mitad del jab y a un tercio del cross y del gancho (medido en Blender);
        // el uppercut usa el cross con el brazo curvado por IK.
        private float Duration => move switch { Move.Jab => .6f, Move.Cross => .8f, Move.Hook => .8f, _ => .8f };
        private float ContactAt => Duration * (move == Move.Jab ? .55f : move == Move.Hook ? .35f : .32f);
        private float Force => move switch { Move.Jab => .8f, Move.Cross => 1.1f, Move.Hook => 1f, _ => 1.3f };

        public void Configure(ReviewInput controls, ReviewPlayerMotor body, ReviewCharacterView character, ReviewCamera camera,
            PlayerHealth playerHealth, NoiseChannel noiseChannel, PlayerInventory items)
        {
            input = controls; motor = body; rig = character; view = camera; health = playerHealth; noise = noiseChannel; inventory = items;
        }

        private void OnDisable() { Restore(); time = flinch = float.PositiveInfinity; guarding = false; if (motor != null) motor.GuardFacing = false; }

        private void Update()
        {
            Restore();
            flinch += Time.deltaTime;
            bool able = CanFight();
            guarding = able && input.AimHeld;
            // En guardia se desplaza mirando al frente (atrás y de costado); durante el golpe gira hacia el blanco.
            if (motor != null) motor.GuardFacing = guarding && !Punching;
            if (!guarding) provoked.Clear();
            else if (Time.time >= nextProvoke) { nextProvoke = Time.time + ProvokeEvery; Provoke(); }
            if (Punching)
            {
                time += Time.deltaTime;
                Face();
                if (!landed && time >= ContactAt) Land();
                return;
            }
            if (able && flinch >= FlinchSeconds && input.UsePressed) Begin();
        }

        // Manos vacías, vivo, de pie y libre (ni sentado, ni derribado, ni en una acción de cuerpo entero).
        private bool CanFight()
        {
            if (input == null || !input.Active) return false;
            if (health != null && health.State != LifeState.Alive) return false;
            if (motor != null && (motor.Blocked || motor.Seated || motor.HoldStill)) return false;
            var items = inventory != null ? inventory.Inventory : null;
            return items == null || items.ActiveStack.IsEmpty;
        }

        private void Begin()
        {
            // La ventana del combo cuenta desde que terminó el golpe anterior (no desde el clic): así quien espera a
            // que acabe el jab sigue con el cross, el gancho y el uppercut; si pasó, empieza otra vez con el jab.
            comboStep = Time.time - lastPunch > ComboSeconds ? 0 : (comboStep + 1) % 4;
            move = (Move)comboStep;
            lastPunch = Time.time + Duration;
            time = 0f;
            landed = false;
            targetBody = Pick(out target);
            if (targetBody == null || motor == null) return;
            Vector3 gap = Flat(targetBody.position - transform.position);
            if (gap.magnitude > Reach * .85f) motor.Knock(gap.normalized * LungeSpeed); // paso corto hacia el blanco
        }

        // La persona golpeable más cercana en un cono de ~60° hacia donde mira la cámara, a un paso como mucho.
        private Transform Pick(out IStrikeable found)
        {
            found = null;
            Transform best = null;
            Vector3 ahead = Flat(view != null ? view.transform.forward : transform.forward).normalized;
            float bestScore = StepReach;
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, SearchRadius, nearby, 1 << PeopleLayer,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var strikeable = nearby[i].GetComponentInParent<IStrikeable>();
                if (strikeable == null || !(strikeable is Component part) || part.transform.IsChildOf(transform)) continue;
                Vector3 gap = Flat(part.transform.position - transform.position);
                float distance = gap.magnitude;
                if (distance > .05f && Vector3.Dot(gap / distance, ahead) < .5f) continue;
                if (distance >= bestScore) continue;
                bestScore = distance; best = part.transform; found = strikeable;
            }
            return best;
        }

        // En guardia y de cerca, frente a alguien: se entera de que lo buscan para pelear (una vez por guardia).
        private void Provoke()
        {
            Vector3 ahead = Flat(view != null ? view.transform.forward : transform.forward).normalized;
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, ProvokeReach, nearby, 1 << PeopleLayer,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var person = nearby[i].GetComponentInParent<IProvokable>();
                if (person == null || !(person is Component part) || part.transform.IsChildOf(transform) || provoked.Contains(person)) continue;
                Vector3 gap = Flat(part.transform.position - transform.position);
                if (gap.magnitude > .05f && Vector3.Dot(gap.normalized, ahead) < .5f) continue;
                provoked.Add(person);
                person.Provoke(gameObject);
            }
        }

        private void Face()
        {
            if (targetBody == null || time > ContactAt + .05f) return;
            Vector3 gap = Flat(targetBody.position - transform.position);
            if (gap.sqrMagnitude < .0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(gap), TurnSpeed * Time.deltaTime);
        }

        private void Land()
        {
            landed = true;
            // Jab, gancho y uppercut van a la cara; el cross, al pecho.
            float height = move == Move.Cross ? 1.3f : 1.6f;
            Vector3 fist = transform.position + Vector3.up * height + transform.forward * .55f;
            if (target == null || targetBody == null || !targetBody.gameObject.activeInHierarchy) return;
            if (Flat(targetBody.position - transform.position).magnitude > Reach + .25f) return; // se alejó: golpe al aire
            target.Strike(Force, gameObject, fist);
            GameSounds.Play(SoundCue.Punch, fist);
            if (view != null) view.Jolt(.25f + .1f * Force, move is Move.Jab or Move.Hook ? -.5f : .5f);
            if (noise != null) noise.Raise(fist, NoiseRadius, NoiseKind.Scream, gameObject);
        }

        // Golpe recibido (un civil que se defiende): en guardia y de frente se para casi todo; si no, retrocede y se dobla.
        public void Strike(float force, GameObject attacker, Vector3 point)
        {
            if (health == null || health.State != LifeState.Alive) return;
            Vector3 away = Flat(transform.position - (attacker != null ? attacker.transform.position : point));
            away = away.sqrMagnitude > .0001f ? away.normalized : -transform.forward;
            bool blocked = guarding && Vector3.Dot(transform.forward, -away) > .3f;
            health.TakeDamage(PunchDamage * force * (blocked ? GuardShare : 1f), attacker);
            GameSounds.Play(SoundCue.Punch, point);
            if (motor != null) motor.Knock(away * KnockSpeed * force * (blocked ? .35f : 1f));
            if (view != null) view.Jolt(blocked ? .15f : .45f, Random.value < .5f ? -.6f : .6f);
            if (blocked) return;
            time = float.PositiveInfinity; // el golpe que estaba dando se corta
            flinch = 0f;
            flinchHead = point.y - transform.position.y > 1.45f;
        }

        private void LateUpdate()
        {
            if (!Punching || rig == null || move != Move.Uppercut) return; // el gancho ya tiene su clip
            // Curva del brazo sobre el clip: sube y baja alrededor del contacto.
            float t = time / Duration, contact = ContactAt / Duration;
            float weight = Ease(contact * .3f, contact, t) * (1f - Ease(contact + .1f, .9f, t));
            if (weight <= .001f) return;
            // Uppercut con la derecha: el puño baja a la cintura y sube hasta el mentón del otro.
            Transform upper = rig.RightUpperArm, lower = rig.RightLowerArm, hand = rig.RightPalm;
            if (upper == null || lower == null || hand == null) return;
            Keep(upper); Keep(lower);
            float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            Vector3 forward = transform.forward, inward = -transform.right, up = Vector3.up;
            float swing = Ease(contact * .3f, contact, t);
            Vector3 spot = upper.position + forward * (length * Mathf.Lerp(.35f, .7f, swing)) + up * (length * Mathf.Lerp(-.55f, .12f, swing)) + inward * (length * .2f);
            Vector3 elbow = -up - inward * .4f;
            TwoBoneIk.Solve(upper, lower, hand, spot, elbow, weight);
        }

        private void Keep(Transform bone)
        {
            if (posedCount >= posed.Length) return;
            for (int i = 0; i < posedCount; i++) if (posed[i] == bone) return;
            posed[posedCount] = bone;
            poses[posedCount++] = bone.localRotation;
        }

        // Devuelve la pose antes de que la animación del cuadro siguiente la vuelva a escribir.
        private void Restore()
        {
            for (int i = posedCount - 1; i >= 0; i--) if (posed[i] != null) posed[i].localRotation = poses[i];
            posedCount = 0;
        }

        private static float Ease(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
