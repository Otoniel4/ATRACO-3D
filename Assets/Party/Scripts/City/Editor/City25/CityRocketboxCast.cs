using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.AI.Street;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Elenco de la ciudad con avatares Microsoft Rocketbox (MIT): civiles del catálogo de ropa, policías y guardias con
    // su uniforme propio. Todo está en el repositorio, así que la ciudad se construye igual en cualquier copia clonada.
    internal static class CityRocketboxCast
    {
        // Marcha horneada de Quaternius y Mixamo, compartida por protagonistas y civiles.
        internal const string WalkTrack = "Assets/Party/Art/Characters/Locomotion/LocomocionHumanoid.json";
        // Policía de patrulla y táctico (chaleco); el guardia de seguridad lleva porra y no pistola.
        private static readonly (string model, string name)[] Officers = { ("Police_Male_03", "Patrulla"), ("Police_Male_06", "Tactico") };
        private static readonly (string model, string name)[] Guards = { ("Security_Male_01", "Vigilante") };

        internal static string[] Inputs
        {
            get
            {
                var wardrobe = CityWardrobeCatalog.Load();
                return Models(wardrobe).SelectMany(CityHeistCast.ModelInputs)
                    .Concat(wardrobe.street.Where(look => look.Dyed).Select(look => look.DyedTexture))
                    .Append(WalkTrack).Append(CityWardrobeCatalog.Path).ToArray();
            }
        }

        internal sealed class Cast
        {
            internal GameObject[] Civilians;
            internal GameObject[] PoliceUniforms;
            internal GameObject[] GuardUniforms;
            internal SidewalkWalker[] Walkers;
            internal PedestrianActor[] Shoppers;
            internal CityBusinessUniforms ShopUniforms;
        }

        internal static Cast Prepare(string output)
        {
            var wardrobe = CityWardrobeCatalog.Load();
            string missing = Models(wardrobe).SelectMany(CityHeistCast.ModelInputs).Append(WalkTrack).FirstOrDefault(path => !File.Exists(path));
            if (missing != null) throw new FileNotFoundException("Falta un recurso del elenco Rocketbox.", missing);
            var walk = new CityCivilianWalk(WalkTrack);
            City25Products.LoadHandPoses(out var handPoses);
            var belt = handPoses.GetValueOrDefault("Cinturon_Cuero");
            var bodies = new Dictionary<string, GameObject>();
            GameObject Body(string model) => bodies.TryGetValue(model, out var body) ? body : bodies[model] = PrepareBody(model, output, walk, belt);

            var civilians = wardrobe.street.Select(entry => entry.Dyed ? PrepareDyed(Body(entry.model), entry, output)
                : string.IsNullOrEmpty(entry.accessory) ? Body(entry.model) : PrepareAccessory(Body(entry.model), entry, output)).ToArray();
            var police = Officers.Select(entry => PrepareUniform(Body(entry.model), entry.name + "_Policia", output, true)).ToArray();
            var guards = Guards.Select(entry => PrepareUniform(Body(entry.model), entry.name + "_Seguridad", output, false)).ToArray();
            var (street, buyers) = CityCivilianShoppers.Prepare(civilians, wardrobe.street.Select(entry => entry.id).ToArray(), output);
            return new Cast
            {
                Civilians = civilians, PoliceUniforms = police, GuardUniforms = guards, Walkers = street, Shoppers = buyers,
                ShopUniforms = new CityBusinessUniforms(output, wardrobe)
            };
        }

        private static IEnumerable<string> Models(CityWardrobeCatalog wardrobe) =>
            wardrobe.street.Select(entry => entry.model).Concat(Officers.Select(o => o.model)).Concat(Guards.Select(g => g.model)).Distinct();

        private static GameObject PrepareBody(string model, string output, CityCivilianWalk walk, HandPose beltGrip)
        {
            var prepared = CityHeistCast.PrepareBody(model, model + "_Cuerpo", output, walk, false);
            var wrapper = (GameObject)PrefabUtility.InstantiatePrefab(prepared);
            try
            {
                wrapper.AddComponent<ProductGripCalibration>().ConfigureBelt(beltGrip);
                return SaveCivil(wrapper, model + "_Civil", output);
            }
            finally { UnityEngine.Object.DestroyImmediate(wrapper); }
        }

        private static GameObject PrepareAccessory(GameObject model, CityWardrobeCatalog.StreetLook look, string output)
        {
            var variant = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                var skin = variant.GetComponentInChildren<SkinnedMeshRenderer>();
                var avatar = variant.GetComponentInChildren<Animator>();
                var main = CityWardrobeAccessories.Textile(output, look.id + "_Accesorio", look.accessory == "lentes" ? "32323C" : look.colors[0]);
                var band = CityWardrobeAccessories.Textile(output, look.id + "_Banda", look.colors[1]);
                var cloud = CityWardrobeAccessories.ReadSkin(skin, variant.transform);
                CityWardrobeAccessories.Headwear(look.accessory, look.model, avatar, variant.transform, cloud, output, main, band);
                return SaveCivil(variant, look.id + "_Civil", output);
            }
            finally { UnityEngine.Object.DestroyImmediate(variant); }
        }

        // Misma persona y ropa con la prenda principal teñida: solo cambia la textura del cuerpo.
        private static GameObject PrepareDyed(GameObject model, CityWardrobeCatalog.StreetLook look, string output)
        {
            var variant = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                var texture = LoadTexture(look.DyedTexture, false);
                foreach (var skin in variant.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var materials = skin.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        if (materials[i] == null || !materials[i].name.EndsWith("_body", StringComparison.Ordinal)) continue;
                        string path = $"{output}/Materials/{look.id}_body.mat";
                        var dyed = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (dyed == null)
                        {
                            dyed = new Material(materials[i]) { name = look.id + "_body" };
                            dyed.SetTexture("_BaseMap", texture);
                            AssetDatabase.CreateAsset(dyed, path);
                        }
                        materials[i] = dyed;
                    }
                    skin.sharedMaterials = materials;
                }
                return SaveCivil(variant, look.id + "_Civil", output);
            }
            finally { UnityEngine.Object.DestroyImmediate(variant); }
        }

        // El uniforme viene modelado; solo se marcan los puntos que usan las animaciones (agarre, porra y pecho).
        private static GameObject PrepareUniform(GameObject model, string name, string output, bool police)
        {
            var look = (GameObject)PrefabUtility.InstantiatePrefab(model);
            look.name = name;
            try
            {
                CityUniformMarkers.Mark(look, look.GetComponentInChildren<SkinnedMeshRenderer>(), police);
                return SaveCivil(look, name, output);
            }
            finally { UnityEngine.Object.DestroyImmediate(look); }
        }

        private static GameObject SaveCivil(GameObject model, string name, string output)
        {
            model.name = name;
            return PrefabUtility.SaveAsPrefabAsset(model, $"{output}/Prefabs/{name}.prefab")
                ?? throw new IOException("No se guardó el aspecto " + name);
        }

        internal static Texture2D LoadTexture(string asset, bool normal)
        {
            var importer = AssetImporter.GetAtPath(asset) as TextureImporter
                ?? throw new InvalidOperationException("Falta la textura " + asset);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.maxTextureSize != 2048 || importer.sRGBTexture == normal
                || importer.textureCompression != TextureImporterCompression.Compressed)
            {
                importer.textureType = type;
                importer.maxTextureSize = 2048;
                importer.sRGBTexture = !normal;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
        }

        internal static Bounds RenderBounds(SkinnedMeshRenderer skin, Transform model)
        {
            var mesh = new Mesh();
            try
            {
                skin.BakeMesh(mesh);
                Matrix4x4 toModel = model.worldToLocalMatrix * skin.localToWorldMatrix;
                var vertices = mesh.vertices;
                var bounds = new Bounds(toModel.MultiplyPoint3x4(vertices[0]), Vector3.zero);
                foreach (var vertex in vertices) bounds.Encapsulate(toModel.MultiplyPoint3x4(vertex));
                if (bounds.size.y < 1.45f || bounds.size.y > 2.15f)
                    throw new InvalidOperationException($"Altura deformada en reposo: {bounds.size.y:F2} m.");
                return bounds;
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }
    }
}
