using UnityEngine;
using UnityEngine.EventSystems;

namespace Alarma.UI.Hud
{
    // Un espacio del inventario que se puede arrastrar y que recibe lo que se suelta encima. Solo avisa a la pantalla;
    // la pantalla decide qué mover (InventoryScreen) y el inventario valida (Inventory.Move).
    internal sealed class ItemDragCell : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        private InventoryScreen screen;

        public bool Hotbar { get; private set; }
        public int Index { get; private set; }

        public void Configure(InventoryScreen owner, bool hotbar, int index)
        {
            screen = owner;
            Hotbar = hotbar;
            Index = index;
        }

        public void OnBeginDrag(PointerEventData eventData) => screen.BeginDrag(this, eventData);
        public void OnDrag(PointerEventData eventData) => screen.Drag(eventData);
        public void OnEndDrag(PointerEventData eventData) => screen.EndDrag();
        public void OnDrop(PointerEventData eventData) => screen.Drop(this);
    }
}
