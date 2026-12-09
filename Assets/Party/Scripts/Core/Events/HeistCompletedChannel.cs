using System;
using UnityEngine;

namespace Alarma.Core.Events
{
    // Atraco exitoso (patrón Observer con ScriptableObject): un jugador llegó a la guarida con botín y sin policía, y la
    // banda cobró. Lleva el total pagado y la parte que fue bono por golpe limpio. Lo publica el reducidor de la guarida
    // (Fence) y lo escuchan la interfaz y la misión. Con red, solo el host lo publica.
    [CreateAssetMenu(menuName = "Alarma/Eventos/Atraco exitoso", fileName = "AtracoExitoso")]
    public sealed class HeistCompletedChannel : ScriptableObject
    {
        public event Action<int, int> Completed;

        public void Raise(int total, int bonus) => Completed?.Invoke(total, bonus);
    }
}
