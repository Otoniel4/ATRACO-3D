using System.Threading.Tasks;

namespace Alarma.Core.Contracts
{
    // Identidad del jugador ante los servicios en línea (anónima por ahora).
    public interface IPlayerSignIn
    {
        bool SignedIn { get; }
        string PlayerId { get; }
        Task SignInAsync();
    }
}
