using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Importa como corresponde los recursos de la interfaz antes de armarla: el panel redondeado como sprite de 9 cortes
    // y la fuente Inter con sus datos incluidos (MapUi los carga desde Art/UI/Resources).
    internal static class City25InterfaceAssets
    {
        private const string Panel = "Assets/Party/Art/UI/Resources/Interfaz/PanelRedondo.png";
        private const float Border = 16f;

        public static void Prepare()
        {
            if (AssetImporter.GetAtPath(Panel) is TextureImporter texture)
            {
                bool ready = texture.textureType == TextureImporterType.Sprite && texture.spriteBorder == Vector4.one * Border
                    && !texture.mipmapEnabled && texture.alphaIsTransparency;
                if (!ready)
                {
                    texture.textureType = TextureImporterType.Sprite;
                    texture.spriteImportMode = SpriteImportMode.Single;
                    texture.spriteBorder = Vector4.one * Border;
                    texture.mipmapEnabled = false;
                    texture.alphaIsTransparency = true;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    texture.filterMode = FilterMode.Bilinear;
                    texture.SaveAndReimport();
                }
            }
            else Debug.LogWarning("Falta el panel redondeado de la interfaz: " + Panel);
        }
    }
}
