namespace Alarma.Player.Items
{
    // Texto de ayuda de un objeto para el inventario y la tienda: qué es, sobre qué sirve y cómo se usa (todo viene del asset).
    public static class ItemGuide
    {
        public static string Describe(ItemDefinition item)
        {
            if (item == null) return "";
            string about = item.Description ?? "";
            if (!string.IsNullOrEmpty(item.WorksOn)) about += "\n<color=#9EE6A0>Sirve con:</color> " + item.WorksOn;
            return string.IsNullOrEmpty(item.Usage) ? about : about + "\n<color=#FFE1A4>Cómo:</color> " + item.Usage;
        }
    }
}
