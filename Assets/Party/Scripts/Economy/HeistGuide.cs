using System;
using System.Collections.Generic;
using UnityEngine;
using Alarma.Player.Items;

namespace Alarma.Economy
{
    // Una etapa de robo, de la más fácil a la más difícil: qué local, cuántas estrellas da, cómo se roba, qué se
    // necesita (ids de objetos de la tienda) y qué nivel de la tienda la abre.
    [Serializable]
    public sealed class HeistStage
    {
        public string Title = "Minimarket";
        [Range(1, 5)] public int Stars = 1;
        public ItemTier Tier = ItemTier.Starter;
        [TextArea(3, 8)] public string HowTo = "";
        [TextArea(1, 3)] public string Police = "";
        public string[] Items = Array.Empty<string>();
    }

    // Guía de atracos de la banda: la tienda agrupa sus productos por etapa y el cuaderno de la mesa las explica.
    // Agregar una etapa o cambiar un texto es editar el asset, sin tocar código.
    [CreateAssetMenu(menuName = "Alarma/Economía/Guía de atracos", fileName = "GuiaDeAtracos")]
    public sealed class HeistGuide : ScriptableObject
    {
        [SerializeField] private List<HeistStage> stages = new List<HeistStage>();
        [SerializeField, TextArea(2, 4)] private string footer = "";

        public IReadOnlyList<HeistStage> Stages => stages;
        public string Footer => footer;

        public void Configure(IEnumerable<HeistStage> all, string closing) { stages = new List<HeistStage>(all); footer = closing; }

        // Etapa donde se ofrece un objeto (la primera que lo pide); -1 si ninguna.
        public int StageOf(string itemId)
        {
            for (int i = 0; i < stages.Count; i++)
                if (Array.IndexOf(stages[i].Items, itemId) >= 0) return i;
            return -1;
        }
    }
}
