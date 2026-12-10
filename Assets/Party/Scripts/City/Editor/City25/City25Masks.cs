using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Alarma.Economy;
using Alarma.Player.Masks;
using Alarma.UI.Hud;
using Alarma.UI.Store;
using Alarma.City.Playtest.Editor;

namespace Alarma.City.Editor
{
    // Máscaras de la tienda de la guarida: crea los assets de cada máscara (modelos de build_masks.py), el catálogo y el
    // guardarropa, y conecta al jugador (MaskWearer, tecla Q), la tienda, el guardado de la banda y el aviso en pantalla.
    internal static class City25Masks
    {
        private const string Folder = "Assets/Party/Data/Masks", Models = "Assets/Party/Art/Masks", Icons = "Assets/Party/Art/UI/Items";
        // Id, nombre en la tienda y precio. Todas desde el inicio (GDD 7.1).
        private static readonly (string id, string name, int price)[] Masks =
        {
            ("bandana", "Bandana", 60), ("hockey", "Máscara de hockey", 150), ("calavera", "Máscara de calavera", 220), ("payaso", "Máscara de payaso", 280),
        };

        internal static string[] Inputs => Masks.Select(m => Model(m.id)).ToArray();

        internal static void Place(ReviewPlayerRig.Parts rig, BandEconomy band, StoreScreen store)
        {
            Directory.CreateDirectory(Folder);
            var definitions = Masks.Select(m =>
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model(m.id))
                    ?? throw new FileNotFoundException("Falta el modelo de la máscara (build_masks.py).", Model(m.id));
                var mask = LoadOrCreate<MaskDefinition>($"{Folder}/Mascara_{m.id}.asset");
                mask.Configure(m.id, m.name, m.price, model, Icon(m.id));
                EditorUtility.SetDirty(mask);
                return mask;
            }).ToArray();
            var catalog = LoadOrCreate<MaskCatalog>(Folder + "/CatalogoMascaras.asset");
            catalog.Configure(definitions);
            EditorUtility.SetDirty(catalog);
            var wardrobe = LoadOrCreate<MaskWardrobe>(Folder + "/GuardarropaMascaras.asset");
            wardrobe.Configure(catalog);
            EditorUtility.SetDirty(wardrobe);

            var wearer = rig.Player.gameObject.AddComponent<MaskWearer>();
            wearer.Configure(wardrobe, rig.Input, rig.Character);
            band.UseMasks(wardrobe);
            store.UseMasks(wardrobe);
            var feed = rig.Hud != null ? rig.Hud.GetComponentInChildren<NotificationFeed>(true) : null;
            if (feed == null) throw new InvalidOperationException("Falta el panel de avisos del jugador para las máscaras.");
            feed.gameObject.AddComponent<MaskNoticeView>().Configure(wearer, feed);
            // Fila «Accesorios» del inventario (Tab): elegir con flechas y ponerse o quitarse la máscara.
            var backpack = rig.Hud.GetComponentInChildren<InventoryScreen>(true)
                ?? throw new InvalidOperationException("Falta la pantalla de inventario del jugador para las máscaras.");
            backpack.UseMasks(wearer, wardrobe);
        }

        private static Texture2D Icon(string id)
        {
            string path = $"{Icons}/Icon_Mask_{char.ToUpperInvariant(id[0])}{id.Substring(1)}.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter
                ?? throw new FileNotFoundException("Falta el ícono de la máscara (build_masks.py --icons).", path);
            if (!importer.alphaIsTransparency || importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.textureType = TextureImporterType.Default;
                importer.textureShape = TextureImporterShape.Texture2D;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static string Model(string id) => $"{Models}/Mask_{char.ToUpperInvariant(id[0])}{id.Substring(1)}.fbx";

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
