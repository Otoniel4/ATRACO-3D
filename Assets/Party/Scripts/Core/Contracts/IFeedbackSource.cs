using System;

namespace Alarma.Core.Contracts
{
    // Algo que le da avisos breves al jugador («Caja forzada», «Necesitas el código»). La interfaz los muestra sin saber
    // quién los dio.
    public interface IFeedbackSource
    {
        event Action<string> Feedback;
    }
}
