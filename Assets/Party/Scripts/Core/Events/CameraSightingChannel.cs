using System;
using UnityEngine;

namespace Alarma.Core.Events
{
    // Una cámara de seguridad vio el delito: dónde está la cámara y dónde el sospechoso.
    public readonly struct CameraSighting
    {
        public readonly Vector3 Camera;
        public readonly Vector3 Suspect;

        public CameraSighting(Vector3 camera, Vector3 suspect) { Camera = camera; Suspect = suspect; }
    }

    // Canal de avistamientos de cámaras (patrón Observer con ScriptableObject). La cámara no llama a la policía: avisa
    // por aquí y el personal del local que la mira (StaffAlarm) da la alarma. Un mismo hecho se atiende una sola vez.
    [CreateAssetMenu(menuName = "Alarma/Eventos/Canal de cámaras", fileName = "Camaras")]
    public sealed class CameraSightingChannel : ScriptableObject
    {
        private const float AnswerSeconds = 20f, AnswerRadius = 30f;
        private float answeredAt = float.NegativeInfinity;
        private Vector3 answeredWhere;

        public event Action<CameraSighting> Raised;

        public void Raise(Vector3 camera, Vector3 suspect) => Raised?.Invoke(new CameraSighting(camera, suspect));

        // El primero del personal que va a dar la alarma por este hecho lo toma; los demás no repiten la llamada.
        public bool TryAnswer(Vector3 at)
        {
            float since = Time.time - answeredAt; // negativo si quedó de otra partida en el editor
            if (since >= 0f && since < AnswerSeconds && (at - answeredWhere).sqrMagnitude < AnswerRadius * AnswerRadius) return false;
            answeredAt = Time.time;
            answeredWhere = at;
            return true;
        }
    }
}
