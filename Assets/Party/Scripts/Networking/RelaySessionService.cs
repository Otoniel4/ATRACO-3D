using System;
using System.Threading.Tasks;
using Alarma.Core.Contracts;
using Unity.Services.Multiplayer;

namespace Alarma.Networking
{
    // Sala por Relay con código (Multiplayer Services): quien la crea es el host y los demás entran con el código.
    // El paquete arranca y detiene el NetworkManager de la escena (host o cliente) por su cuenta.
    public sealed class RelaySessionService : ISessionService
    {
        private readonly IPlayerSignIn signIn;
        private ISession session;

        public RelaySessionService(IPlayerSignIn playerSignIn) => signIn = playerSignIn;

        public bool InSession => session != null;
        public string Code => session?.Code;
        public int PlayerCount => session?.PlayerCount ?? 0;
        public int MaxPlayers => session?.MaxPlayers ?? 0;
        public event Action Changed;

        public async Task CreateAsync(int maxPlayers)
        {
            await signIn.SignInAsync();
            var options = new SessionOptions { MaxPlayers = maxPlayers, IsPrivate = true }.WithRelayNetwork();
            Use(await MultiplayerService.Instance.CreateSessionAsync(options));
        }

        public async Task JoinAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("Escribe el código de la sala.");
            await signIn.SignInAsync();
            Use(await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant()));
        }

        public async Task LeaveAsync()
        {
            if (session == null) return;
            var leaving = session;
            Use(null);
            await leaving.LeaveAsync();
        }

        private void Use(ISession next)
        {
            if (session != null)
            {
                session.PlayerJoined -= OnPlayers;
                session.PlayerHasLeft -= OnPlayers;
                session.RemovedFromSession -= OnRemoved;
                session.Deleted -= OnRemoved;
            }
            session = next;
            if (session != null)
            {
                session.PlayerJoined += OnPlayers;
                session.PlayerHasLeft += OnPlayers;
                session.RemovedFromSession += OnRemoved;
                session.Deleted += OnRemoved;
            }
            Changed?.Invoke();
        }

        private void OnPlayers(string playerId) => Changed?.Invoke();
        // El host cerró la sala o nos sacaron: se vuelve al menú.
        private void OnRemoved() => Use(null);
    }
}
