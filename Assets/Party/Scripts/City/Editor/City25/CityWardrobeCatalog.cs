using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Alarma.City.Editor
{
    [Serializable]
    internal sealed class CityWardrobeCatalog
    {
        internal const string Path = "Assets/Party/Art/Characters/Wardrobe~/wardrobe.json";
        public StreetLook[] street;
        public Uniform[] uniforms;

        [Serializable]
        internal sealed class StreetLook
        {
            public string id, model, accessory;
            public string[] colors;
            // Tinte de la prenda principal (build_outfit_dyes.py): la textura teñida está en Rocketbox/Tintes/<id>_body.png.
            public Dye[] dye;
            public bool Dyed => dye != null && dye.Length > 0;
            public string DyedTexture => "Assets/Party/Art/Characters/Rocketbox/Tintes/" + id + "_body.png";
        }

        [Serializable]
        internal sealed class Dye
        {
            public float hue, spread, min_sat, max_sat, min_val, max_val;
            public string target;
        }

        [Serializable]
        internal sealed class Uniform
        {
            public string id, business, badge, apron, headwear;
            public string[] roles;
        }

        internal static CityWardrobeCatalog Load() => JsonUtility.FromJson<CityWardrobeCatalog>(File.ReadAllText(Path));

        internal Uniform ForPost(string business, string role) =>
            uniforms.FirstOrDefault(uniform => uniform.business == business && Array.IndexOf(uniform.roles, role) >= 0)
            ?? uniforms.Single(uniform => uniform.business == business && uniform.roles.Length == 0);
    }
}
