using System.IO;
using Alarma.Heist.Loot;
using Alarma.Player.Items;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Playtest.Editor
{
    // Ajustes del botín (Data/Heist/Botin.asset) y modelo de la bolsa. Los usan el jugador y los locales.
    public static class LootAssets
    {
        private const string SettingsPath = "Assets/Party/Data/Heist/Botin.asset";
        private const string BagPath = "Assets/Party/Art/Props/Prop_LootBag.fbx";
        private const string CashPath = "Assets/Party/Art/Props/Prop_CashStack.fbx";
        private const string ItemPath = "Assets/Party/Data/Items/Item_bolsa_botin.asset";
        private const string IconPath = "Assets/Party/Art/UI/Items/Icon_Prop_LootBag.png"; // build_item_icons.py

        public static LootSettings Settings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LootSettings>(SettingsPath);
            if (settings != null) return settings;
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            settings = ScriptableObject.CreateInstance<LootSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            return settings;
        }

        public static GameObject BagModel() => AssetDatabase.LoadAssetAtPath<GameObject>(BagPath)
            ?? throw new FileNotFoundException("Falta el modelo de la bolsa de botín", BagPath);

        // La bolsa como objeto del inventario: aparece con el primer robo y se equipa en un espacio de herramienta o en el
        // libre. No tiene modelo en la mano ni acción: la dibuja ReviewLootBagView, colgada de las asas.
        public static ItemDefinition BagItem()
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemPath);
            if (item != null) return item;
            var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter
                           ?? throw new FileNotFoundException("Falta el ícono de la bolsa (build_item_icons.py)", IconPath);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.Configure("bolsa_botin", "Bolsa de botín", "Lleva lo robado. Pesa y llama la atención: G la lanza.",
                ItemCategory.Tool, ItemTier.Starter, 1, AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath), null, HoldStyle.Unset);
            Directory.CreateDirectory(Path.GetDirectoryName(ItemPath));
            AssetDatabase.CreateAsset(item, ItemPath);
            return item;
        }

        // Fajo de billetes con faja (build_props.py): llena cajones y cajas fuertes.
        public static GameObject CashModel() => AssetDatabase.LoadAssetAtPath<GameObject>(CashPath)
            ?? throw new FileNotFoundException("Falta el fajo de billetes", CashPath);
    }
}
