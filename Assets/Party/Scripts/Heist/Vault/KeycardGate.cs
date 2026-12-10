using Alarma.Core.Contracts;
using Alarma.Core.Events;
using UnityEngine;

namespace Alarma.Heist.Vault
{
    // Reja de seguridad frente a la bóveda. Se abre pasando la tarjeta del gerente por el lector ([E]) o con el
    // dispositivo de hackeo (clic izquierdo apuntando a la reja). Ninguna de las dos hace ruido.
    public sealed class KeycardGate : MonoBehaviour, IInteractable, IItemTarget, IDescribable, IRestockable
    {
        private const string Hack = "hackeo";
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor");
        private static readonly Color Locked = new Color(.91f, .27f, .24f), Unlocked = new Color(.2f, .85f, .4f);
        [SerializeField] private string key = "banco_boveda";
        [SerializeField, Tooltip("Bisagra de la reja.")] private Transform pivot;
        [SerializeField, Tooltip("Grados que gira al abrirse, sobre el eje vertical.")] private float openAngle = 165f;
        [SerializeField, Tooltip("Luz del lector: roja cerrada, verde abierta.")] private Renderer led;
        [SerializeField, Min(0f)] private float swipeSeconds = 1f;
        [SerializeField, Tooltip("Zona de [E] y del hackeo frente a la reja; se apaga abierta para no tapar la bóveda.")] private Collider zone;
        private Quaternion closed;
        private MaterialPropertyBlock block;

        public bool IsOpen { get; private set; }

        public void Configure(string accessKey, Transform gatePivot, float angle, Renderer readerLed, Collider interactionZone)
        {
            key = accessKey; pivot = gatePivot; openAngle = angle; led = readerLed; zone = interactionZone;
        }

        private void Awake()
        {
            if (pivot != null) closed = pivot.localRotation;
            Paint(Locked);
        }

        public float InteractionDuration => swipeSeconds;
        public Vector3 PromptPoint => led != null ? led.bounds.center : transform.position + Vector3.up * 1.2f;
        public string DescribeTitle => "Reja de la bóveda";

        public string Describe(GameObject viewer) => IsOpen ? "Abierta: la puerta blindada solo cede a la termita."
            : "Se abre con la <b>tarjeta del gerente</b> (escritorio de la gerencia) o con el <b>dispositivo de hackeo</b>.";

        public string PromptFor(GameObject interactor)
        {
            if (IsOpen) return "";
            return HasCard(interactor) ? "Pasar la tarjeta" : "Necesitas la tarjeta del gerente o el dispositivo de hackeo";
        }

        public bool CanInteract(GameObject interactor) => !IsOpen && HasCard(interactor);

        public string Interact(GameObject interactor)
        {
            if (IsOpen || !HasCard(interactor)) return "";
            Open();
            return "Reja abierta. Coloca la termita en la puerta blindada";
        }

        public bool Accepts(string itemId) => itemId == Hack && !IsOpen;

        public string UseItem(string itemId, GameObject user)
        {
            if (!Accepts(itemId)) return "";
            Open();
            return "Lector hackeado: reja abierta";
        }

        public bool NeedsRestock => IsOpen;

        public void Restock()
        {
            IsOpen = false;
            if (pivot != null) pivot.localRotation = closed;
            if (zone != null) zone.enabled = true;
            Paint(Locked);
        }

        private bool HasCard(GameObject interactor) => interactor.TryGetComponent(out AccessKeyring keyring) && keyring.Has(key);

        private void Open()
        {
            IsOpen = true;
            if (pivot != null) pivot.localRotation = closed * Quaternion.Euler(0f, openAngle, 0f);
            if (zone != null) zone.enabled = false;
            Paint(Unlocked);
            GameSounds.Play(SoundCue.UiConfirm, transform.position);
        }

        private void Paint(Color color)
        {
            if (led == null) return;
            block ??= new MaterialPropertyBlock();
            led.GetPropertyBlock(block);
            block.SetColor(BaseColor, color);
            block.SetColor(Emission, color * 2f);
            led.SetPropertyBlock(block);
        }
    }
}
