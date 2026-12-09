using System;
using Alarma.Core.Events;
using UnityEngine;

namespace Alarma.Audio
{
    // Sonidos sintetizados por código (ruido, senos y envolventes), para que el juego suene sin archivos descargados.
    // Cada uno se genera una vez y se guarda. Si el banco de sonidos (SoundBank) trae un archivo para ese sonido, se usa
    // el archivo. Semilla fija: siempre suenan igual.
    public static class ProceduralSounds
    {
        private const int Rate = 44100;
        private static readonly AudioClip[] Cache = new AudioClip[Enum.GetValues(typeof(SoundCue)).Length];

        public static AudioClip Get(SoundCue cue)
        {
            int i = (int)cue;
            if (Cache[i] != null) return Cache[i];
            var random = new System.Random(1000 + i);
            float[] data = Build(cue, random);
            var clip = AudioClip.Create("Sintetizado_" + cue, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return Cache[i] = clip;
        }

        public static bool Loops(SoundCue cue) => cue == SoundCue.Alarm || cue == SoundCue.CityAmbience || cue == SoundCue.ChaseMusic || cue == SoundCue.Engine;

        private static float[] Build(SoundCue cue, System.Random r)
        {
            switch (cue)
            {
                case SoundCue.UiClick: return Tone(.045f, t => Sine(1500f, t) * Decay(t, .012f) * .5f);
                case SoundCue.UiConfirm: return Tone(.16f, t => (Sine(t < .07f ? 880f : 1320f, t)) * Decay(t % .07f, .03f) * .45f);
                case SoundCue.UiError: return Tone(.2f, t => Square(150f, t) * (1f - t / .2f) * .25f);
                case SoundCue.Cash: return Tone(.75f, t => (Noise(r) * Decay(t, .015f) * .5f + (Sine(1318f, t) + Sine(1568f, t) * .7f) * Decay(Mathf.Max(0f, t - .05f), .22f) * .35f));
                case SoundCue.Sold: return Tone(.9f, t => Arp(t, new[] { 784f, 988f, 1175f, 1568f }, .11f) * .4f);
                case SoundCue.Objective: return Tone(.6f, t => Arp(t, new[] { 659f, 988f }, .14f) * .35f);
                case SoundCue.Gunshot: return Gunshot(r);
                case SoundCue.Explosion: return Boom(r, 1.6f, .25f);
                case SoundCue.GlassBreak: return Glass(r);
                case SoundCue.Breakage: return Tone(.4f, t => (Noise(r) * .7f + Sine(320f, t) * .5f) * Decay(t, .07f) * .7f);
                case SoundCue.EmptyClick: return Tone(.06f, t => (Noise(r) * .6f + Sine(3200f, t) * .4f) * Decay(t, .006f) * .6f);
                case SoundCue.Reload: return Reload(r);
                case SoundCue.Hurt: return Tone(.25f, t => LowNoise(r, .15f) * Decay(t, .05f) * 1.2f + Sine(110f - t * 120f, t) * Decay(t, .06f) * .5f);
                case SoundCue.Punch: return Tone(.18f, t => (LowNoise(r, .2f) * 1.1f + Sine(95f, t) * .6f) * Decay(t, .035f));
                case SoundCue.Footstep: return Footstep(r);
                case SoundCue.Whistle: return Tone(.9f, t => Sine(2750f + 60f * Sine(28f, t), t) * (.6f + .4f * Sine(28f, t)) * Envelope(t, .9f, .02f, .15f) * .35f);
                case SoundCue.StarUp: return Tone(.35f, t => (Square(t < .15f ? 660f : 880f, t) * .2f + Sine(t < .15f ? 660f : 880f, t) * .3f) * Decay(t % .15f, .09f));
                case SoundCue.StarsCleared: return Tone(.6f, t => Arp(t, new[] { 988f, 784f, 1175f }, .13f) * .3f);
                case SoundCue.EmpZap: return Tone(.55f, t => (Sine(2200f * Mathf.Pow(.08f, t / .55f), t) * .5f + Square(60f, t) * .15f * Noise(r)) * Envelope(t, .55f, .005f, .3f));
                case SoundCue.SmokeHiss: return Tone(1.4f, t => HighNoise(r) * Envelope(t, 1.4f, .05f, .9f) * .35f);
                case SoundCue.Taser: return Tone(.45f, t => (r.NextDouble() < .12 ? 1f : 0f) * (float)(r.NextDouble() * 2 - 1) * Envelope(t, .45f, .01f, .1f) * .8f);
                case SoundCue.Grapple: return Tone(.7f, t => (HighNoise(r) * .35f * Envelope(t, .45f, .01f, .3f)) + (t > .55f ? Sine(240f, t) * Decay(t - .55f, .03f) * .6f : 0f));
                case SoundCue.Crash: return Crash(r);
                case SoundCue.Surrender: return Tone(.3f, t => LowNoise(r, .25f) * Decay(t, .06f) * .6f);
                case SoundCue.Alarm: return AlarmBell();
                case SoundCue.CityAmbience: return Ambience(r);
                case SoundCue.ChaseMusic: return ChaseLoop(r);
                case SoundCue.Engine: return EngineLoop(r);
                default: return new float[Rate / 10];
            }
        }

        // ---- Sonidos compuestos ----

        private static float[] Gunshot(System.Random r)
        {
            float low = 0f;
            return Tone(.55f, t =>
            {
                low += (Noise(r) - low) * .25f; // ruido apagado para el cuerpo del disparo
                float crack = Noise(r) * Decay(t, .012f);
                float body = low * Decay(t, .09f) * 1.6f;
                float thump = Sine(70f, t) * Decay(t, .05f);
                return Mathf.Clamp(crack * .8f + body + thump * .7f, -1f, 1f) * .9f;
            });
        }

        // Choque de autos: golpe grave de chapa, crujido metálico que vibra y unos vidrios sueltos al final.
        private static float[] Crash(System.Random r)
        {
            float low = 0f;
            return Tone(.85f, t =>
            {
                low += (Noise(r) - low) * .08f;
                float thud = (low * 3.2f + Sine(62f, t) * .9f) * Decay(t, .07f);
                float crunch = Noise(r) * (Sine(23f, t) * .5f + .5f) * Decay(t, .11f) * .55f;
                float metal = (Sine(410f, t) * .5f + Sine(633f, t) * .35f + Sine(1170f, t) * .2f) * Decay(t, .16f) * .25f;
                float glass = t > .12f ? HighNoise(r) * Decay(t - .12f, .05f) * .25f : 0f;
                return Mathf.Clamp(thud + crunch + metal + glass, -1f, 1f) * .95f;
            });
        }

        private static float[] Boom(System.Random r, float seconds, float tau)
        {
            float low = 0f;
            return Tone(seconds, t =>
            {
                low += (Noise(r) - low) * .05f;
                return Mathf.Clamp(low * 4f * Decay(t, tau) + Sine(48f, t) * Decay(t, tau * .8f) * .8f + Noise(r) * Decay(t, .02f) * .5f, -1f, 1f);
            });
        }

        private static float[] Glass(System.Random r)
        {
            var pings = new float[9];
            var starts = new float[9];
            for (int i = 0; i < pings.Length; i++) { pings[i] = 2000f + (float)r.NextDouble() * 4500f; starts[i] = (float)r.NextDouble() * .35f; }
            return Tone(.9f, t =>
            {
                float s = HighNoise(r) * Decay(t, .05f) * .6f;
                for (int i = 0; i < pings.Length; i++)
                    if (t >= starts[i]) s += Sine(pings[i], t) * Decay(t - starts[i], .08f) * .18f;
                return Mathf.Clamp(s, -1f, 1f);
            });
        }

        private static float[] Reload(System.Random r)
        {
            // Sale el cargador, entra el nuevo y se tira de la corredera.
            float[] clicks = { .05f, .45f, .78f, .86f };
            return Tone(1f, t =>
            {
                float s = 0f;
                foreach (float at in clicks)
                    if (t >= at) s += (Noise(r) * .7f + Sine(2400f, t) * .3f) * Decay(t - at, .01f) * .7f;
                return s;
            });
        }

        // Campana de alarma: 1 s exacto que se repite (golpes de badajo a 20 por segundo sobre una campana metálica).
        private static float[] AlarmBell()
        {
            return Tone(1f, t => (Sine(880f, t) * .6f + Sine(1760f * 1.01f, t) * .25f + Sine(2640f, t) * .1f) * (.55f + .45f * Mathf.Abs(Sine(10f, t))) * .45f);
        }

        // Fondo de ciudad: rumor grave de tráfico que sube y baja; el final se funde con el principio para repetirse.
        private static float[] Ambience(System.Random r)
        {
            float low = 0f, mid = 0f;
            var data = Tone(10f, t =>
            {
                low += (Noise(r) - low) * .01f;
                mid += (Noise(r) - mid) * .06f;
                return (low * 6f + mid * .6f) * (.7f + .3f * Sine(.2f, t)) * .35f;
            });
            return Seamless(data, Rate);
        }

        // Música de persecución: 120 pulsos por minuto, 4 compases (8 s) en la menor: bombo, hi-hat, bajo y un pulso tenso.
        private static float[] ChaseLoop(System.Random r)
        {
            float[] bass = { 55f, 55f, 65.41f, 49f };
            const float beat = .5f;
            return Tone(8f, t =>
            {
                float inBeat = t % beat, inEighth = t % (beat / 2f);
                int bar = (int)(t / 2f) % 4;
                float kick = Sine(55f * (1f + 2f * Decay(inBeat, .02f)), inBeat) * Decay(inBeat, .12f) * .8f;
                float hat = (float)(r.NextDouble() * 2 - 1) * Decay(inEighth, .015f) * .18f;
                float f = bass[bar];
                float b = (Saw(f, t) * .5f + Square(f * 2f, t) * .15f) * (.35f + .65f * Decay(inEighth, .11f)) * .4f;
                float pulse = Sine(f * 4f, t) * Sine(f * 6.03f, t) * .06f * (bar == 3 ? 1.5f : 1f);
                return Mathf.Clamp(kick + hat + b + pulse, -1f, 1f) * .6f;
            });
        }

        // Motor: 1 s que se repite, armónicos de 40 Hz con ruido; el tono lo sube GameAudio con la velocidad.
        private static float[] EngineLoop(System.Random r)
        {
            float low = 0f;
            return Tone(1f, t =>
            {
                low += (Noise(r) - low) * .1f;
                return (Saw(40f, t) * .35f + Sine(80f, t) * .3f + Sine(120f, t) * .15f + low * .4f) * (.85f + .15f * Sine(20f, t)) * .45f;
            });
        }

        // Pisada: talón y punta (50 ms después, más suave). Cada golpe es un tono grave sordo más un roce de suela opaco
        // (ruido filtrado dos veces). El ataque de 4 ms evita el chasquido seco que hacía sonar el paso como un disparo.
        private static float[] Footstep(System.Random r)
        {
            float low = 0f, lower = 0f;
            return Tone(.16f, t =>
            {
                float n = Noise(r);
                low += (n - low) * .08f;
                lower += (low - lower) * .08f;
                float heel = Mathf.Clamp01(t / .004f) * Decay(t, .03f);
                float toe = t > .05f ? Mathf.Clamp01((t - .05f) / .004f) * Decay(t - .05f, .025f) * .55f : 0f;
                float thud = Sine(75f, t) * heel * .5f + Sine(95f, t) * toe * .4f;
                return (lower * 6f * (heel + toe) + thud) * .35f;
            });
        }

        // ---- Herramientas ----

        private static float[] Tone(float seconds, Func<float, float> sample)
        {
            var data = new float[Mathf.CeilToInt(seconds * Rate)];
            for (int i = 0; i < data.Length; i++) data[i] = sample(i / (float)Rate);
            return data;
        }

        // Funde los últimos 0,5 s con los primeros para que el bucle no haga clic.
        private static float[] Seamless(float[] data, int rate)
        {
            int fade = rate / 2, length = data.Length - fade;
            var result = new float[length];
            Array.Copy(data, result, length);
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                result[i] = data[i] * k + data[length + i] * (1f - k);
            }
            return result;
        }

        private static float Arp(float t, float[] notes, float step)
        {
            int n = Mathf.Min(notes.Length - 1, (int)(t / step));
            float local = t - n * step;
            return (Sine(notes[n], t) + Sine(notes[n] * 2f, t) * .25f) * Decay(local, n == notes.Length - 1 ? .25f : .07f);
        }

        private static float Sine(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);
        private static float Square(float f, float t) => Sine(f, t) >= 0f ? 1f : -1f;
        private static float Saw(float f, float t) => 2f * (f * t - Mathf.Floor(f * t + .5f));
        private static float Decay(float t, float tau) => Mathf.Exp(-t / tau);
        private static float Envelope(float t, float length, float attack, float release)
            => Mathf.Clamp01(t / attack) * Mathf.Clamp01((length - t) / release);
        private static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
        private static float lowState, highPrev;
        private static float LowNoise(System.Random r, float k) { lowState += (Noise(r) - lowState) * k; return lowState * 2f; }
        private static float HighNoise(System.Random r) { float n = Noise(r); float h = n - highPrev; highPrev = n; return h * .5f; }
    }
}
