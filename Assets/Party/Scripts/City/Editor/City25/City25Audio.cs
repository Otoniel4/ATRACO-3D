using System;
using System.IO;
using System.Linq;
using Alarma.Audio;
using Alarma.Core.Editor;
using Alarma.Core.Events;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Sonido del juego: crea el banco de sonidos la primera vez (Data/Audio/Sonidos.asset, con volúmenes de partida y sin
    // archivos: suena la versión sintetizada) y el reproductor GameAudio conectado a los canales de ruido, alerta y
    // búsqueda. Para usar un sonido descargado, se arrastra el archivo al banco en el Inspector.
    internal static class City25Audio
    {
        private const string BankPath = "Assets/Party/Data/Audio/Sonidos.asset";

        // Volúmenes de partida: lo que se repite mucho (pasos, interfaz) va más bajo.
        private static float StartVolume(SoundCue cue) => cue switch
        {
            SoundCue.Footstep => .35f,
            SoundCue.UiClick => .5f,
            SoundCue.Gunshot => .9f,
            SoundCue.Engine => .45f,
            SoundCue.Alarm => .6f,
            _ => .8f,
        };

        public static GameAudio Place()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (bank == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(BankPath));
                bank = ScriptableObject.CreateInstance<SoundBank>();
                bank.Configure(Enum.GetValues(typeof(SoundCue)).Cast<SoundCue>()
                    .Select(cue => new SoundBank.Entry { cue = cue, volume = StartVolume(cue) }).ToArray());
                AssetDatabase.CreateAsset(bank, BankPath);
            }
            var audio = new GameObject("Sonido del juego").AddComponent<GameAudio>();
            audio.Configure(bank, EventAssets.Noise(), EventAssets.Alerts(), EventAssets.Wanted());
            Debug.Log("Alarma: sonido conectado (banco " + BankPath + ").");
            return audio;
        }
    }
}
