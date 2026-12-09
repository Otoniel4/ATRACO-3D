namespace Alarma.Core.Contracts
{
    // Qué hace el cuerpo en una pelea a puño limpio: guardia, un golpe o la reacción a recibir uno. El número es el que
    // lee la capa «Combate» del Animator (clips de Mixamo; sin ellos, de la Universal Animation Library, CC0).
    public enum MeleePose { None = 0, Guard = 1, Jab = 2, Cross = 3, HitChest = 4, HitHead = 5, Hook = 6 }

    public interface IMeleePose
    {
        MeleePose Pose { get; }
        // Avance del golpe o de la reacción (0 a 1); la guardia se repite sola.
        float PoseProgress { get; }
    }

    public static class CombatAnimation
    {
        public const string Layer = "Combate", PoseParameter = "Combate", TimeParameter = "CombateTiempo";
    }
}
