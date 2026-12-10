using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Player.Masks
{
    // Máscaras a la venta en la tienda de la guarida (GDD 7.1: la máscara se compra desde el inicio).
    [CreateAssetMenu(menuName = "Alarma/Máscaras/Catálogo de máscaras", fileName = "CatalogoMascaras")]
    public sealed class MaskCatalog : ScriptableObject
    {
        [SerializeField] private List<MaskDefinition> masks = new List<MaskDefinition>();

        public IReadOnlyList<MaskDefinition> Masks => masks;

        public MaskDefinition Find(string id) => masks.Find(mask => mask != null && mask.Id == id);

        // Siempre de la más barata a la más cara: así se muestran en la tienda.
        public void Configure(IEnumerable<MaskDefinition> items)
        {
            masks = new List<MaskDefinition>(items);
            masks.Sort((a, b) => a.Price.CompareTo(b.Price));
        }
    }
}
