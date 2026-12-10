using System.Threading.Tasks;
using Alarma.Core.Contracts;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace Alarma.Networking
{
    // Inicio de sesión anónimo en Unity Gaming Services (requisito de Relay y de las salas).
    // Cada copia del juego usa un perfil propio: con Multiplayer Play Mode los jugadores virtuales comparten la
    // máquina, y con el mismo perfil serían la misma cuenta y no podrían entrar a la misma sala.
    public sealed class AnonymousSignIn : IPlayerSignIn
    {
        public bool SignedIn => UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsSignedIn;
        public string PlayerId => SignedIn ? AuthenticationService.Instance.PlayerId : null;

        public async Task SignInAsync()
        {
            if (SignedIn) return;
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
                await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(LocalProfile()));
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        // Perfil distinto por carpeta del juego (cada jugador virtual tiene la suya). Solo letras y números, máx. 30.
        private static string LocalProfile() => "p" + ((uint)Application.dataPath.GetHashCode()).ToString();
    }
}
