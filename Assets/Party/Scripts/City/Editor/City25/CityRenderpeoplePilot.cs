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
    internal static class CityRenderpeoplePilot
    {
        private const string Root = "Assets/Party/Generated/RenderpeoplePilot";
        internal const string WalkTrack = Root + "/LocomocionRenderpeople.json";
        private const string Eric = "rp_eric_rigged_001", Claudia = "rp_claudia_rigged_002", Carla = "rp_carla_rigged_001";
        private static readonly string[] ModelIds = { Eric, Claudia, Carla };
        private static readonly string[] CivilianInputs = ModelIds
            .SelectMany(id => new[] { "_u3d.fbx", "_dif.jpg", "_norm.jpg" }.Select(suffix => Source(id) + suffix)).ToArray();
        // Guardias y policías son solo hombres (Alain, 2026-12-06): todos sobre Eric. La variedad sale del equipo:
        // patrulla y táctico (chaleco de placas) en la policía. Todos los guardias llevan lentes oscuros.
        private static readonly (string id, string name, bool variant)[] OfficerIds = { (Eric, "Patrulla", false), (Eric, "Tactico", true) };
        private static readonly (string id, string name, bool variant)[] GuardIds = { (Eric, "Vigilante", false) };
        private static readonly string[] UniformInputs = OfficerIds.Select(entry => ColorPath(entry.id, "policia"))
            .Concat(GuardIds.Select(entry => ColorPath(entry.id, "seguridad"))).Distinct().ToArray();
        internal static string[] Inputs => RequiredAssets(CityWardrobeCatalog.Load())
            .Concat(ModelIds.Select(id => Source(id) + "_u3d.fbx.meta")).Append(WalkTrack).Append(CityWardrobeCatalog.Path).ToArray();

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
            string missing = RequiredAssets(wardrobe).FirstOrDefault(path => !File.Exists(path));
            if (missing != null) throw new FileNotFoundException("Falta un recurso del elenco Humanoid.", missing);
            var walk = new CityCivilianWalk(WalkTrack);
            City25Products.LoadHandPoses(out var handPoses);
            var natives = ModelIds.ToDictionary(id => id, id => PrepareModel(id, output, walk, handPoses.GetValueOrDefault(id switch
            {
                Claudia => "Cinturon_Cuero_Claudia",
                Carla => "Cinturon_Cuero_Carla",
                _ => "Cinturon_Cuero"
            })));
            var models = wardrobe.street.Select(entry =>
            {
                string model = ResolveModel(entry.model);
                return entry.look.Length == 0 ? natives[model] : PrepareOutfit(natives[model], model, entry, output);
            }).ToArray();
            var police = OfficerIds.Select(entry => PrepareUniform(natives[entry.id], entry.id, "policia", entry.name + "_Policia", output, true, entry.variant)).ToArray();
            var guards = GuardIds.Select(entry => PrepareUniform(natives[entry.id], entry.id, "seguridad", entry.name + "_Seguridad", output, false, entry.variant)).ToArray();
            var (street, buyers) = CityRenderpeopleShopper.Prepare(models, wardrobe.street.Select(entry => entry.id).ToArray(), output);
            return new Cast
            {
                Civilians = models, PoliceUniforms = police, GuardUniforms = guards, Walkers = street, Shoppers = buyers,
                ShopUniforms = new CityBusinessUniforms(output, wardrobe)
            };
        }

        private static IEnumerable<string> RequiredAssets(CityWardrobeCatalog wardrobe) =>
            CivilianInputs.Concat(UniformInputs)
                .Concat(wardrobe.street.Where(entry => entry.look.Length > 0)
                    .Select(entry => ColorPath(ResolveModel(entry.model), entry.look)))
                .Concat(wardrobe.uniforms.SelectMany(uniform => ModelIds.Select(model => ColorPath(model, uniform.id))));

        private static string ResolveModel(string name) => name switch
        {
            "eric" => Eric,
            "claudia" => Claudia,
            "carla" => Carla,
            _ => throw new InvalidOperationException("Modelo desconocido en el catálogo de ropa: " + name)
        };

        internal static string ModelId(Animator avatar)
        {
            if (!avatar || !avatar.isHuman) return null;
            string modelPath = AssetDatabase.GetAssetPath(avatar.avatar);
            return ModelIds.FirstOrDefault(id => Source(id) + "_u3d.fbx" == modelPath);
        }

        private static string Source(string id) => $"{Root}/{id}/{id}";
        private static string ColorPath(string id, string outfit) => Source(id) +
            (outfit.Length == 0 ? "_dif.jpg" : "_ropa_" + outfit + ".png");

        private static GameObject PrepareModel(string id, string output, CityCivilianWalk walk, HandPose beltGrip)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Source(id) + "_u3d.fbx")
                ?? throw new InvalidOperationException("Unity no cargó el FBX " + id);
            var wrapper = new GameObject(id);
            try
            {
                var body = (GameObject)PrefabUtility.InstantiatePrefab(model, wrapper.transform);
                var animator = body.GetComponent<Animator>();
                if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid)
                    throw new InvalidOperationException(id + " requiere su Avatar Humanoid original.");
                var skin = body.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                if (!skin.sharedMesh || skin.bones.Length != skin.sharedMesh.bindposeCount
                    || skin.bones.Any(bone => !bone || !bone.IsChildOf(body.transform)))
                    throw new InvalidOperationException(id + " perdió referencias del esqueleto de la malla.");
                walk.Bind(wrapper, animator, skin, $"{output}/Controllers/{id}_Marcha.asset");
                var (mouth, eyelids) = NeutralFace(id);
                wrapper.AddComponent<HumanoidFace>().Configure(animator, skin, mouth, eyelids, id is Eric or Claudia);
                var gripCalibration = wrapper.AddComponent<ProductGripCalibration>();
                gripCalibration.ConfigureBelt(beltGrip);
                if (id is Eric or Claudia)
                    gripCalibration.ConfigureCup(id == Claudia ? -22f : 0f, id == Claudia ? .011f : .013f);
                float floor = RenderBounds(skin, wrapper.transform).min.y;
                // El Avatar resuelve los huesos y la locomoción escribe la pose sobre ese mismo esqueleto.
                animator.applyRootMotion = false;
                animator.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                body.transform.localPosition -= Vector3.up * floor;
                foreach (var bone in body.GetComponentsInChildren<Transform>(true))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(bone);
                Dress(skin, BuildMaterial(id, "", output));
                return SaveCivil(wrapper, id + "_Civil", output);
            }
            finally { UnityEngine.Object.DestroyImmediate(wrapper); }
        }

        // La boca se ajusta en metros. Los párpados usan la fracción de cierre del parpadeo.
        private static (Vector2 mouth, float eyelids) NeutralFace(string id) => id switch
        {
            Eric => (new Vector2(.00065f, .0032f), .14f),
            Claudia => (new Vector2(.00025f, .00225f), .21f),
            Carla => (new Vector2(.0007f, .0013f), 0f),
            _ => (Vector2.zero, 0f)
        };

        internal static Material BuildMaterial(string id, string outfit, string output)
        {
            string name = outfit.Length == 0 ? id : id + "_" + outfit;
            string assetPath = $"{output}/Materials/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? throw new InvalidOperationException("No se encontró URP Lit.");
            var material = new Material(shader) { name = name };
            material.SetTexture("_BaseMap", LoadTexture(ColorPath(id, outfit), false));
            material.SetTexture("_BumpMap", LoadTexture(Source(id) + "_norm.jpg", true));
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_Smoothness", .23f);
            AssetDatabase.CreateAsset(material, assetPath);
            return material;
        }

        private static GameObject PrepareOutfit(GameObject model, string id, CityWardrobeCatalog.StreetLook look, string output)
        {
            var variant = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                var skin = variant.GetComponentInChildren<SkinnedMeshRenderer>();
                Dress(skin, BuildMaterial(id, look.look, output));
                if (!string.IsNullOrEmpty(look.accessory))
                {
                    var avatar = variant.GetComponentInChildren<Animator>();
                    var main = CityWardrobeAccessories.Textile(output, look.look + "_Accesorio",
                        look.accessory == "lentes" ? "32323C" : look.colors[0]);
                    var band = CityWardrobeAccessories.Textile(output, look.look + "_Banda", look.colors[1]);
                    var cloud = CityWardrobeAccessories.ReadSkin(skin, variant.transform);
                    CityWardrobeAccessories.Headwear(look.accessory, look.id, avatar, variant.transform, cloud, output, main, band);
                }
                return SaveCivil(variant, id + "_" + look.look + "_Civil", output);
            }
            finally { UnityEngine.Object.DestroyImmediate(variant); }
        }

        private static GameObject PrepareUniform(GameObject model, string id, string outfit, string name, string output, bool police, bool variant)
        {
            var look = (GameObject)PrefabUtility.InstantiatePrefab(model);
            look.name = name;
            try
            {
                var skin = look.GetComponentInChildren<SkinnedMeshRenderer>();
                Dress(skin, BuildMaterial(id, outfit, output));
                CityServiceUniform.Fit(look, skin, output, police, glasses: !police, tactical: police && variant);
                return SaveCivil(look, name, output);
            }
            finally { UnityEngine.Object.DestroyImmediate(look); }
        }

        internal static void Dress(SkinnedMeshRenderer skin, Material material)
        {
            skin.sharedMaterials = Enumerable.Repeat(material, skin.sharedMesh.subMeshCount).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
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
