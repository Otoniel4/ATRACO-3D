namespace Alarma.Player.Items
{
    // Arma con cargador: cuántas balas entran, cuántas de repuesto trae al empezar y cuánto tarda en recargar.
    public interface IMagazine
    {
        int Magazine { get; }
        int StartingReserve { get; }
        float ReloadSeconds { get; }
    }
}
