namespace Alarma.Vehicles
{
    // El conductor automático del auto (el tráfico). Quien toma el volante se lo pide: deja de manejar, suelta el cruce
    // que tenía reservado y se queda quieto. Al volver el auto a la reserva, queda listo para circular otra vez.
    public interface IVehicleAutopilot
    {
        float Speed { get; }
        void HandOver();
        void Resume();
    }
}
