using UnityEngine;

namespace Alarma.Player.Masks
{
    // Una máscara de la tienda: nombre, precio y modelo (Art/Masks, origen entre los ojos, frente hacia +Z).
    // Agregar una máscara es crear otro asset y sumarlo al catálogo, sin tocar código.
    [CreateAssetMenu(menuName = "Alarma/Máscaras/Máscara", fileName = "Mascara")]
    public sealed class MaskDefinition : ScriptableObject
    {
        [SerializeField] private string id = "mascara";
        [SerializeField] private string displayName = "Máscara";
        [SerializeField, Min(0)] private int price = 100;
        [SerializeField] private GameObject model;
        [SerializeField, Tooltip("Ícono para el inventario (build_masks.py --icons).")] private Texture2D icon;
        [SerializeField, Tooltip("Ajuste fino sobre la cara (metros, ejes de la cabeza: x derecha, y arriba, z adelante).")]
        private Vector3 offset;

        public string Id => id;
        public string DisplayName => displayName;
        public int Price => price;
        public GameObject Model => model;
        public Texture2D Icon => icon;
        public Vector3 Offset => offset;

        public void Configure(string maskId, string label, int cost, GameObject mesh, Texture2D picture, Vector3 nudge = default)
        {
            id = maskId; displayName = label; price = Mathf.Max(0, cost); model = mesh; icon = picture; offset = nudge;
        }
    }
}
