using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Alarma.Player.Masks
{
    // Máscaras que tiene la banda y la elegida (estado compartido con ScriptableObject + Observer): la tienda compra y
    // elige, MaskWearer la muestra en la cara. Solo en memoria: al empezar lo carga el guardado de la banda (BandEconomy).
    [CreateAssetMenu(menuName = "Alarma/Máscaras/Guardarropa de máscaras", fileName = "GuardarropaMascaras")]
    public sealed class MaskWardrobe : ScriptableObject
    {
        [SerializeField] private MaskCatalog catalog;
        [NonSerialized] private readonly HashSet<string> owned = new HashSet<string>();
        [NonSerialized] private MaskDefinition selected;

        public event Action Changed;

        public MaskCatalog Catalog => catalog;
        public MaskDefinition Selected => selected;
        public IEnumerable<string> OwnedIds => owned;
        public bool Owns(MaskDefinition mask) => mask != null && owned.Contains(mask.Id);

        // Las compradas, de la más barata a la más cara (el orden de las flechas del inventario).
        public IReadOnlyList<MaskDefinition> Owned => catalog == null ? Array.Empty<MaskDefinition>()
            : catalog.Masks.Where(Owns).OrderBy(mask => mask.Price).ToList();

        // Elige la siguiente (+1) o la anterior (-1) de las compradas, dando la vuelta.
        public void Cycle(int step)
        {
            var list = Owned;
            if (list.Count == 0) return;
            int index = selected == null ? -1 : list.ToList().IndexOf(selected);
            int next = ((index < 0 ? 0 : index + step) % list.Count + list.Count) % list.Count;
            Select(list[next]);
        }

        public void Configure(MaskCatalog masks) => catalog = masks;

        private void OnEnable() { owned.Clear(); selected = null; }

        // La primera máscara comprada queda elegida.
        public void Add(MaskDefinition mask)
        {
            if (mask == null || !owned.Add(mask.Id)) return;
            if (selected == null) selected = mask;
            Changed?.Invoke();
        }

        public void Select(MaskDefinition mask)
        {
            if (!Owns(mask) || selected == mask) return;
            selected = mask;
            Changed?.Invoke();
        }

        public void Restore(IEnumerable<string> ids, string selectedId)
        {
            owned.Clear();
            selected = null;
            if (catalog != null && ids != null)
                foreach (var id in ids) if (catalog.Find(id) != null) owned.Add(id);
            if (catalog != null && !string.IsNullOrEmpty(selectedId) && owned.Contains(selectedId)) selected = catalog.Find(selectedId);
            Changed?.Invoke();
        }
    }
}
