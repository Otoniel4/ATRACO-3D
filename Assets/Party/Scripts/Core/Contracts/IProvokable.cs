using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Alguien a quien se puede provocar sin tocarlo: el jugador se le planta de cerca en guardia. Decide solo si se
    // defiende (se pone en guardia y pelea) o se aleja.
    public interface IProvokable
    {
        void Provoke(GameObject instigator);
    }
}
