using System;
using System.Threading.Tasks;

namespace Alarma.Core.Contracts
{
    // Sala de juego en línea: crearla (el que la crea es el host), unirse con su código y salir. La interfaz no sabe
    // qué servicio hay detrás (Relay, conexión directa…): depende solo de esto.
    public interface ISessionService
    {
        bool InSession { get; }
        string Code { get; }
        int PlayerCount { get; }
        int MaxPlayers { get; }
        // Cambió algo que la interfaz muestra (entró o salió alguien, se creó o cerró la sala).
        event Action Changed;
        Task CreateAsync(int maxPlayers);
        Task JoinAsync(string code);
        Task LeaveAsync();
    }
}
