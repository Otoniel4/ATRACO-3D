using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Algo que un golpe puede desplazar (el porrazo de un guardia empuja al jugador). La velocidad es en m/s y se
    // frena sola en quien la recibe.
    public interface IKnockable
    {
        void Knock(Vector3 velocity);
    }
}
