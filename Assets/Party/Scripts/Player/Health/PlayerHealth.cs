using System;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Sets;
using Alarma.Core.Settings;

namespace Alarma.Player.Health
{
    // Surrendered: de rodillas con las manos en alto (X); la policía lo arresta sin dispararle. Va al final para no
    // cambiar los valores guardados de los otros estados.
    public enum LifeState { Alive, Downed, Arrested, Surrendered }

    // Vida del jugador con tres estados: vivo, derribado (a 0 de vida, no puede moverse y la policía puede arrestarlo)
    // y arrestado. Solo lleva la cuenta y avisa con eventos: la interfaz, el cuerpo y el movimiento escuchan.
    // Se anota en el conjunto de sospechosos para que la policía lo encuentre. Con red, estas decisiones serán del host.
    public sealed class PlayerHealth : MonoBehaviour, IDamageable, IArrestable, IDetectable
    {
        [SerializeField] private HealthSettings settings;
        [SerializeField] private SuspectSet suspects;
        [SerializeField, Tooltip("Punto del cuerpo al que miran y apuntan (pecho).")] private Transform detectionPoint;
        [SerializeField, Tooltip("Dificultad elegida: escala el daño recibido.")] private DifficultySelection difficulty;
        private float health, timer;

        public LifeState State { get; private set; } = LifeState.Alive;
        public float Normalized => settings != null ? health / settings.MaxHealth : 0f;
        // Segundos que faltan para levantarse (derribado) o para quedar libre (arrestado).
        public float SecondsLeft => State == LifeState.Alive || State == LifeState.Surrendered ? 0f : Mathf.Max(0f, timer);
        // Se lo puede arrestar derribado o rendido.
        public bool CanBeArrested => State == LifeState.Downed || State == LifeState.Surrendered;
        public bool Surrendered => State == LifeState.Surrendered;
        public bool IsDetectable => State != LifeState.Arrested;
        public Transform DetectionPoint => detectionPoint != null ? detectionPoint : transform;
        public event Action<float> HealthChanged;
        // Estado anterior y nuevo.
        public event Action<LifeState, LifeState> StateChanged;
        // Recibió un golpe o un disparo: cuánto y de quién (el cuerpo reacciona hacia el lado contrario).
        public event Action<float, GameObject> Hurt;

        public void Configure(HealthSettings healthSettings, SuspectSet set, Transform chest)
        {
            settings = healthSettings; suspects = set; detectionPoint = chest;
        }

        public void UseDifficulty(DifficultySelection selection) => difficulty = selection;

        private void Awake() => health = settings != null ? settings.MaxHealth : 0f;
        private void OnEnable() { if (suspects != null) suspects.Add(gameObject); }
        private void OnDisable() { if (suspects != null) suspects.Remove(gameObject); }

        public void TakeDamage(float amount, GameObject instigator)
        {
            if ((State != LifeState.Alive && State != LifeState.Surrendered) || amount <= 0f) return;
            if (difficulty != null) amount *= difficulty.DamageTaken;
            SetHealth(health - amount);
            Hurt?.Invoke(amount, instigator);
            Alarma.Core.Events.GameSounds.Play(Alarma.Core.Events.SoundCue.Hurt, transform.position + Vector3.up * 1.2f);
            if (health > 0f) return;
            timer = settings.DownedSeconds;
            Enter(LifeState.Downed);
        }

        public void Arrest(GameObject officer)
        {
            if (!CanBeArrested) return;
            timer = settings.ArrestSeconds;
            Enter(LifeState.Arrested);
        }

        // Se rinde: manos en alto, quieto. Solo de pie y libre.
        public bool Surrender()
        {
            if (State != LifeState.Alive) return false;
            Enter(LifeState.Surrendered);
            Alarma.Core.Events.GameSounds.Play(Alarma.Core.Events.SoundCue.Surrender, transform.position);
            return true;
        }

        // Deja de rendirse y vuelve a moverse (la policía que lo encañonaba vuelve a perseguirlo).
        public void StandUp() { if (State == LifeState.Surrendered) Enter(LifeState.Alive); }

        // Entró a la celda: desde ahora cuentan los segundos de condena (el anuncio del arresto no se descuenta).
        public void BeginSentence()
        {
            if (State != LifeState.Arrested) return;
            timer = settings.ArrestSeconds;
            SetHealth(settings.MaxHealth); // en la celda lo atienden: no queda a 0 de vida
        }

        private void Update()
        {
            if (State == LifeState.Alive || State == LifeState.Surrendered) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            // Derribado sin arresto: se levanta malherido. Arrestado: queda libre con la vida completa.
            SetHealth(State == LifeState.Downed ? settings.RecoverHealth : settings.MaxHealth);
            Enter(LifeState.Alive);
        }

        private void SetHealth(float value)
        {
            health = Mathf.Clamp(value, 0f, settings.MaxHealth);
            HealthChanged?.Invoke(Normalized);
        }

        private void Enter(LifeState next)
        {
            var previous = State;
            State = next;
            StateChanged?.Invoke(previous, next);
        }
    }
}
