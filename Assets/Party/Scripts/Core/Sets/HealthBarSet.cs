using System.Collections.Generic;
using Alarma.Core.Contracts;
using UnityEngine;

namespace Alarma.Core.Sets
{
    // Conjunto en tiempo de ejecución de las vidas visibles (patrón Runtime Set): cada guardia o policía se anota al
    // activarse y la interfaz dibuja sus barras sin buscarlos en la escena.
    [CreateAssetMenu(menuName = "Alarma/Conjuntos/Barras de vida", fileName = "BarrasDeVida")]
    public sealed class HealthBarSet : ScriptableObject
    {
        private readonly List<IHealthReadout> items = new List<IHealthReadout>();

        public IReadOnlyList<IHealthReadout> Items => items;

        public void Add(IHealthReadout readout)
        {
            items.RemoveAll(item => item == null || item is Object unity && unity == null);
            if (readout != null && !items.Contains(readout)) items.Add(readout);
        }

        public void Remove(IHealthReadout readout) => items.Remove(readout);
    }
}
