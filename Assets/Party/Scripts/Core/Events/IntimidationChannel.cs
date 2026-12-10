using System;
using UnityEngine;

namespace Alarma.Core.Events
{
    // Alguien del personal de un local quedó encañonado: quién (su doble de reacción) y quién le apunta.
    public readonly struct Intimidation
    {
        public readonly GameObject Victim;
        public readonly GameObject Instigator;

        public Intimidation(GameObject victim, GameObject instigator) { Victim = victim; Instigator = instigator; }
    }

    // Canal de intimidaciones al personal (patrón Observer con ScriptableObject). El empleado no sabe que existe un
    // botón de pánico: avisa por aquí y el local que lo tenga (PanicButton) decide. Con red, solo en el host.
    [CreateAssetMenu(menuName = "Alarma/Eventos/Canal de intimidaciones", fileName = "Intimidaciones")]
    public sealed class IntimidationChannel : ScriptableObject
    {
        public event Action<Intimidation> Raised;

        public void Raise(GameObject victim, GameObject instigator) => Raised?.Invoke(new Intimidation(victim, instigator));
    }
}
