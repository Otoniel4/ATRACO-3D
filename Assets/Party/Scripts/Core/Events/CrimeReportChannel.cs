using System;
using UnityEngine;

namespace Alarma.Core.Events
{
    // Quién da el aviso: un testigo con su celular o la alarma del local (la activa el personal, también cuando una
    // cámara lo ve, o un sensor como el vidrio de una vitrina). Las cámaras y los guardias no llaman solos.
    // Fight: un testigo de una pelea a puños (sin armas a la vista ni disparos): nunca pasa de 1 estrella.
    public enum CrimeReportSource { Witness, Alarm, Fight }

    // Una denuncia: dónde está la amenaza, quién llamó y por qué medio.
    public readonly struct CrimeReport
    {
        public readonly Vector3 Position;
        public readonly GameObject Witness;
        public readonly CrimeReportSource Source;

        public CrimeReport(Vector3 position, GameObject witness, CrimeReportSource source) { Position = position; Witness = witness; Source = source; }
    }

    // Canal de denuncias (patrón Observer con ScriptableObject): los testigos avisan cuando terminan de llamar a la
    // policía (o el personal da la alarma) y quien escucha (el aviso en pantalla y la central) reacciona.
    [CreateAssetMenu(menuName = "Alarma/Eventos/Canal de denuncias", fileName = "Denuncias")]
    public sealed class CrimeReportChannel : ScriptableObject
    {
        public event Action<CrimeReport> Raised;

        public void Raise(Vector3 position, GameObject witness, CrimeReportSource source = CrimeReportSource.Witness)
            => Raised?.Invoke(new CrimeReport(position, witness, source));
    }
}
