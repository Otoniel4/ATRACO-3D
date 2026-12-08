using System;
using System.Collections.Generic;

namespace Alarma.Player.Items
{
    // Balas del jugador por arma: las del cargador y las de repuesto. La primera vez que se pregunta por un arma empieza
    // con el cargador lleno y su reserva inicial (IMagazine). Solo guarda números y avisa cambios; la barra los muestra.
    public sealed class AmmoPouch
    {
        private readonly Dictionary<ItemDefinition, (int loaded, int reserve)> rounds = new Dictionary<ItemDefinition, (int, int)>();

        public event Action Changed;

        public int Loaded(ItemDefinition item, IMagazine gun) => Get(item, gun).loaded;
        public int Reserve(ItemDefinition item, IMagazine gun) => Get(item, gun).reserve;

        // Gasta una bala del cargador. False si está vacío.
        public bool Spend(ItemDefinition item, IMagazine gun)
        {
            var r = Get(item, gun);
            if (r.loaded <= 0) return false;
            rounds[item] = (r.loaded - 1, r.reserve);
            Changed?.Invoke();
            return true;
        }

        public bool CanReload(ItemDefinition item, IMagazine gun)
        {
            var r = Get(item, gun);
            return r.loaded < gun.Magazine && r.reserve > 0;
        }

        // Pasa balas de la reserva al cargador hasta llenarlo.
        public void Reload(ItemDefinition item, IMagazine gun)
        {
            var r = Get(item, gun);
            int moved = Math.Min(gun.Magazine - r.loaded, r.reserve);
            if (moved <= 0) return;
            rounds[item] = (r.loaded + moved, r.reserve - moved);
            Changed?.Invoke();
        }

        // Balas compradas: van a la reserva del arma.
        public void AddReserve(ItemDefinition item, IMagazine gun, int extra)
        {
            if (extra <= 0) return;
            var r = Get(item, gun);
            rounds[item] = (r.loaded, r.reserve + extra);
            Changed?.Invoke();
        }

        private (int loaded, int reserve) Get(ItemDefinition item, IMagazine gun)
        {
            if (!rounds.TryGetValue(item, out var r)) rounds[item] = r = (gun.Magazine, gun.StartingReserve);
            return r;
        }
    }
}
