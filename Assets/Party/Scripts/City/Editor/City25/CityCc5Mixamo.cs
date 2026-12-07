using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Alarma.City.Editor
{
    internal static class CityCc5Mixamo
    {
        internal const string SprintPath = CivilRiceReviewBuilder.Root + "/Carrera_Mixamo.fbx";
        private const string SprintName = "Carrera Mixamo CC5";
        private const int Samples = 48;

        internal static AnimationClip ImportSprint()
        {
            if (!File.Exists(SprintPath))
                throw new FileNotFoundException("Descarga Running de Mixamo con In Place y Without Skin. Guarda el FBX en " + SprintPath);

            if (AssetImporter.GetAtPath(SprintPath) == null)
                AssetDatabase.ImportAsset(SprintPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(SprintPath) is not ModelImporter importer)
                throw new InvalidOperationException("Unity no pudo leer el FBX de carrera de Mixamo.");

            if (importer.animationType != ModelImporterAnimationType.Human
                || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || !importer.importAnimation
                || importer.animationCompression != ModelImporterAnimationCompression.Off)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.SaveAndReimport();
            }

            var take = importer.defaultClipAnimations.SingleOrDefault(clip => clip.lastFrame - clip.firstFrame >= 10f)
                ?? throw new InvalidOperationException("El FBX de Mixamo debe contener una toma completa de carrera.");
            var clips = importer.clipAnimations;
            if (clips.Length != 1 || clips[0].name != SprintName || clips[0].takeName != take.takeName
                || clips[0].firstFrame != take.firstFrame || clips[0].lastFrame != take.lastFrame
                || !clips[0].loopTime || clips[0].loopPose || clips[0].lockRootPositionXZ
                || !clips[0].lockRootHeightY || !clips[0].lockRootRotation)
            {
                take.name = SprintName;
                take.loopTime = true;
                take.loopPose = false;
                // Extrae el avance de la pose. El CharacterController mueve al jugador.
                take.lockRootPositionXZ = false;
                take.lockRootHeightY = true;
                take.lockRootRotation = true;
                importer.clipAnimations = new[] { take };
                importer.SaveAndReimport();
            }

            var assets = AssetDatabase.LoadAllAssetsAtPath(SprintPath);
            if (!assets.OfType<Avatar>().Any(avatar => avatar.isValid && avatar.isHuman))
                throw new InvalidOperationException("Unity no pudo mapear el esqueleto de Mixamo como Humanoid. Revisa el formato FBX for Unity.");
            return assets.OfType<AnimationClip>().SingleOrDefault(clip => clip.name == SprintName && clip.humanMotion && clip.isLooping)
                ?? throw new InvalidOperationException("Unity no importó Carrera Mixamo CC5 como un bucle Humanoid.");
        }

        internal static float MeasureWalkPhase(GameObject actor, AnimationClip walk)
        {
            var probe = UnityEngine.Object.Instantiate(actor);
            var graph = PlayableGraph.Create("Medir apoyo de la marcha CC5");
            var points = new Vector3[Samples];
            try
            {
                var animator = probe.GetComponent<Animator>();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var motion = AnimationClipPlayable.Create(graph, walk);
                motion.SetApplyFootIK(false);
                motion.SetSpeed(0);
                AnimationPlayableOutput.Create(graph, "CC5", animator).SetSourcePlayable(motion);
                graph.Play();
                for (int i = 0; i < Samples; i++)
                {
                    motion.SetTime(walk.length * i / Samples);
                    graph.Evaluate(0f);
                    points[i] = probe.transform.InverseTransformPoint(leftFoot.position);
                }
            }
            finally
            {
                graph.Destroy();
                UnityEngine.Object.DestroyImmediate(probe);
            }

            float travel = points.Max(point => point.z) - points.Min(point => point.z);
            if (travel < .15f)
                throw new InvalidOperationException("La marcha original apenas mueve el pie al aplicarla al CC5.");

            // Pie izquierdo adelantado, cerca del suelo y empezando a retroceder.
            float minimumHeight = points.Min(point => point.y);
            int best = 0;
            float front = float.NegativeInfinity;
            for (int i = 0; i < Samples; i++)
            {
                Vector3 point = points[i], next = points[(i + 1) % Samples];
                if (point.y > minimumHeight + .07f || next.z >= point.z || point.z <= front) continue;
                best = i;
                front = point.z;
            }
            return best / (float)Samples;
        }
    }
}
