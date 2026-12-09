using System;
using UnityEngine;
using Alarma.Core.Contracts;

namespace Alarma.Economy
{
    // Tablero del golpe en la guarida (E abre la tienda) o cuaderno de la mesa (E abre la guía de atracos). Solo avisa;
    // la pantalla escucha y mira «OpensGuide» para saber qué página mostrar.
    public sealed class StoreTerminal : MonoBehaviour, IInteractable
    {
        [SerializeField] private bool opensGuide;
        [SerializeField] private string prompt = "Tienda de la banda";
        public event Action<GameObject> Opened;

        public bool OpensGuide => opensGuide;
        public void Configure(bool guide, string promptText) { opensGuide = guide; prompt = promptText; }

        public float InteractionDuration => 0f;
        public Vector3 PromptPoint => transform.position + Vector3.up * .4f;
        public string PromptFor(GameObject interactor) => prompt;
        public bool CanInteract(GameObject interactor) => true;

        public string Interact(GameObject interactor)
        {
            Opened?.Invoke(interactor);
            return "";
        }
    }
}
