using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Heist.Vault
{
    // Accesos que el jugador consiguió en el golpe (la tarjeta del gerente del banco). Como SafeCodeBook con los códigos:
    // la reja pregunta si el jugador tiene la llave, sin saber de dónde salió.
    public sealed class AccessKeyring : MonoBehaviour
    {
        private readonly HashSet<string> keys = new HashSet<string>();

        public void Grant(string key) { if (!string.IsNullOrEmpty(key)) keys.Add(key); }
        public bool Has(string key) => keys.Contains(key);
    }
}
