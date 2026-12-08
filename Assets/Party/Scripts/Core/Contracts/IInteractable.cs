using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Algo que el jugador usa con la tecla E: vaciar una caja, tomar joyas, leer una nota, recoger una bolsa.
    // Quien interactúa no conoce la clase concreta: pide el texto, el tiempo que hay que mantener la tecla y el resultado.
    public interface IInteractable
    {
        // Texto junto a la tecla. Vacío: no hay nada que hacer aquí (por ejemplo, la caja ya está vacía).
        string PromptFor(GameObject interactor);
        // Segundos que hay que mantener E (0 = basta con pulsarla).
        float InteractionDuration { get; }
        // false: se muestra el texto, pero la tecla queda apagada (por ejemplo, «La cajera te ve»).
        bool CanInteract(GameObject interactor);
        // Hace la acción y devuelve el aviso para el jugador.
        string Interact(GameObject interactor);
        // Dónde dibujar la tecla en pantalla.
        Vector3 PromptPoint { get; }
    }
}
