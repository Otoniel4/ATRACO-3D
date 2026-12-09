using System.Collections.Generic;
using Alarma.Core.Events;
using UnityEngine;

namespace Alarma.Audio
{
    // Reproduce todo el sonido del juego. Escucha:
    // - el bus GameSounds (recarga, caja, interfaz, golpes, pasos…),
    // - el canal de ruido (disparos, explosiones y roturas de cualquiera, donde ocurren),
    // - el canal de alerta (la campana de la alarma suena en el local mientras dura la alarma),
    // - el nivel de búsqueda (aviso al subir una estrella y música de persecución mientras haya estrellas).
    // Los sonidos en el mundo usan un grupo de fuentes 3D reutilizables (patrón Object Pool); el fondo de ciudad y la
    // música van en fuentes 2D propias. No conoce a quién emite: solo los eventos (inversión de dependencias).
    public sealed class GameAudio : MonoBehaviour
    {
        private const int PoolSize = 24;
        private const float MusicFade = .6f;
        [SerializeField] private SoundBank bank;
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private AlertChannel alerts;
        [SerializeField] private WantedLevelChannel wanted;
        private readonly Queue<AudioSource> pool = new Queue<AudioSource>();
        private readonly Dictionary<(SoundCue, Transform), AudioSource> loops = new Dictionary<(SoundCue, Transform), AudioSource>();
        private AudioSource ui, ambience, music;
        private int lastStars;
        private float musicTarget;

        public void Configure(SoundBank soundBank, NoiseChannel noiseChannel, AlertChannel alertChannel, WantedLevelChannel wantedLevel)
        {
            bank = soundBank; noise = noiseChannel; alerts = alertChannel; wanted = wantedLevel;
        }

        private void Awake()
        {
            for (int i = 0; i < PoolSize; i++) pool.Enqueue(NewSource("Sonido 3D", true));
            ui = NewSource("Interfaz", false);
            ambience = NewSource("Fondo de ciudad", false);
            ambience.loop = true;
            music = NewSource("Música de persecución", false);
            music.loop = true;
        }

        private void Start()
        {
            if (bank == null) return;
            ambience.clip = bank.Clip(SoundCue.CityAmbience);
            ambience.volume = bank.AmbienceVolume;
            ambience.Play();
            music.clip = bank.Clip(SoundCue.ChaseMusic);
            music.volume = 0f;
        }

        private void OnEnable()
        {
            GameSounds.Played += OnPlayed;
            GameSounds.LoopChanged += OnLoop;
            GameSounds.LoopPitch += OnPitch;
            if (noise != null) noise.Raised += OnNoise;
            if (alerts != null) alerts.Raised += OnAlert;
            if (wanted != null) wanted.Changed += OnStars;
        }

        private void OnDisable()
        {
            GameSounds.Played -= OnPlayed;
            GameSounds.LoopChanged -= OnLoop;
            GameSounds.LoopPitch -= OnPitch;
            if (noise != null) noise.Raised -= OnNoise;
            if (alerts != null) alerts.Raised -= OnAlert;
            if (wanted != null) wanted.Changed -= OnStars;
        }

        private void Update()
        {
            // La música entra y sale suave; con la pausa (tiempo detenido) sigue sonando el mismo volumen.
            if (bank == null) return;
            float target = musicTarget * bank.MusicVolume;
            music.volume = Mathf.MoveTowards(music.volume, target, Time.unscaledDeltaTime * bank.MusicVolume / MusicFade);
            if (music.volume <= 0f && music.isPlaying) music.Stop();
            else if (music.volume > 0f && !music.isPlaying) music.Play();
            // Las alarmas de objetos destruidos o apagados se apagan solas.
            List<(SoundCue, Transform)> gone = null;
            foreach (var pair in loops)
                if (pair.Key.Item2 == null || !pair.Key.Item2.gameObject.activeInHierarchy) (gone ??= new List<(SoundCue, Transform)>()).Add(pair.Key);
            if (gone != null) foreach (var key in gone) StopLoop(key);
        }

        // ---- Oyentes ----

        private void OnPlayed(SoundCue cue, Vector3? position, float volume)
        {
            if (bank == null) return;
            var clip = bank.Clip(cue);
            float level = bank.Volume(cue) * volume;
            if (position == null) { ui.PlayOneShot(clip, level); return; }
            PlayAt(clip, position.Value, level, cue == SoundCue.Footstep ? 12f : 40f, cue == SoundCue.Footstep ? Random.Range(.9f, 1.1f) : Random.Range(.96f, 1.04f));
        }

        // Disparos, explosiones y roturas: se oyen hasta el radio del ruido (más lejos, más suave).
        private void OnNoise(NoiseEvent sound)
        {
            if (bank == null) return;
            SoundCue cue;
            switch (sound.Kind)
            {
                case NoiseKind.Gunshot: cue = SoundCue.Gunshot; break;
                case NoiseKind.Explosion: cue = SoundCue.Explosion; break;
                case NoiseKind.Breakage: cue = SoundCue.Breakage; break;
                default: return; // los gritos todavía no tienen sonido propio
            }
            // Una escopeta o un rifle (más alcance) suenan un poco más graves y fuertes.
            float pitch = Mathf.Lerp(1.1f, .85f, Mathf.InverseLerp(25f, 60f, sound.Radius)) * Random.Range(.96f, 1.04f);
            PlayAt(bank.Clip(cue), sound.Position, bank.Volume(cue), Mathf.Max(20f, sound.Radius * 1.5f), pitch);
        }

        private void OnAlert(AlertStatus status)
        {
            if (status.Place == null) return;
            bool ringing = status.Level == AlertLevel.Alarm || status.Level == AlertLevel.PoliceOnTheWay || status.Level == AlertLevel.Assault;
            OnLoop(SoundCue.Alarm, status.Place.transform, ringing);
        }

        private void OnStars(int stars)
        {
            if (stars > lastStars) OnPlayed(SoundCue.StarUp, null, 1f);
            else if (stars == 0 && lastStars > 0) OnPlayed(SoundCue.StarsCleared, null, 1f);
            lastStars = stars;
            musicTarget = stars > 0 ? Mathf.Lerp(.6f, 1f, stars / 5f) : 0f;
        }

        private void OnLoop(SoundCue cue, Transform owner, bool on)
        {
            var key = (cue, owner);
            if (!on) { StopLoop(key); return; }
            if (bank == null || loops.ContainsKey(key)) return;
            var source = NewSource("Bucle " + cue, true);
            source.transform.SetParent(owner, false);
            source.loop = true;
            source.clip = bank.Clip(cue);
            source.volume = bank.Volume(cue) * (cue == SoundCue.Alarm ? .7f : .5f);
            source.maxDistance = cue == SoundCue.Alarm ? 70f : 35f;
            source.Play();
            loops[key] = source;
        }

        private void OnPitch(SoundCue cue, Transform owner, float pitch)
        {
            if (loops.TryGetValue((cue, owner), out var source) && source != null) source.pitch = pitch;
        }

        // ---- Fuentes ----

        private void StopLoop((SoundCue, Transform) key)
        {
            if (!loops.TryGetValue(key, out var source)) return;
            loops.Remove(key);
            if (source != null) Destroy(source.gameObject);
        }

        private void PlayAt(AudioClip clip, Vector3 position, float volume, float maxDistance, float pitch)
        {
            if (clip == null || volume <= 0f) return;
            var source = pool.Dequeue();
            pool.Enqueue(source); // la más vieja se reutiliza si todas están ocupadas
            source.transform.position = position;
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.maxDistance = maxDistance;
            source.Play();
        }

        private AudioSource NewSource(string name, bool spatial)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = spatial ? 1f : 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = 40f;
            source.dopplerLevel = 0f;
            return source;
        }
    }
}
