using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Algo de lo que se saca botín a mano durante una acción larga (los billetes de un cajón, las joyas de una vitrina).
    // Quien hace el gesto toma una pieza por vuelta y la guarda; la fuente abre, muestra y repone sus piezas.
    public interface IGrabSource
    {
        Vector3 HandPoint { get; }   // adónde va la mano si no hay piezas que tomar (el teclado de la caja fuerte)
        int PieceCount { get; }
        Transform Piece(int index);
        void BeginGrab();            // empieza la acción: abre el cajón y deja ver el dinero
        void CancelGrab();           // se soltó E antes de terminar: las piezas vuelven a su lugar
    }
}
