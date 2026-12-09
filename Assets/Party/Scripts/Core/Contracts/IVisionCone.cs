namespace Alarma.Core.Contracts
{
    // Lo que ve alguien que busca al jugador (agente o patrulla), para dibujar su cono en el radar: hasta dónde ve
    // (metros), qué ángulo abarca (grados, total) y si ahora mismo lo está viendo. Mira hacia su transform.forward.
    public interface IVisionCone
    {
        float ViewRange { get; }
        float ViewAngle { get; }
        bool SeesTarget { get; }
    }
}
