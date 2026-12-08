namespace Alarma.Vehicles
{
    // Quien puede subirse a un auto (el jugador). El auto le avisa que empiece a robarlo o a subir.
    public interface ICarUser
    {
        bool CanEnter { get; }
        void Enter(DrivableCar car);
    }
}
