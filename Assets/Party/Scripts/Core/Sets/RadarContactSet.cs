using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Core.Sets
{
    public enum RadarContactKind { Officer, Patrol }

    // Conjunto en tiempo de ejecución (Runtime Set con ScriptableObject) de lo que se marca en el minimapa y el mapa:
    // agentes de policía a pie y patrullas en servicio. Cada uno se anota al salir y se borra al terminar; los mapas lo
    // recorren sin conocer a la policía ni buscar en la escena.
    [CreateAssetMenu(menuName = "Alarma/Conjuntos/Contactos del radar", fileName = "Radar")]
    public sealed class RadarContactSet : ScriptableObject
    {
        private readonly List<(Transform target, RadarContactKind kind)> items = new List<(Transform, RadarContactKind)>();

        public IReadOnlyList<(Transform target, RadarContactKind kind)> Items => items;

        public void Add(Transform target, RadarContactKind kind)
        {
            items.RemoveAll(item => item.target == null); // restos de una partida anterior en el editor
            if (target != null && items.FindIndex(item => item.target == target) < 0) items.Add((target, kind));
        }

        public void Remove(Transform target) => items.RemoveAll(item => item.target == target);
    }
}
