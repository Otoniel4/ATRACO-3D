using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Vida que se puede mostrar en pantalla sobre una persona (guardias y policías heridos).
    public interface IHealthReadout
    {
        float Normalized { get; }
        // Se muestra un rato después de cada herida y mientras siga con vida.
        bool ShowBar { get; }
        Vector3 BarPoint { get; }
    }
}
