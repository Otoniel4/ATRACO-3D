using Alarma.Core.Contracts;
using UnityEngine;

namespace Alarma.Networking
{
    // Raíz de composición de la escena Boot: crea los servicios en línea y se los pasa a la interfaz, que solo conoce
    // sus interfaces (ISessionService). Cambiar Relay por otro servicio es cambiar esta línea.
    public sealed class NetworkBootstrap : MonoBehaviour
    {
        [SerializeField, Tooltip("Componente de la interfaz que recibe la sala (implementa ISessionClient).")] private MonoBehaviour menu;

        private void Awake()
        {
            var sessions = new RelaySessionService(new AnonymousSignIn());
            if (menu is ISessionClient client) client.Bind(sessions);
            else Debug.LogError("NetworkBootstrap: el menú no recibe la sala (falta ISessionClient).");
        }
    }
}
