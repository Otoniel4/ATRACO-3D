namespace Alarma.Core.Contracts
{
    // Algo que el jugador lleva y le cambia la velocidad (la bolsa de botín). El movimiento multiplica todos los que tenga.
    public interface ISpeedModifier
    {
        float SpeedMultiplier { get; }
    }
}
