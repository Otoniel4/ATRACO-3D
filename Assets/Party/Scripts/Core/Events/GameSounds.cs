using System;
using UnityEngine;

namespace Alarma.Core.Events
{
    // Sonidos puntuales del juego que no salen de un canal de eventos (la recarga, la caja registradora, un clic del menú).
    // Va al final para no cambiar los valores guardados en el banco de sonidos.
    public enum SoundCue
    {
        UiClick, UiConfirm, UiError, Cash, Sold, Gunshot, Explosion, GlassBreak, Breakage, EmptyClick, Reload,
        Hurt, Punch, Footstep, Whistle, StarUp, StarsCleared, EmpZap, SmokeHiss, Taser, Grapple, Alarm, CityAmbience,
        ChaseMusic, Engine, Objective, Surrender, Crash
    }

    // Bus de sonidos (Observer estático): cualquier sistema pide «suena esto aquí» sin conocer quién lo reproduce. Lo
    // escucha GameAudio (Alarma.Audio). Se justifica como estático porque hay decenas de emisores pequeños (armas, cajas,
    // interfaz) y conectar un asset a cada uno no aporta nada; con red, cada máquina reproduce lo que pasa en su juego.
    public static class GameSounds
    {
        // Sonido en un punto del mundo (posición null: sonido de interfaz, sin lugar).
        public static event Action<SoundCue, Vector3?, float> Played;
        // Un sonido continuo pegado a algo (la alarma de un local, el motor del auto): encender, apagar y ajustar el tono.
        public static event Action<SoundCue, Transform, bool> LoopChanged;
        public static event Action<SoundCue, Transform, float> LoopPitch;

        public static void Play(SoundCue cue, float volume = 1f) => Played?.Invoke(cue, null, volume);
        public static void Play(SoundCue cue, Vector3 position, float volume = 1f) => Played?.Invoke(cue, position, volume);
        public static void Loop(SoundCue cue, Transform owner, bool on) { if (owner != null) LoopChanged?.Invoke(cue, owner, on); }
        public static void Pitch(SoundCue cue, Transform owner, float pitch) { if (owner != null) LoopPitch?.Invoke(cue, owner, pitch); }

        // Al entrar a Play sin recargar el dominio, sin oyentes de la partida anterior.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() { Played = null; LoopChanged = null; LoopPitch = null; }
    }
}
