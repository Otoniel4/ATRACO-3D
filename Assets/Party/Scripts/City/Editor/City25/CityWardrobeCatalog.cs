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
            public string id, model, look, accessory;
            public string[] colors;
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
