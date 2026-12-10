using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Heist.Loot;
using UnityEngine;

namespace Alarma.Heist.Vault
{
    // Puerta blindada de la bóveda: ni código ni taladro, solo la termita la abre (GDD: el banco exige equipo
    // avanzado). Antes hay que abrir la reja. La termita se oye en toda la cuadra.
    public sealed class VaultDoor : MonoBehaviour, IInteractable, IItemTarget, IDescribable, IRestockable
    {
        private const string Thermite = "termita";
        [SerializeField] private LootSettings settings;
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private KeycardGate gate;
        [SerializeField, Tooltip("Bisagra de la puerta.")] private Transform pivot;
        [SerializeField, Tooltip("Grados que gira al abrirse, sobre el eje vertical.")] private float openAngle = 100f;
        private Quaternion closed;

        public bool IsOpen { get; private set; }

        public void Configure(LootSettings lootSettings, NoiseChannel noiseChannel, KeycardGate securityGate, Transform doorPivot, float angle)
        {
            settings = lootSettings; noise = noiseChannel; gate = securityGate; pivot = doorPivot; openAngle = angle;
        }

        private void Awake() { if (pivot != null) closed = pivot.localRotation; }

        private bool GateOpen => gate == null || gate.IsOpen;

        // Solo informa: se abre con la termita (clic izquierdo), no con E.
        public float InteractionDuration => 0f;
        public Vector3 PromptPoint => transform.position + Vector3.up * 1.6f;
        public string PromptFor(GameObject interactor) => IsOpen || !GateOpen ? "" : "Puerta blindada: coloca la termita (clic izq.)";
        public bool CanInteract(GameObject interactor) => false;
        public string Interact(GameObject interactor) => "";

        public string DescribeTitle => "Bóveda";

        public string Describe(GameObject viewer)
        {
            if (IsOpen) return "Abierta: llena la bolsa con los lingotes y los fajos.";
            return GateOpen ? "Puerta blindada. Solo la <b>termita</b> la abre (tienda, nivel Avanzado). Hace mucho ruido."
                : "Primero abre la reja (tarjeta del gerente o hackeo). Después, la puerta blindada solo cede a la <b>termita</b>.";
        }

        public bool Accepts(string itemId) => itemId == Thermite && !IsOpen && GateOpen;

        public string UseItem(string itemId, GameObject user)
        {
            if (!Accepts(itemId)) return "";
            noise?.Raise(transform.position, settings != null ? settings.DrillNoise * 3f : 50f, NoiseKind.Explosion, user);
            GameSounds.Play(SoundCue.Explosion, transform.position);
            IsOpen = true;
            if (pivot != null) pivot.localRotation = closed * Quaternion.Euler(0f, openAngle, 0f);
            return "¡La termita abrió la bóveda!";
        }

        public bool NeedsRestock => IsOpen;

        public void Restock()
        {
            IsOpen = false;
            if (pivot != null) pivot.localRotation = closed;
        }
    }
}
