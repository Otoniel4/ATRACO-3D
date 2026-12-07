using System;
using System.IO;
using System.Linq;
using Alarma.City.Playtest;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Apariencia alternativa de F1.
    internal static class CityCc5Playtest
    {
        internal static readonly string[] Inputs =
        {
            CivilRiceReviewBuilder.Root + "/Civil_Cazadora.fbx", CivilRiceReviewBuilder.Root + "/Pbr.tsv",
            CivilRiceReviewBuilder.Root + "/Civil_CC5_Prendas.json", CivilRiceReviewBuilder.Root + "/Civil_CC5_Poses.json",
            CivilRiceReviewBuilder.Root + "/Civil_CC5_Mixamo_Poses.json", CityCc5Mixamo.SprintPath
        };
        internal static void Install(ReviewCharacterView player, string output)
        {
            if (!Inputs.All(File.Exists)) return;
            GameObject appearance;
            try
            {
                var sprint = CityCc5Mixamo.ImportSprint();
                appearance = CreateAppearance(CivilRiceReviewBuilder.ImportCivil(), sprint, output);
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException
                || error is InvalidOperationException || error is UnityException)
            {
                Debug.LogWarning("[Civil CC5 mapa] Se usará el personaje base de F1. " + error.Message);
                return;
            }
            player.UsePrimaryAppearance(appearance, CityCc5Locomotion.WalkSpeed, CityCc5Locomotion.SprintSpeed);
        }

        private static GameObject CreateAppearance(GameObject model, AnimationClip sprint, string output)
        {
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                var animator = actor.GetComponent<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.isHuman
                    || animator.GetBoneTransform(HumanBodyBones.RightThumbDistal) == null
                    || animator.GetBoneTransform(HumanBodyBones.LeftThumbDistal) == null)
                    throw new InvalidOperationException("El civil CC5 necesita un Avatar Humanoid con las dos manos mapeadas.");
                animator.runtimeAnimatorController = CityCc5Locomotion.Prepare(actor, model, sprint,
                    output + "/Controllers/Civil_CC5_Mixamo.controller");
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                CityCc5Clothes.Apply(actor, animator);
                CivilRiceReviewBuilder.ApplyCivilMaterials(actor);
                actor.AddComponent<ReviewCivilExpression>().UseNeutralJaw(animator.GetBoneTransform(HumanBodyBones.Jaw));
                return PrefabUtility.SaveAsPrefabAsset(actor, output + "/Prefabs/Civil_CC5_Jugador.prefab")
                    ?? throw new IOException("No se pudo guardar el aspecto del civil CC5.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(actor);
            }
        }
    }
}
