namespace Alarma.Heist.Loot
{
    // Una parte del botín: de qué tipo de local salió, cuánto vale y si ese golpe terminó sin alarma.
    public readonly struct LootLot
    {
        public readonly string PlaceKind;
        public readonly int Amount;
        public readonly bool Clean;

        public LootLot(string placeKind, int amount, bool clean) { PlaceKind = placeKind; Amount = amount; Clean = clean; }
    }
}
