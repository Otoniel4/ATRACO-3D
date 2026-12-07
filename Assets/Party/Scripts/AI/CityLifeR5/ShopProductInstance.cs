using UnityEngine;

namespace Alarma.AI.CityLife
{
    // La definición acompaña al mismo objeto desde el estante hasta la salida.
    public sealed class ShopProductInstance : MonoBehaviour
    {
        public ShopProductDefinition Definition;
        internal DiningOrderBody PickupBody;
        internal DiningOrderBody CarryBody;
    }
}
