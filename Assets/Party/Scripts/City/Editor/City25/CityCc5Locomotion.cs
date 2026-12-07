using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Alarma.City.Playtest;
using PoseClip = Alarma.City.Playtest.ReviewCc5NativeMotion.PoseClip;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal static class CityCc5Locomotion
    {
        private const string MotionPath = CivilRiceReviewBuilder.Root + "/Civil_CC5_Poses.json";
        private const string SprintPosePath = CivilRiceReviewBuilder.Root + "/Civil_CC5_Mixamo_Poses.json";
        private const string SpeedParameter = "Speed";
        internal const float WalkSpeed = 1.3f;
        internal const float SprintSpeed = 4.45f;
        private const float SprintClipSpeed = 3.5f;
        private const float WalkPlayback = 1.4f;

        public static AnimatorController Prepare(GameObject actor, GameObject model, AnimationClip sprint, string controllerPath)
        {
            var walk = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(model)).OfType<AnimationClip>()
                .SingleOrDefault(clip => clip.name == CivilRiceReviewBuilder.CityWalkClipName && clip.humanMotion)
                ?? throw new InvalidOperationException("Unity no importó la marcha original del CC5.");
            var sprintSource = LoadSprintPoses(sprint);
            var (rest, authoredSprint, paths, hip, bindPositions) = PrepareNativeClips(actor, sprintSource);
            float walkPhase = CityCc5Mixamo.MeasureWalkPhase(actor, walk);
            float runPlayback = SprintSpeed * sprint.length / sprintSource.strideDistance;
            var nativeMotion = actor.AddComponent<ReviewCc5NativeMotion>();
            nativeMotion.ConfigureRest(rest, paths, hip, WalkSpeed, sprint);
            nativeMotion.ConfigureAuthoredSprint(authoredSprint, SprintClipSpeed, bindPositions);
            nativeMotion.ConfigureSprintSupport(SprintSpeed, sprintSource.sprintPhase, sprintSource.leftContact, sprintSource.rightContact);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            if (!controller.parameters.Any(parameter => parameter.name == SpeedParameter))
                controller.AddParameter(SpeedParameter, AnimatorControllerParameterType.Float);
            if (!controller.parameters.Any(parameter => parameter.name == ReviewCc5NativeMotion.PlaybackParameter))
                controller.AddParameter(ReviewCc5NativeMotion.PlaybackParameter, AnimatorControllerParameterType.Float);

            var machine = controller.layers[0].stateMachine;
            var state = machine.states.Select(child => child.state).FirstOrDefault(item => item.name == "Locomoción")
                ?? machine.AddState("Locomoción");
            var tree = state.motion as BlendTree;
            if (tree == null)
            {
                tree = new BlendTree { name = "Marcha CC5 y carrera Mixamo" };
                AssetDatabase.AddObjectToAsset(tree, controller);
            }
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = SpeedParameter;
            tree.useAutomaticThresholds = false;
            tree.children = new[]
            {
                new ChildMotion { motion = walk, threshold = WalkSpeed, timeScale = WalkPlayback, cycleOffset = walkPhase },
                new ChildMotion { motion = sprint, threshold = SprintClipSpeed, timeScale = runPlayback, cycleOffset = sprintSource.sprintPhase }
            };
            state.motion = tree;
            state.iKOnFeet = false;
            state.speed = 1f;
            state.speedParameter = ReviewCc5NativeMotion.PlaybackParameter;
            state.speedParameterActive = true;
            machine.defaultState = state;
            EditorUtility.SetDirty(tree);
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(controller);
            Debug.Log($"[Civil CC5 mapa] Carrera original de Mixamo horneada al CC5, {sprintSource.sprint.frameCount} muestras, "
                + $"ciclo de {sprint.length:F2} s, {sprintSource.strideDistance:F2} m por ciclo y ritmo x{runPlayback:F3} a {SprintSpeed:F2} m/s. "
                + $"FBX SHA-256 {sprintSource.sourceSha256}.", actor);
            return controller;
        }

        [Serializable]
        private sealed class PoseDocument
        {
            public int version = 0;
            public string[] bones = Array.Empty<string>();
            public Vector3[] bindPositions = Array.Empty<Vector3>();
            public PoseSamples rest = null;
            public PoseSamples sprint = null;
            public string sourceSha256 = string.Empty;
            public float strideDistance = 0f;
            public Vector2 leftContact = default;
            public Vector2 rightContact = default;
            public float sprintPhase = 0f;
        }

        [Serializable]
        private sealed class PoseSamples
        {
            public int frameCount = 0;
            public float duration = 0f;
            public Quaternion[] rotations = Array.Empty<Quaternion>();
            public Vector3[] hipOffsets = Array.Empty<Vector3>();

            public bool IsComplete(int boneCount) => duration > 0f && frameCount > 1
                && rotations.Length == frameCount * boneCount && hipOffsets.Length == frameCount;
        }

        private static PoseDocument LoadSprintPoses(AnimationClip sprint)
        {
            const string rebuild = "Vuelve a generar Civil_CC5_Mixamo_Poses.json desde Carrera_Mixamo.fbx con el script de Blender.";
            if (!File.Exists(SprintPosePath))
                throw new FileNotFoundException(rebuild, SprintPosePath);
            var source = JsonUtility.FromJson<PoseDocument>(File.ReadAllText(SprintPosePath));
            if (source == null || source.version != 1 || source.bones.Length == 0
                || source.bones.Length != source.bindPositions.Length
                || source.sprint == null || !source.sprint.IsComplete(source.bones.Length)
                || Mathf.Abs(sprint.length - source.sprint.duration) > .01f
                || !(source.strideDistance > .1f && source.strideDistance < 10f)
                || !ValidContact(source.leftContact) || !ValidContact(source.rightContact)
                || !(source.sprintPhase >= 0f && source.sprintPhase < 1f))
                throw new InvalidOperationException("Las muestras de la carrera original no son válidas. " + rebuild);
            string hash;
            using (var file = File.OpenRead(AssetDatabase.GetAssetPath(sprint)))
            using (var sha = SHA256.Create())
                hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", string.Empty);
            if (!hash.Equals(source.sourceSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La carrera horneada corresponde a otro FBX de Mixamo. " + rebuild);
            return source;
        }

        private static bool ValidContact(Vector2 contact)
            => contact.x >= 0f && contact.x < 1f && contact.y > 0f && contact.y < .5f;

        private static PoseDocument LoadRestPoses()
        {
            if (!File.Exists(MotionPath))
                throw new FileNotFoundException("Faltan las poses generadas del CC5.", MotionPath);
            var source = JsonUtility.FromJson<PoseDocument>(File.ReadAllText(MotionPath));
            if (source == null || (source.version != 1 && source.version != 2)
                || source.bones.Length != source.bindPositions.Length
                || source.rest == null || !source.rest.IsComplete(source.bones.Length))
                throw new InvalidOperationException("La tabla de reposo del CC5 está incompleta.");
            return source;
        }

        private static (PoseClip rest, PoseClip sprint, string[] paths, int hip, Vector3[] bindPositions)
            PrepareNativeClips(GameObject actor, PoseDocument sprint)
        {
            var source = LoadRestPoses();
            var sourceIndex = source.bones.Select((name, i) => (name, i)).ToDictionary(entry => entry.name, entry => entry.i);
            var sprintIndex = sprint.bones.Select((name, i) => (name, i)).ToDictionary(entry => entry.name, entry => entry.i);
            var mapped = CivilRiceReviewBuilder.GetHumanoidMap().Select(bone => bone.boneName).ToHashSet();
            mapped.Add("CC_Base_BoneRoot");
            mapped.Add("CC_Base_Pelvis");
            var pathsAndBones = actor.GetComponentsInChildren<Transform>(true)
                .Where(bone => sourceIndex.ContainsKey(bone.name) && (mapped.Contains(bone.name) || bone.name.Contains("Twist")))
                .Select(bone => (bone, path: AnimationUtility.CalculateTransformPath(bone, actor.transform)))
                .OrderBy(entry => entry.path.Count(c => c == '/')).ToArray();
            var bones = pathsAndBones.Select(entry => entry.bone).ToArray();
            if (mapped.Any(name => !bones.Any(bone => bone.name == name) || !sprintIndex.ContainsKey(name)))
                throw new InvalidOperationException("El personaje y las poses no comparten todos los huesos CC5.");
            var paths = pathsAndBones.Select(entry => entry.path).ToArray();
            var restIndices = bones.Select(bone => sourceIndex[bone.name]).ToArray();
            var sprintIndices = bones.Select(bone => sprintIndex.TryGetValue(bone.name, out int index) ? index : -1).ToArray();
            int hip = Array.FindIndex(bones, bone => bone.name == "CC_Base_Hip");
            var saved = bones.Select(bone => (position: bone.localPosition, rotation: bone.localRotation)).ToArray();
            try
            {
                // Usa la misma referencia T que el Avatar de la malla, con su jerarquía real.
                var calibration = actor.GetComponent<Animator>().avatar.humanDescription.skeleton.ToDictionary(bone => bone.name);
                for (int i = 0; i < bones.Length; i++)
                {
                    if (!calibration.TryGetValue(bones[i].name, out var neutral))
                        throw new InvalidOperationException("Falta el hueso " + bones[i].name + " en el enlace del CC5.");
                    bones[i].SetLocalPositionAndRotation(neutral.position, neutral.rotation);
                }
                ValidateBind(source, restIndices);
                ValidateBind(sprint, sprintIndices);
                Vector3 hipReference = actor.transform.InverseTransformPoint(bones[hip].position);
                Quaternion world = actor.transform.rotation;
                Quaternion intoActor = Quaternion.Inverse(world);
                var reference = bones.Select(bone => intoActor * bone.rotation).ToArray();
                var localReference = bones.Select(bone => bone.localRotation).ToArray();
                var bindPositions = bones.Select(bone => bone.localPosition).ToArray();

                void ValidateBind(PoseDocument document, int[] indices)
                {
                    for (int i = 0; i < bones.Length; i++)
                    {
                        if (indices[i] < 0) continue;
                        Vector3 expected = document.bindPositions[indices[i]];
                        float difference = Vector3.Distance(actor.transform.InverseTransformPoint(bones[i].position), expected);
                        if (!(difference <= .025f))
                            throw new InvalidOperationException($"La pose de enlace difiere en {bones[i].name} por {difference * 100f:F1} cm.");
                    }
                }

                PoseClip Bake(PoseDocument document, PoseSamples clip, int[] indices)
                {
                    var rotations = new Quaternion[clip.frameCount * bones.Length];
                    var hips = new Vector3[clip.frameCount];
                    for (int frame = 0; frame < clip.frameCount; frame++)
                    {
                        int offset = frame * document.bones.Length;
                        for (int i = 0; i < bones.Length; i++)
                        {
                            if (indices[i] < 0)
                                bones[i].localRotation = localReference[i];
                            else
                                bones[i].rotation = world * clip.rotations[offset + indices[i]] * reference[i];
                        }
                        bones[hip].position = actor.transform.TransformPoint(hipReference + clip.hipOffsets[frame]);
                        for (int i = 0; i < bones.Length; i++)
                            rotations[frame * bones.Length + i] = bones[i].localRotation;
                        hips[frame] = bones[hip].localPosition;
                    }
                    return new PoseClip(clip.duration, rotations, hips);
                }

                var rest = Bake(source, source.rest, restIndices);
                ValidateRest(actor, bones, hip, rest);
                var authoredSprint = Bake(sprint, sprint.sprint, sprintIndices);
                for (int sample = 0; sample < sprint.sprint.frameCount; sample++)
                {
                    authoredSprint.Apply(bones, hip, sample / (float)(sprint.sprint.frameCount - 1), 1f);
                    int offset = sample * sprint.bones.Length;
                    for (int i = 0; i < bones.Length; i++)
                    {
                        if (sprintIndices[i] < 0) continue;
                        Quaternion expected = world * sprint.sprint.rotations[offset + sprintIndices[i]] * reference[i];
                        if (!(Quaternion.Angle(bones[i].rotation, expected) <= 1f))
                            throw new InvalidOperationException($"La pose Mixamo {sample + 1} difiere en {bones[i].name} al aplicarla al CC5.");
                    }
                    Vector3 expectedHip = actor.transform.TransformPoint(hipReference + sprint.sprint.hipOffsets[sample]);
                    if (!(Vector3.Distance(bones[hip].position, expectedHip) < .001f))
                        throw new InvalidOperationException($"La altura o el avance de la cadera difiere en la pose Mixamo {sample + 1}.");
                }
                return (rest, authoredSprint, paths, hip, bindPositions);
            }
            finally
            {
                for (int i = 0; i < bones.Length; i++)
                    bones[i].SetLocalPositionAndRotation(saved[i].position, saved[i].rotation);
            }
        }

        private static void ValidateRest(GameObject actor, Transform[] bones, int hip, PoseClip rest)
        {
            var index = bones.ToDictionary(bone => bone.name);
            for (int frame = 0; frame < 24; frame++)
            {
                rest.Apply(bones, hip, frame / 24f, 1f);
                foreach (char side in "LR")
                    CheckArm(frame, side);
            }

            void CheckArm(int frame, char side)
            {
                string prefix = "CC_Base_" + side + "_";
                Vector3 shoulder = index[prefix + "Upperarm"].position;
                Vector3 hand = index[prefix + "Hand"].position;
                Vector3 forearm = index[prefix + "Forearm"].position;
                float wrist = Vector3.Dot(shoulder - hand, actor.transform.up);
                float elbow = Vector3.Dot(shoulder - forearm, actor.transform.up);
                if (wrist < .46f || elbow < .21f)
                    throw new InvalidOperationException($"Reposo del CC5, muestra {frame + 1}, brazo {side}. "
                        + $"Muñeca {wrist * 100f:F1} cm y codo {elbow * 100f:F1} cm por debajo del hombro.");
                float angle = Vector3.Angle(hand - forearm, index[prefix + "Mid1"].position - hand);
                if (angle > 18f)
                    throw new InvalidOperationException($"Muñeca CC5 en reposo, muestra {frame + 1}, lado {side}: flexión de {angle:F1}°.");
            }
        }
    }
}
