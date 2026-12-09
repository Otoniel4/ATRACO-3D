using UnityEngine;
using Alarma.Core.Events;

namespace Alarma.City.Playtest
{
    // Pasos del jugador: un golpe suave en el piso al ritmo de la marcha (más seguido al correr, más bajo agachado).
    // Solo pide el sonido al bus GameSounds; quién y cómo lo reproduce lo decide GameAudio.
    public sealed class ReviewFootsteps : MonoBehaviour
    {
        private const float StrideMeters = .75f, MinSpeed = .4f;
        [SerializeField] private ReviewPlayerMotor motor;
        private float travelled;

        public void Configure(ReviewPlayerMotor body) => motor = body;

        private void Update()
        {
            if (motor == null || motor.Seated || motor.Hoisting || motor.Blocked) { travelled = 0f; return; }
            float speed = motor.Speed;
            if (speed < MinSpeed) { travelled = StrideMeters * .5f; return; }
            travelled += speed * Time.deltaTime;
            float stride = StrideMeters * (speed > 3f ? 1.5f : 1f); // corriendo, pasos más largos
            if (travelled < stride) return;
            travelled -= stride;
            GameSounds.Play(SoundCue.Footstep, transform.position, motor.Crouched ? .25f : speed > 3f ? .8f : .5f);
        }
    }
}
