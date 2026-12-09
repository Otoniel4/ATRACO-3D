namespace Alarma.Core.Contracts
{
    // Un auto que maneja una IA y en este momento no frena por la gente (un conductor en pánico tras un disparo).
    // CarImpact lo usa para que ese auto también atropelle, igual que uno que maneja el jugador.
    public interface IRecklessDriver
    {
        bool Reckless { get; }
        float Speed { get; }
    }
}
