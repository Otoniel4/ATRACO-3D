using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Alarma.Core.Editor;
using Alarma.AI.CityLife;
using Alarma.AI.CityLife.Editor;
using Alarma.AI.Street;

namespace Alarma.City.Editor
{
    // Los cuatro esqueletos sin malla reproducen las acciones propias del juego.
    internal static class City25Characters
    {
        private const string Drivers = "Assets/Party/Art/Characters/PlayerAnimationDrivers";
        private static readonly string[] Roles = CityHeistCast.DriverIds.ToArray();
        internal static IEnumerable<string> Inputs => Roles.Select(id => Drivers + "/" + id + ".fbx");

        public static GameObject[] Prepare(string folder)
        {
            var manifest = new CharacterManifest { characters = Roles.Select(id => new CharacterEntry { id = id, rig = id + "_Rig" }).ToArray() };
            Directory.CreateDirectory(folder + "/Art/Characters");
            foreach (string id in Roles) File.Copy(Drivers + "/" + id + ".fbx", Model(folder, id), true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            CityLifeImport.ConfigureCharacters(folder, manifest);
            return Roles.Select(id => CreateDriver(folder, id)).ToArray();
        }

        private static string Model(string folder, string id) => folder + "/Art/Characters/" + id + ".fbx";

        private static GameObject CreateDriver(string folder, string id)
        {
            string path = Model(folder, id);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path)
                ?? throw new InvalidDataException("No se importó el esqueleto de " + id);
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                var animator = actor.GetComponentInChildren<Animator>(true);
                if (!animator || !animator.avatar || !animator.avatar.isValid || actor.GetComponentInChildren<Renderer>(true))
                    throw new InvalidDataException("El esqueleto de " + id + " debe tener un Avatar Generic y ninguna malla.");
                animator.runtimeAnimatorController = CityLifeAnimatorFactory.Create(folder + "/Controllers/" + id + ".controller", path,
                    LocomotionClips.For(animator, folder + "/Controllers/Locomocion/" + id));
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                return PrefabUtility.SaveAsPrefabAsset(actor, folder + "/Prefabs/" + id + "_Animaciones.prefab")
                    ?? throw new IOException("No se pudo guardar el esqueleto de " + id);
            }
            finally { UnityEngine.Object.DestroyImmediate(actor); }
        }

        // Un mismo cuerpo pasea y visita comercios con su rutina interior.
        internal static SidewalkWalker Walker(string folder, string id, PedestrianActor actor)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(actor.gameObject);
            root.name = "Peaton_" + id;
            try
            {
                var animator = root.GetComponentInChildren<Animator>();
                animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                root.GetComponent<CapsuleCollider>().radius = .25f;
                root.AddComponent<Rigidbody>().isKinematic = true; // se mueve por código sin que la física lo empuje
                root.AddComponent<SidewalkWalker>().Configure(animator);
                return PrefabUtility.SaveAsPrefabAsset(root, folder + "/Prefabs/Peaton_" + id + ".prefab").GetComponent<SidewalkWalker>();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
