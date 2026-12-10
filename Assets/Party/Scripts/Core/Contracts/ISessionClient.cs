namespace Alarma.Core.Contracts
{
    // Lo que usa una sala (el menú Crear / Unirse): la recibe desde la raíz de composición.
    public interface ISessionClient
    {
        void Bind(ISessionService sessions);
    }
}
