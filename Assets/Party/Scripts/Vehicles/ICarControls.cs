namespace Alarma.Vehicles
{
    // Lo que pide quien maneja: acelerar (1) o frenar y retroceder (−1), girar (−1 izquierda, 1 derecha) y freno de mano.
    public interface ICarControls
    {
        float Throttle { get; }
        float Steer { get; }
        bool Handbrake { get; }
    }
}
