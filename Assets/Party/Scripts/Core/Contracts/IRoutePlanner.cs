using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Calcula un recorrido por las calles entre dos puntos del mundo. Lo usa la guía del mapa sin saber cómo son las calles.
    public interface IRoutePlanner
    {
        // Llena «route» con los puntos del recorrido (el primero es «from» y el último «to»). false si no hay camino.
        bool TryPlan(Vector3 from, Vector3 to, List<Vector3> route);
    }
}
