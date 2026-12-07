using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Alarma.City.Editor
{
    internal static class CivilRiceReviewBuilder
    {
        internal const string Root = "Assets/Party/Generated/CC5Review";
        private const string ModelPath = Root + "/Civil_Cazadora.fbx";
        private const string WalkClipName = "Marcha CC5";
        internal const string CityWalkClipName = "Marcha natural CC5";

        internal static GameObject ImportCivil()
        {
            if (!File.Exists(ModelPath) || !File.Exists(Root + "/Pbr.tsv"))
                throw new FileNotFoundException("Faltan el FBX o los mapas PBR del civil CC5 en " + Root);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter
                ?? throw new InvalidOperationException("No se importó Civil_Cazadora.fbx.");
            ConfigureModel(importer);
            return AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath)
                   ?? throw new InvalidOperationException("El FBX del civil CC5 no contiene un modelo.");
        }

        internal static void ApplyCivilMaterials(GameObject character)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit")
                ?? throw new InvalidOperationException("Falta el shader URP Lit.");
            ApplyMaterials(character, BuildMaterials(lit));
        }

        private static void ConfigureModel(ModelImporter importer)
        {
            if (importer.animationType != ModelImporterAnimationType.Human || !importer.importAnimation
                || importer.optimizeGameObjects || importer.skinWeights != ModelImporterSkinWeights.Custom || !importer.isReadable)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.optimizeGameObjects = false;
                importer.skinWeights = ModelImporterSkinWeights.Custom;
                importer.maxBonesPerVertex = 8;
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
            var imported = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath)?.GetComponent<Animator>();
            if (imported == null || !imported.isHuman || imported.avatar == null || !imported.avatar.isValid
                || imported.GetBoneTransform(HumanBodyBones.RightThumbDistal) == null
                || imported.GetBoneTransform(HumanBodyBones.RightLittleDistal) == null)
            {
                var desc = importer.humanDescription;
                desc.human = GetHumanoidMap();
                importer.humanDescription = desc;
                importer.SaveAndReimport();
            }
            // Unity puede asignar la duración completa incluso a la toma de calibración 0_T-Pose.
            var walk = importer.defaultClipAnimations
                .Where(clip => clip.lastFrame - clip.firstFrame > 20f &&
                    (clip.takeName.EndsWith("_TempMotion", StringComparison.OrdinalIgnoreCase) ||
                     clip.takeName.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0))
                .OrderByDescending(clip => clip.takeName.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0)
                .FirstOrDefault() ?? throw new InvalidOperationException("El FBX del civil no contiene la toma de marcha.");
            var cityWalk = importer.defaultClipAnimations.Single(clip => clip.takeName == walk.takeName);
            float walkStart = cityWalk.firstFrame + 33f;
            float walkEnd = walkStart + 90f;
            if (cityWalk.lastFrame < walkEnd)
                throw new InvalidOperationException("La toma original del CC5 no contiene el ciclo de marcha calibrado.");
            var clips = importer.clipAnimations;
            if (clips.Length == 2 && clips[0].name == WalkClipName && clips[0].takeName == walk.takeName
                && clips[1].name == CityWalkClipName && clips[1].takeName == walk.takeName
                && Mathf.Approximately(clips[1].firstFrame, walkStart) && Mathf.Approximately(clips[1].lastFrame, walkEnd)
                && clips[1].loopTime && clips[1].loopPose) return;

            walk.name = WalkClipName;
            walk.loopTime = true;
            walk.lockRootPositionXZ = true;
            walk.lockRootRotation = true;
            walk.lockRootHeightY = true;
            cityWalk.name = CityWalkClipName;
            cityWalk.firstFrame = walkStart;
            cityWalk.lastFrame = walkEnd;
            cityWalk.loopTime = true;
            cityWalk.loopPose = true;
            cityWalk.lockRootPositionXZ = true;
            cityWalk.lockRootRotation = true;
            cityWalk.lockRootHeightY = true;
            importer.clipAnimations = new[] { walk, cityWalk };
            importer.SaveAndReimport();
        }

        internal static HumanBone[] GetHumanoidMap()
        {
            var mapping = new List<HumanBone>();
            void Map(string human, string cc)
                => mapping.Add(new HumanBone { humanName = human, boneName = "CC_Base_" + cc,
                    limit = new HumanLimit { useDefaultValues = true } });
            Map("Hips", "Hip");
            Map("Spine", "Waist");
            Map("Chest", "Spine01");
            Map("UpperChest", "Spine02");
            Map("Neck", "NeckTwist01");
            Map("Head", "Head");
            string[] unityFingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
            string[] ccFingers = { "Thumb", "Index", "Mid", "Ring", "Pinky" };
            string[] joints = { "Proximal", "Intermediate", "Distal" };
            foreach (string side in new[] { "Left", "Right" })
            {
                string ccSide = side[0] + "_";
                Map(side + "Shoulder", ccSide + "Clavicle");
                Map(side + "UpperArm", ccSide + "Upperarm");
                Map(side + "LowerArm", ccSide + "Forearm");
                Map(side + "Hand", ccSide + "Hand");
                Map(side + "UpperLeg", ccSide + "Thigh");
                Map(side + "LowerLeg", ccSide + "Calf");
                Map(side + "Foot", ccSide + "Foot");
                Map(side + "Toes", ccSide + "ToeBase");
                for (int finger = 0; finger < unityFingers.Length; finger++)
                for (int joint = 0; joint < joints.Length; joint++)
                    Map(side + " " + unityFingers[finger] + " " + joints[joint],
                        ccSide + ccFingers[finger] + (joint + 1));
            }
            return mapping.ToArray();
        }

        internal static Dictionary<string, Material> BuildMaterials(Shader shader, string manifest = "Pbr.tsv", string prefix = "CC_")
        {
            var result = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadAllLines(Root + "/" + manifest).Skip(1))
            {
                string[] columns = line.Split('\t');
                var material = GetMaterial(shader, prefix + columns[0], Color.white);
                SetMap(material, "_BaseMap", columns[1], false);
                SetMap(material, "_BumpMap", columns[2], true, "_NORMALMAP");
                SetMap(material, "_MetallicGlossMap", columns[3], false, "_METALLICSPECGLOSSMAP");
                SetMap(material, "_OcclusionMap", columns[4], false, "_OCCLUSIONMAP");
                bool faceSkin = columns[0] == "Std_Skin_Head";
                bool skin = columns[0].StartsWith("Std_Skin_", StringComparison.Ordinal);
                material.SetFloat("_Smoothness", columns[3].Length == 0 ? .35f : skin ? .55f : 1f);
                material.SetFloat("_BumpScale", faceSkin ? .75f : 1f);
                material.SetFloat("_Cutoff", columns[5] == "1" ? .32f : .01f);
                material.SetFloat("_AlphaClip", columns[5] == "1" ? 1f : 0f);
                material.SetFloat("_Cull", columns[5] == "1" || columns[6] == "1" ? 0f : 2f);
                if (columns[5] == "1") material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = columns[5] == "1" ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
                material.SetOverrideTag("RenderType", columns[5] == "1" ? "TransparentCutout" : "Opaque");
                EditorUtility.SetDirty(material);
                result.Add(columns[0], material);
            }
            return result;
        }

        private static void SetMap(Material material, string property, string path, bool normal, string keyword = null)
        {
            Texture2D texture = null;
            if (path.Length > 0)
            {
                string assetPath = Root + "/" + path;
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter
                    ?? throw new IOException("Unity no importó el mapa PBR " + path);
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool srgb = property == "_BaseMap";
                if (importer.textureType != type || importer.sRGBTexture != srgb || (normal && importer.convertToNormalmap))
                {
                    importer.textureType = type;
                    importer.sRGBTexture = srgb;
                    importer.convertToNormalmap = false;
                    importer.SaveAndReimport();
                }
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            }
            material.SetTexture(property, texture);
            if (keyword == null) return;
            if (texture != null) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        private static void ApplyMaterials(GameObject character, Dictionary<string, Material> palette)
        {
            foreach (var renderer in character.GetComponentsInChildren<Renderer>(true))
            {
                // Estas superficies transparentes dependen de los shaders propios de Reallusion.
                if (renderer.name == "CC_Base_EyeOcclusion" || renderer.name == "CC_Base_TearLine")
                {
                    renderer.enabled = false;
                    continue;
                }
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var source = slots[i];
                    if (source == null) continue;
                    if (source.name.StartsWith("Std_Cornea", StringComparison.Ordinal)
                        && palette.TryGetValue(source.name.Replace("Std_Cornea", "Std_Eye"), out var eye)) slots[i] = eye;
                    else if (palette.TryGetValue(source.name, out var material)) slots[i] = material;
                }
                renderer.sharedMaterials = slots;
            }
        }

        private static Material GetMaterial(Shader shader, string name, Color color)
        {
            string path = Root + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            return material;
        }

    }
}
