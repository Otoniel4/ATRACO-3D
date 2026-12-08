using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Alarma.AI.CityLife;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Alarma.City.Editor
{
    internal static class CityHeistCast
    {
        private const string Root = "Assets/Party/Art/Characters/Rocketbox";
        private static readonly (string driver, string model, bool opacity)[] Roles =
        {
            ("Player01_Thief", "Male_Adult_04", true),
            ("Player02_Hacker", "Male_Adult_12", false),
            ("Player03_Distractor", "Female_Adult_09", true),
            ("Player04_Muscle", "Male_Adult_11", false)
        };

        internal const float WalkSpeed = 1.30f;
        internal const float SprintSpeed = 4.45f;

        internal static IEnumerable<string> DriverIds => Roles.Select(role => role.driver);

        internal static IEnumerable<string> Inputs => Roles.SelectMany(role => new[]
        {
            ModelPath(role.model), TexturePath(role.model, "body_color"), TexturePath(role.model, "head_color"),
            TexturePath(role.model, "body_normal"), TexturePath(role.model, "head_normal")
        }.Concat(role.opacity ? new[] { TexturePath(role.model, "opacity_color") } : Array.Empty<string>()));

        internal static GameObject[] Prepare(string output)
        {
            var walk = new CityCivilianWalk(CityRenderpeoplePilot.WalkTrack);
            return Roles.Select(role => PrepareBody(role.model, role.model + "_Protagonista", output, walk, true)).ToArray();
        }

        // Cuerpo Rocketbox listo para animar: el jugador calibra su marcha; los civiles de respaldo usan la nativa.
        internal static GameObject PrepareBody(string id, string name, string output, CityCivilianWalk walk, bool player)
        {
            string path = ModelPath(id);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter
                ?? throw new InvalidDataException("Unity no importó " + path);
            var mapping = HumanoidMap();
            var description = importer.humanDescription;
            if (importer.animationType != ModelImporterAnimationType.Human || importer.importAnimation
                || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                || !description.human.Select(bone => (bone.humanName, bone.boneName)).ToHashSet()
                    .SetEquals(mapping.Select(bone => (bone.humanName, bone.boneName))))
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = false;
                description.human = mapping;
                importer.humanDescription = description;
                importer.SaveAndReimport();
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path)
                ?? throw new InvalidDataException("Unity no cargó " + path);
            var visual = new GameObject(name);
            try
            {
                var body = (GameObject)PrefabUtility.InstantiatePrefab(model, visual.transform);
                var animator = body.GetComponent<Animator>();
                if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid)
                    throw new InvalidDataException(id + " necesita un Avatar Humanoid válido.");
                var skin = body.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                if (!skin.sharedMesh || skin.sharedMesh.bindposeCount != skin.bones.Length || skin.bones.Any(bone => !bone))
                    throw new InvalidDataException(id + " tiene referencias incompletas en la malla animada.");

                walk.Bind(visual, animator, skin, $"{output}/Controllers/{(player ? id : name)}_Locomocion.asset", calibratePlayerWalk: player);
                visual.AddComponent<HumanoidFace>().Configure(animator, skin);
                float floor = CityRenderpeoplePilot.RenderBounds(skin, visual.transform).min.y;
                body.transform.localPosition -= Vector3.up * floor;
                animator.applyRootMotion = false;
                animator.enabled = false;
                skin.updateWhenOffscreen = true;
                skin.sharedMaterials = skin.sharedMaterials.Select(material => CreateMaterial(id, material.name, output)).ToArray();
                foreach (var bone in body.GetComponentsInChildren<Transform>(true))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(bone);
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                return PrefabUtility.SaveAsPrefabAsset(visual, $"{output}/Prefabs/{visual.name}.prefab")
                    ?? throw new IOException("No se pudo guardar el cuerpo " + name);
            }
            finally { UnityEngine.Object.DestroyImmediate(visual); }
        }

        private static Material CreateMaterial(string id, string sourceName, string output)
        {
            string part = sourceName.Split('_').Last().ToLowerInvariant();
            if (part is not ("body" or "head" or "opacity"))
                throw new InvalidDataException($"{id}: material desconocido {sourceName}.");
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? throw new InvalidOperationException("Falta el shader Universal Render Pipeline/Lit.");
            string name = id + "_" + part;
            string assetPath = $"{output}/Materials/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing) return existing;
            var material = new Material(shader) { name = name };
            material.SetTexture("_BaseMap", CityRenderpeoplePilot.LoadTexture(TexturePath(id, part + "_color"), false));
            material.SetFloat("_Smoothness", .23f);
            if (part == "opacity")
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", .35f);
                material.SetFloat("_Cull", 0f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                material.SetTexture("_BumpMap", CityRenderpeoplePilot.LoadTexture(TexturePath(id, part + "_normal"), true));
                material.EnableKeyword("_NORMALMAP");
            }
            AssetDatabase.CreateAsset(material, assetPath);
            return material;
        }

        private static HumanBone[] HumanoidMap()
        {
            var bones = new List<HumanBone>();
            void Add(string human, string name) => bones.Add(new HumanBone
            {
                humanName = human, boneName = "Bip01 " + name, limit = new HumanLimit { useDefaultValues = true }
            });
            Add("Hips", "Pelvis");
            Add("Spine", "Spine");
            Add("Chest", "Spine1");
            Add("UpperChest", "Spine2");
            Add("Neck", "Neck");
            Add("Head", "Head");
            Add("LeftEye", "LEye");
            Add("RightEye", "REye");
            string[] fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
            string[] joints = { "Proximal", "Intermediate", "Distal" };
            foreach (string side in new[] { "Left", "Right" })
            {
                string prefix = side[0] + " ";
                Add(side + "Shoulder", prefix + "Clavicle");
                Add(side + "UpperArm", prefix + "UpperArm");
                Add(side + "LowerArm", prefix + "Forearm");
                Add(side + "Hand", prefix + "Hand");
                Add(side + "UpperLeg", prefix + "Thigh");
                Add(side + "LowerLeg", prefix + "Calf");
                Add(side + "Foot", prefix + "Foot");
                Add(side + "Toes", prefix + "Toe0");
                for (int finger = 0; finger < fingers.Length; finger++)
                    for (int joint = 0; joint < joints.Length; joint++)
                        Add($"{side} {fingers[finger]} {joints[joint]}", $"{prefix}Finger{finger}" + (joint == 0 ? "" : joint.ToString()));
            }
            return bones.ToArray();
        }

        private static string ModelPath(string id) => $"{Root}/{id}/{id}.fbx";
        private static string TexturePath(string id, string map) => $"{Root}/{id}/{map}.png";
    }
}
