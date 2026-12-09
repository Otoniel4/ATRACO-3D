namespace Alarma.Core.Contracts
{
    // Postura agachada para la capa «Agachado» del Animator: cuánto está agachado (0 parado, 1 agachado) y cuánto camina
    // agachado (0 quieto, 1 a su paso normal), para mezclar los clips «AgachadoQuieto» y «AgachadoCaminar».
    public interface ICrouchPose
    {
        float CrouchBlend { get; }
        float CrouchWalk { get; }
    }

    public static class CrouchAnimation
    {
        public const string Layer = "Agachado", WalkParameter = "AgachadoPaso", RateParameter = "AgachadoRitmo";
    }
}
