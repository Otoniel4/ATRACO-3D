using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Algo que se explica al mirarlo: qué es, qué hace y con qué herramientas se resuelve. Lo muestra la tarjeta de
    // información del HUD cuando la mira lo apunta. El texto puede cambiar con el estado (una cámara apagada, un guardia
    // rendido).
    public interface IDescribable
    {
        string DescribeTitle { get; }
        string Describe(GameObject viewer);
    }
}
