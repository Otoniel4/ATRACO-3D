namespace Alarma.Core.Contracts
{
    // Persona que impide un robo frente a ella mientras está tranquila (la cajera en su puesto). Asustada, rendida o
    // amarrada ya no lo impide.
    public interface IVigilant
    {
        bool Watching { get; }
    }
}
