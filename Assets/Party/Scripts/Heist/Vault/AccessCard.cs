using Alarma.Core.Contracts;
using UnityEngine;

namespace Alarma.Heist.Vault
{
    // Tarjeta de acceso olvidada en el escritorio del gerente. Al tomarla, el jugador puede abrir la reja de la bóveda
    // (KeycardGate) sin hackear. Vuelve a su lugar cuando el local se repone.
    public sealed class AccessCard : MonoBehaviour, IInteractable, IDescribable, IRestockable
    {
        [SerializeField] private string key = "banco_boveda";
        [SerializeField, Tooltip("Lo que se ve de la tarjeta (se oculta al tomarla).")] private GameObject visual;
        private bool taken;

        public void Configure(string accessKey, GameObject cardVisual) { key = accessKey; visual = cardVisual; }

        public float InteractionDuration => 0f;
        public Vector3 PromptPoint => transform.position + Vector3.up * .08f;
        public string DescribeTitle => "Tarjeta de acceso";
        public string Describe(GameObject viewer) => taken ? "" : "Del gerente: abre la reja de la bóveda sin hackearla.";

        public string PromptFor(GameObject interactor) => taken ? "" : "Tomar la tarjeta de acceso";
        public bool CanInteract(GameObject interactor) => !taken && interactor.GetComponent<AccessKeyring>() != null;

        public string Interact(GameObject interactor)
        {
            var keyring = interactor.GetComponent<AccessKeyring>();
            if (taken || keyring == null) return "";
            keyring.Grant(key);
            taken = true;
            if (visual != null) visual.SetActive(false);
            return "Tienes la tarjeta: úsala con [E] en el lector de la reja de la bóveda";
        }

        public bool NeedsRestock => taken;

        public void Restock()
        {
            taken = false;
            if (visual != null) visual.SetActive(true);
        }
    }
}
