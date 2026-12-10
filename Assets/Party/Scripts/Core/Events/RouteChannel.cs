using System;
using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Core.Events
{
    // Destino marcado en el mapa y recorrido de la guía (estado compartido con ScriptableObject + Observer).
    // El mapa grande marca o quita el destino; RouteGuide calcula el recorrido; el minimapa y el mapa lo dibujan.
    [CreateAssetMenu(menuName = "Alarma/Eventos/Ruta del mapa", fileName = "RutaDelMapa")]
    public sealed class RouteChannel : ScriptableObject
    {
        [NonSerialized] private readonly List<Vector3> points = new List<Vector3>();

        public bool Active { get; private set; }
        public Vector3 Destination { get; private set; }
        public string Label { get; private set; }
        public IReadOnlyList<Vector3> Points => points;

        // Cambió el destino (marcado o quitado): la guía recalcula enseguida.
        public event Action DestinationChanged;
        // Cambió el recorrido: los mapas lo vuelven a dibujar.
        public event Action PathChanged;

        public void Mark(Vector3 destination, string label)
        {
            Active = true;
            Destination = destination;
            Label = label;
            points.Clear();
            DestinationChanged?.Invoke();
            PathChanged?.Invoke();
        }

        public void Clear()
        {
            if (!Active) return;
            Active = false;
            points.Clear();
            DestinationChanged?.Invoke();
            PathChanged?.Invoke();
        }

        public void SetPath(IReadOnlyList<Vector3> route)
        {
            if (!Active) return;
            points.Clear();
            for (int i = 0; i < route.Count; i++) points.Add(route[i]);
            PathChanged?.Invoke();
        }

        // Al entrar en Play el asset conserva el estado de la partida anterior: empieza sin destino.
        private void OnEnable()
        {
            Active = false;
            points.Clear();
        }
    }
}
