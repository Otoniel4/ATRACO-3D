namespace Alarma.Core.Contracts
{
    // Qué hace el cuerpo con un auto: abrir o cerrar la puerta (también tironear al conductor), sentarse, manejar o bajarse.
    public enum CarRidePose { None, Door, GetIn, Drive, GetOut }

    // Quien sube a autos (el jugador) dice en qué paso está; el componente que anima (CarRideAnimator) lo pasa al Animator.
    public interface ICarRidePose
    {
        CarRidePose RidePose { get; }
        // Avance 0–1 del clip en Door, GetIn y GetOut (Drive se repite solo).
        float RideProgress { get; }
    }

    // Nombres de la capa y los parámetros del Animator para los autos (los usan el editor, el animador y la copia al cuerpo).
    public static class CarRideAnimation
    {
        public const string Layer = "Vehículo", PoseParameter = "Vehiculo", TimeParameter = "VehiculoTiempo";
    }
}
