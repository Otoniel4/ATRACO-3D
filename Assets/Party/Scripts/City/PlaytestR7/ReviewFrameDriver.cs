using System;
using UnityEngine;

namespace Alarma.City.Playtest
{
    // Ayudante de las herramientas de revisión: repite una orden en cada cuadro del juego. Las órdenes al brazo
    // (PedestrianReach) vencen en décimas de segundo y el bucle del editor no corre una vez por cuadro, así que la
    // herramienta deja la orden acá mientras toma sus capturas. No forma parte del juego: solo existe durante una revisión.
    public sealed class ReviewFrameDriver : MonoBehaviour
    {
        public Action Each;

        private void Update() => Each?.Invoke();
    }
}
