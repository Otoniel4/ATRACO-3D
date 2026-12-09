using System;
using System.Collections.Generic;

namespace Alarma.Player.Items
{
    // Inventario sin dependencias de escena: barra rápida con reglas por espacio, mochila y espacio elegido.
    // Solo guarda estado y avisa cambios; la vista, la mano y (más adelante) la red escuchan sus eventos.
    public sealed class Inventory
    {
        private readonly InventoryRules rules;
        private readonly ItemStack[] hotbar, backpack;

        public event Action Changed;
        public event Action<int> SelectionChanged;

        public Inventory(InventoryRules slotRules)
        {
            rules = slotRules ?? throw new ArgumentNullException(nameof(slotRules));
            hotbar = new ItemStack[rules.HotbarSize];
            backpack = new ItemStack[rules.BackpackSize];
        }

        public int HotbarSize => hotbar.Length;
        public int BackpackSize => backpack.Length;
        public int Selected { get; private set; }
        public ItemStack SelectedStack => hotbar[Selected];
        // Guardado: el espacio sigue elegido pero el objeto no está en la mano (manos libres).
        public bool Holstered { get; private set; }
        public ItemStack ActiveStack => Holstered ? ItemStack.Empty : hotbar[Selected];
        public ItemStack Hotbar(int slot) => hotbar[slot];
        public ItemStack Backpack(int index) => backpack[index];
        public string SlotLabel(int slot) => rules.Label(slot);
        public bool Accepts(int slot, ItemDefinition item) => item == null || rules.Accepts(slot, item.Category);

        // Guarda en la mochila: primero completa pilas del mismo objeto y luego usa espacios vacíos. Devuelve lo que no cupo.
        public int Add(ItemDefinition item, int count)
        {
            if (item == null || count <= 0) return 0;
            for (int i = 0; i < backpack.Length && count > 0; i++)
                if (backpack[i].Item == item && backpack[i].Count < item.MaxStack)
                {
                    int moved = Math.Min(count, item.MaxStack - backpack[i].Count);
                    backpack[i] = new ItemStack(item, backpack[i].Count + moved);
                    count -= moved;
                }
            for (int i = 0; i < backpack.Length && count > 0; i++)
                if (backpack[i].IsEmpty)
                {
                    int moved = Math.Min(count, item.MaxStack);
                    backpack[i] = new ItemStack(item, moved);
                    count -= moved;
                }
            Changed?.Invoke();
            return count;
        }

        // Unidades de «item» en la barra y la mochila.
        public int CountOf(ItemDefinition item)
        {
            if (item == null) return 0;
            int total = 0;
            foreach (var stack in hotbar) if (stack.Item == item) total += stack.Count;
            foreach (var stack in backpack) if (stack.Item == item) total += stack.Count;
            return total;
        }

        // Todo lo que lleva (barra y mochila), para guardarlo.
        // Cada objeto con su lugar: el número de la barra rápida o -1 si está en la mochila (para el guardado).
        public IEnumerable<(ItemStack stack, int slot)> Layout()
        {
            for (int i = 0; i < hotbar.Length; i++) if (!hotbar[i].IsEmpty) yield return (hotbar[i], i);
            foreach (var stack in backpack) if (!stack.IsEmpty) yield return (stack, -1);
        }

        // Lo pone en ese espacio de la barra si está libre y lo acepta; si no, a la mochila. Para restaurar el guardado.
        public void Place(ItemDefinition item, int count, int slot)
        {
            if (item == null || count <= 0) return;
            if (InRange(slot, hotbar.Length) && hotbar[slot].IsEmpty && rules.Accepts(slot, item.Category) && count <= item.MaxStack)
            {
                hotbar[slot] = new ItemStack(item, count);
                Changed?.Invoke();
                return;
            }
            Add(item, count);
        }

        public IEnumerable<ItemStack> AllStacks()
        {
            foreach (var stack in hotbar) if (!stack.IsEmpty) yield return stack;
            foreach (var stack in backpack) if (!stack.IsEmpty) yield return stack;
        }

        // Cuántas unidades caben en la mochila sin moverla (pilas incompletas más espacios vacíos).
        public int RoomFor(ItemDefinition item)
        {
            if (item == null) return 0;
            int room = 0;
            foreach (var stack in backpack)
                if (stack.IsEmpty) room += item.MaxStack;
                else if (stack.Item == item) room += item.MaxStack - stack.Count;
            return room;
        }

        // Lo pone directo en el primer espacio libre de la barra que lo acepte; si no hay, a la mochila.
        public void AddToHotbar(ItemDefinition item)
        {
            if (item == null) return;
            for (int slot = 0; slot < hotbar.Length; slot++)
                if (hotbar[slot].IsEmpty && rules.Accepts(slot, item.Category))
                {
                    hotbar[slot] = new ItemStack(item, 1);
                    Changed?.Invoke();
                    return;
                }
            Add(item, 1);
        }

        public bool Contains(ItemDefinition item)
            => item != null && (Array.Exists(hotbar, s => s.Item == item) || Array.Exists(backpack, s => s.Item == item));

        // Quita todas las unidades de un objeto, esté en la barra o en la mochila (la bolsa de botín al lanzarla).
        public void RemoveAll(ItemDefinition item)
        {
            if (item == null) return;
            for (int i = 0; i < hotbar.Length; i++) if (hotbar[i].Item == item) hotbar[i] = ItemStack.Empty;
            for (int i = 0; i < backpack.Length; i++) if (backpack[i].Item == item) backpack[i] = ItemStack.Empty;
            Changed?.Invoke();
        }

        public int FindInBackpack(ItemDefinition item) => Array.FindIndex(backpack, s => s.Item == item && item != null);

        // Pasa un objeto de la mochila a la barra; si el espacio estaba ocupado, lo que había vuelve a ese lugar de la mochila.
        // Si en el espacio ya hay el mismo objeto (bridas, granadas), junta las pilas hasta su límite.
        public bool Equip(int backpackIndex, int slot)
        {
            if (!InRange(backpackIndex, backpack.Length) || !InRange(slot, hotbar.Length)) return false;
            var stack = backpack[backpackIndex];
            if (stack.IsEmpty || !rules.Accepts(slot, stack.Item.Category)) return false;
            if (hotbar[slot].Item == stack.Item && hotbar[slot].Count < stack.Item.MaxStack)
            {
                int moved = Math.Min(stack.Count, stack.Item.MaxStack - hotbar[slot].Count);
                hotbar[slot] = new ItemStack(stack.Item, hotbar[slot].Count + moved);
                backpack[backpackIndex] = stack.Count == moved ? ItemStack.Empty : new ItemStack(stack.Item, stack.Count - moved);
                Changed?.Invoke();
                return true;
            }
            backpack[backpackIndex] = hotbar[slot];
            hotbar[slot] = stack;
            Changed?.Invoke();
            return true;
        }

        // Espacio de la barra donde conviene poner un objeto: el primero vacío que lo acepte (o con el mismo objeto), si no
        // el primero que lo acepte (se cambia por lo que tenga). -1 si ningún espacio lo acepta (categoría Equipo).
        public int BestSlotFor(ItemDefinition item)
        {
            if (item == null) return -1;
            int fallback = -1;
            for (int slot = 0; slot < hotbar.Length; slot++)
            {
                if (!rules.Accepts(slot, item.Category)) continue;
                if (hotbar[slot].IsEmpty || hotbar[slot].Item == item) return slot;
                if (fallback < 0) fallback = slot;
            }
            return fallback;
        }

        // Equipa lo que está en la mochila en el mejor espacio de la barra (doble clic en el inventario).
        public bool QuickEquip(int backpackIndex)
            => InRange(backpackIndex, backpack.Length) && !backpack[backpackIndex].IsEmpty
               && Equip(backpackIndex, BestSlotFor(backpack[backpackIndex].Item));

        // Lo pone en la mano: si está en la barra elige ese espacio; si está en la mochila, primero lo equipa.
        // Devuelve false si no lo tiene o no entra en la barra.
        public bool Draw(ItemDefinition item)
        {
            if (item == null) return false;
            int slot = Array.FindIndex(hotbar, s => s.Item == item);
            if (slot < 0)
            {
                int index = FindInBackpack(item);
                if (index < 0 || !QuickEquip(index)) return false;
                slot = Array.FindIndex(hotbar, s => s.Item == item);
                if (slot < 0) return false;
            }
            if (Selected == slot && !Holstered) return true;
            Selected = slot;
            Holstered = false;
            SelectionChanged?.Invoke(slot);
            return true;
        }

        // Devuelve a la mochila lo que hay en un espacio de la barra. Falla si la mochila está llena.
        public bool Unequip(int slot)
        {
            if (!InRange(slot, hotbar.Length) || hotbar[slot].IsEmpty) return false;
            int free = Array.FindIndex(backpack, s => s.IsEmpty);
            if (free < 0) return false;
            backpack[free] = hotbar[slot];
            hotbar[slot] = ItemStack.Empty;
            Changed?.Invoke();
            return true;
        }

        // Elegir el espacio que ya estaba elegido guarda el objeto, y volver a elegirlo lo saca.
        public void Select(int slot)
        {
            if (!InRange(slot, hotbar.Length)) return;
            Holstered = slot == Selected && !Holstered;
            Selected = slot;
            SelectionChanged?.Invoke(slot);
        }

        // Guarda lo que haya en la mano sin cambiar de espacio (así empieza la partida: manos libres).
        public void Holster()
        {
            if (Holstered) return;
            Holstered = true;
            SelectionChanged?.Invoke(Selected);
        }

        // Rueda del mouse: pasa al siguiente espacio con algo (o al anterior), dando la vuelta, y lo saca. Si la barra
        // está vacía, avanza de a uno. Así la rueda no deja la mano vacía por pasar por espacios sin nada.
        public void Cycle(int direction)
        {
            if (direction == 0) return;
            int step = Math.Sign(direction), next = Selected;
            bool any = Array.Exists(hotbar, s => !s.IsEmpty);
            for (int i = 0; i < hotbar.Length; i++)
            {
                next = ((next + step) % hotbar.Length + hotbar.Length) % hotbar.Length;
                if (!any || !hotbar[next].IsEmpty) break;
            }
            Selected = next;
            Holstered = false;
            SelectionChanged?.Invoke(Selected);
        }

        // Gasta unidades del objeto en la mano (granadas, bridas, termita). Si se acaba y quedan más en la mochila, el
        // espacio se rellena solo; si no, queda vacío.
        public bool ConsumeActive(int count = 1)
        {
            var stack = ActiveStack;
            if (stack.IsEmpty || stack.Count < count) return false;
            hotbar[Selected] = stack.Count == count ? ItemStack.Empty : new ItemStack(stack.Item, stack.Count - count);
            if (hotbar[Selected].IsEmpty)
            {
                int spare = FindInBackpack(stack.Item);
                if (spare >= 0) { hotbar[Selected] = backpack[spare]; backpack[spare] = ItemStack.Empty; }
            }
            Changed?.Invoke();
            return true;
        }

        // Arrastrar en la pantalla del inventario: mueve lo que hay en un espacio (barra o mochila) a otro. Si el destino
        // tiene el mismo objeto junta las pilas; si tiene otro, los intercambia. Falla si alguno no entra donde va.
        public bool Move(bool fromHotbar, int from, bool toHotbar, int to)
        {
            var source = fromHotbar ? hotbar : backpack;
            var target = toHotbar ? hotbar : backpack;
            if (!InRange(from, source.Length) || !InRange(to, target.Length) || (source == target && from == to)) return false;
            ItemStack moving = source[from], there = target[to];
            if (moving.IsEmpty) return false;
            if (toHotbar && !rules.Accepts(to, moving.Item.Category)) return false;
            if (fromHotbar && !there.IsEmpty && !rules.Accepts(from, there.Item.Category)) return false;
            if (there.Item == moving.Item && there.Count < moving.Item.MaxStack)
            {
                int moved = Math.Min(moving.Count, moving.Item.MaxStack - there.Count);
                target[to] = new ItemStack(moving.Item, there.Count + moved);
                source[from] = moving.Count == moved ? ItemStack.Empty : new ItemStack(moving.Item, moving.Count - moved);
            }
            else
            {
                target[to] = moving;
                source[from] = there;
            }
            // El objeto en la mano sigue en la mano aunque cambie de espacio en la barra.
            if (fromHotbar && toHotbar && Selected == from) Selected = to;
            else if (fromHotbar && toHotbar && Selected == to) Selected = from;
            Changed?.Invoke();
            if (fromHotbar || toHotbar) SelectionChanged?.Invoke(Selected);
            return true;
        }

        private static bool InRange(int index, int length) => index >= 0 && index < length;
    }
}
