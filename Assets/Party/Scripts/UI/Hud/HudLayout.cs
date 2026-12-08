namespace Alarma.UI.Hud
{
    // Bloque de estado arriba a la derecha (pantalla de referencia 1920 × 1080, medido desde la esquina): dinero, estrellas
    // de búsqueda, indicador de la policía y dinero de la banda, alineados en una columna; los avisos empiezan debajo. La vida va en su
    // tarjeta arriba a la izquierda (HealthView). Mover el bloque es cambiar aquí.
    internal static class HudLayout
    {
        public const float Right = 32f, Width = 330f;
        public const float MoneyTop = -22f, MoneyBottom = -78f;   // monto grande
        public const float CaptionBottom = -98f;                  // «en la bolsa»
        public const float StarsTop = -104f, StarsBottom = -134f;  // estrellas de búsqueda
        public const float PoliceTop = -150f, PoliceBottom = -180f;
        public const float BandTop = -186f, BandBottom = -212f;    // dinero de la banda (lo ya vendido)
        public const float FeedTop = 222f;                        // los avisos, debajo de todo (distancia al borde)
    }
}
