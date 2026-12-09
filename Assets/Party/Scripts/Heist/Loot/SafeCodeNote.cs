using Alarma.Core.Contracts;
using UnityEngine;

namespace Alarma.Heist.Loot
{
    // Nota con el código de las cajas fuertes del local, escondida cerca de la caja. Al leerla, el jugador lo aprende.
    public sealed class SafeCodeNote : MonoBehaviour, IInteractable, IDescribable
    {
        [SerializeField] private Safe[] safes = System.Array.Empty<Safe>();

        public void Configure(Safe[] shopSafes) => safes = shopSafes;

        public float InteractionDuration => 0f;
        public Vector3 PromptPoint => transform.position + Vector3.up * .05f;
        public string DescribeTitle => "Nota con un código";

        public string Describe(GameObject viewer) => "Léela con E: después puedes abrir la caja fuerte del local sin herramientas ni ruido.";

        public string PromptFor(GameObject interactor) => "Leer la nota";
        public bool CanInteract(GameObject interactor) => interactor.GetComponent<SafeCodeBook>() != null;

        public string Interact(GameObject interactor)
        {
            var book = interactor.GetComponent<SafeCodeBook>();
            if (book == null || safes.Length == 0) return "";
            var codes = new string[safes.Length];
            for (int i = 0; i < safes.Length; i++) { book.Learn(safes[i]); codes[i] = safes[i].Code; }
            return "Código de la caja fuerte: " + string.Join(" / ", codes);
        }
    }
}
