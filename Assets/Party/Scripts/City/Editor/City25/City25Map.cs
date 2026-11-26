using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Alarma.UI.Map;

namespace Alarma.City.Editor
{
    // Datos del mapa (tecla M) y del minimapa: fondo, categorías, iconos y lugares del plano.
    internal static class City25Map
    {
        public static CityMapDefinition Create(string folder)
        {
            var catalog = City25Paths.Read<MapCatalog>(City25Paths.MapData + "/map_places.json");
            var map = ScriptableObject.CreateInstance<CityMapDefinition>();
            map.Title = "Villa Alarma";
            map.Background = Texture("plano", true);
            map.PlayerIcon = Texture("jugador", false);
            map.WorldMin = new Vector2(catalog.world_min[0], catalog.world_min[1]);
            map.WorldMax = new Vector2(catalog.world_max[0], catalog.world_max[1]);
            map.Categories = catalog.categories.Select(c => new MapCategory
            {
                Id = c.id, Label = c.label.Split('(')[0].Trim(), Group = c.group, Icon = Texture(c.id, false),
                Color = ColorUtility.TryParseHtmlString(c.color, out Color color) ? color : Color.white
            }).ToArray();
            map.Places = catalog.places.Select(p => new MapPlace { Category = p.category, Name = p.name, Position = City25Paths.World(p.x, p.y) }).ToArray();
            AssetDatabase.CreateAsset(map, folder + "/Data/CityMap.asset");
            return map;
        }

        private static Texture2D Texture(string id, bool background)
        {
            string path = City25Paths.Navigation + "/" + id + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter
                ?? throw new FileNotFoundException("Falta una textura del mapa", path);
            var compression = background ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            int maxSize = background ? 2048 : 128;
            if (importer.textureType != TextureImporterType.Default || importer.textureShape != TextureImporterShape.Texture2D
                || importer.mipmapEnabled != background || importer.textureCompression != compression
                || importer.alphaIsTransparency == background || importer.maxTextureSize != maxSize
                || importer.npotScale != TextureImporterNPOTScale.None || importer.wrapMode != TextureWrapMode.Clamp
                || importer.filterMode != (background ? FilterMode.Trilinear : FilterMode.Bilinear))
            {
                importer.textureType = TextureImporterType.Default;
                importer.textureShape = TextureImporterShape.Texture2D;
                importer.mipmapEnabled = background;
                importer.textureCompression = compression;
                importer.alphaIsTransparency = !background;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = maxSize;
                importer.filterMode = background ? FilterMode.Trilinear : FilterMode.Bilinear;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path)
                ?? throw new InvalidDataException($"Unity no importó '{path}' como textura 2D.");
        }
    }
}
