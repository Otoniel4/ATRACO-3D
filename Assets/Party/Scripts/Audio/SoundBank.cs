using System;
using Alarma.Core.Events;
using UnityEngine;

namespace Alarma.Audio
{
    // Banco de sonidos (Data/Audio/Sonidos.asset): volumen de cada sonido y, si se quiere, un archivo propio (por ejemplo
    // uno descargado de Freesound con licencia CC0). Sin archivo, suena la versión sintetizada (ProceduralSounds).
    // Agregar o cambiar un sonido es editar este asset, no el código.
    [CreateAssetMenu(menuName = "Alarma/Audio/Banco de sonidos", fileName = "Sonidos")]
    public sealed class SoundBank : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public SoundCue cue;
            [Tooltip("Archivo propio; vacío usa el sonido sintetizado.")] public AudioClip clip;
            [Range(0f, 1f)] public float volume;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [SerializeField, Range(0f, 1f), Tooltip("Volumen de la música de persecución.")] private float musicVolume = .35f;
        [SerializeField, Range(0f, 1f), Tooltip("Volumen del fondo de ciudad.")] private float ambienceVolume = .25f;

        public float MusicVolume => musicVolume;
        public float AmbienceVolume => ambienceVolume;

        public AudioClip Clip(SoundCue cue)
        {
            foreach (var entry in entries) if (entry.cue == cue && entry.clip != null) return entry.clip;
            return ProceduralSounds.Get(cue);
        }

        public float Volume(SoundCue cue)
        {
            foreach (var entry in entries) if (entry.cue == cue) return entry.volume;
            return 1f;
        }

        // El preparador del editor lo llena una vez con todos los sonidos a volumen completo.
        public void Configure(Entry[] all) => entries = all;
    }
}
