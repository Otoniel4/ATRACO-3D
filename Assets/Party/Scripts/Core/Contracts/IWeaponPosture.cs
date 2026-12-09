namespace Alarma.Core.Contracts
{
    // Postura del cuerpo con un arma en la mano (clips de Mixamo en la capa «Armas»): pistola o arma larga, lista,
    // apuntando, recargando o recién sacada. El número es el que lee el Animator. Las manos las sigue poniendo el IK.
    public enum WeaponPosture
    {
        None = 0, PistolReady = 1, PistolAim = 2, LongReady = 3, LongAim = 4,
        PistolReload = 5, LongReload = 6, PistolDraw = 7, LongDraw = 8,
    }

    public interface IWeaponPosture
    {
        WeaponPosture Posture { get; }
        // Avance (0 a 1) de las posturas que duran un tiempo (recargar, sacar el arma); 0 en las demás.
        float PostureTime { get; }
    }

    public static class WeaponAnimation
    {
        public const string Layer = "Armas", Parameter = "Arma", TimeParameter = "ArmaTiempo";

        public static bool IsTimed(WeaponPosture posture) => posture >= WeaponPosture.PistolReload;
    }
}
