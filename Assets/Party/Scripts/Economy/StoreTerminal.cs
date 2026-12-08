using System;
using UnityEngine;
using Alarma.Core.Contracts;

namespace Alarma.Economy
{
    // Tablero del golpe en la guarida: E abre la tienda de la banda. Solo avisa; la pantalla escucha.
    public sealed class StoreTerminal : MonoBehaviour, IInteractable
    {
        public event Action<GameObject> Opened;

        public float InteractionDuration => 0f;
        public Vector3 PromptPoint => transform.position + Vector3.up * .4f;
        public string PromptFor(GameObject interactor) => "Tienda de la banda";
        public bool CanInteract(GameObject interactor) => true;

        public string Interact(GameObject interactor)
        {
            Opened?.Invoke(interactor);
            return "";
        }
    }
}
