using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Daño que sabe dónde pegó: una bala en la cabeza duele más que en una pierna. Quien no tenga zonas usa IDamageable.
    public interface IHitPointDamageable : IDamageable
    {
        void TakeDamage(float amount, GameObject instigator, Vector3 point);
    }
}
