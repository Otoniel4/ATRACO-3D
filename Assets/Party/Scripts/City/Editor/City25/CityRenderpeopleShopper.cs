using System;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.AI.Editor;
using Alarma.AI.Street;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

namespace Alarma.City.Editor
{
    internal static class CityRenderpeopleShopper
    {
        internal static (SidewalkWalker[] street, PedestrianActor[] buyers) Prepare(GameObject[] models, string[] ids, string output)
        {
            if (models.Length != ids.Length || ids.Distinct().Count() != ids.Length)
                throw new InvalidOperationException("Faltan modelos o se repiten los identificadores de civiles.");
            var controller = AnimatorController.CreateAnimatorControllerAtPath(output + "/Controllers/CivilesHumanoid.controller");
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("WalkRate", AnimatorControllerParameterType.Float);
            foreach (string flag in new[] { "Browse", "Pay", "Carry" })
                controller.AddParameter(flag, AnimatorControllerParameterType.Bool);
            var graph = controller.layers[0].stateMachine;
            graph.defaultState = graph.AddState("Locomotion");
            graph.defaultState.writeDefaultValues = false;

            var buyers = models.Select((model, index) => Create(model, ids[index], controller, output)).ToArray();
            NpcReactionAssets.PrepareNative(output, buyers.Select((actor, index) => (actor.gameObject, models[index])));
            var street = buyers.Select((actor, index) => City25Characters.Walker(output, ids[index], actor)).ToArray();
            foreach (var walker in street) ValidateStanding(walker.gameObject);
            Debug.Log($"[Civiles Humanoid] {buyers.Length} variantes con marcha nativa y validación de suelo.");
            return (street, buyers);
        }

        private static void ValidateStanding(GameObject prefab)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                var avatar = instance.GetComponentsInChildren<Animator>(true).Single();
                if (avatar.enabled)
                    throw new InvalidOperationException($"{prefab.name}: el Animator está activo y puede sobrescribir la marcha.");
                var skin = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                float sole = CityRenderpeoplePilot.RenderBounds(skin, instance.transform).min.y;
                if (!float.IsFinite(sole) || Mathf.Abs(sole) > .025f)
                    throw new InvalidOperationException($"{prefab.name}: la malla queda a {sole:F3} m del suelo en reposo.");
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }

        private static PedestrianActor Create(GameObject model, string id, RuntimeAnimatorController controller, string output)
        {
            var root = new GameObject(id) { layer = 29 };
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                var avatar = visual.GetComponentsInChildren<Animator>(true).Single();
                var skin = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                if (!avatar.isHuman || !avatar.avatar || !avatar.avatar.isValid ||
                    skin.bones.Any(bone => !bone || !bone.IsChildOf(avatar.transform)))
                    throw new InvalidOperationException($"{id}: la malla debe estar vinculada al Avatar de su propio FBX.");
                avatar.runtimeAnimatorController = controller;
                avatar.applyRootMotion = false;
                avatar.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                var actor = root.AddComponent<PedestrianActor>();
                root.GetComponent<NavMeshAgent>().enabled = false;
                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.height = 1.7f;
                capsule.radius = .23f;
                capsule.center = new Vector3(0f, .85f, 0f);

                var hand = avatar.GetBoneTransform(HumanBodyBones.RightHand);
                var middle = avatar.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                var index = avatar.GetBoneTransform(HumanBodyBones.RightIndexProximal);
                var little = avatar.GetBoneTransform(HumanBodyBones.RightLittleProximal);
                if (!hand || !middle || !index || !little)
                    throw new InvalidOperationException($"{id}: faltan huesos de la palma derecha.");
                var grip = new GameObject("Grip_R6_Humanoid").transform;
                var palm = RigBones.PalmPose(hand);
                grip.SetParent(hand, false);
                grip.SetPositionAndRotation(palm.position, palm.rotation);
                actor.ConfigureGrip(grip);
                var walk = visual.GetComponent<CivilianLocomotion>()
                    ?? throw new InvalidOperationException($"{id}: falta la marcha del Avatar importado.");
                root.GetComponent<PedestrianPresentation>().Configure(avatar, null, walk);
                foreach (var part in visual.GetComponentsInChildren<Transform>(true))
                {
                    part.gameObject.layer = root.layer;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(part.gameObject);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(avatar);
                string path = output + "/Prefabs/" + id + ".prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path)
                    ?? throw new InvalidOperationException("No se guardó el civil " + id);
                if (AssetDatabase.GetDependencies(path, true).Any(asset => asset.StartsWith(output + "/Art/Characters/", StringComparison.Ordinal)
                    || asset.StartsWith(City25Paths.Cast + "/", StringComparison.Ordinal)))
                    throw new InvalidOperationException($"{id}: el prefab nativo todavía referencia el elenco anterior.");
                return prefab.GetComponent<PedestrianActor>();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
