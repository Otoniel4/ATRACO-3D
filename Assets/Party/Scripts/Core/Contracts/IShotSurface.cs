using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Algo que recibe balas sin ser una persona (la carrocería y los vidrios de un auto). Devuelve qué parte del daño
    // pasa al otro lado (a quien va dentro): por un vidrio casi todo, por la chapa poco.
    public interface IShotSurface
    {
        float Shot(Vector3 point, Vector3 direction, float damage);
    }
}
