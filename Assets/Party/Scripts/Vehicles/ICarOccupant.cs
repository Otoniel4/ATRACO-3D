using UnityEngine;

namespace Alarma.Vehicles
{
    // Quien va al volante y puede ser sacado del auto (el conductor de tráfico).
    public interface ICarOccupant
    {
        // Está sentado al volante.
        bool Present { get; }
        // Dónde lo agarra el ladrón (el pecho).
        Vector3 GrabPoint { get; }
        // Lo sacan por la puerta hasta «outside» en «seconds» segundos, tirado por el ladrón «thief».
        // Grita (lo oyen la gente y la policía cerca) y después se las arregla solo (huye).
        void PullOut(Vector3 outside, GameObject thief, float seconds);
    }
}
