using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Alguien a quien se le puede pegar con el puño: un golpe no mata, aturde. «force» es 1 para un golpe normal.
    public interface IStrikeable
    {
        void Strike(float force, GameObject attacker, Vector3 point);
    }
}
