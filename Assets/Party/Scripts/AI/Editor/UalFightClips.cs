using System;
using System.Collections.Generic;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.AI.Reactions;
using UnityEditor;
using UnityEngine;

namespace Alarma.AI.Editor
{
    // Clips de pelea para los civiles: de Mixamo si están descargados (MixamoClip) o, si no, de la Universal Animation
    // Library (Quaternius, CC0): el FBX sin mallas que exporta
    // export_ual_fight.py se importa como Humanoid y cada clip se muestrea sobre el cuerpo del civil (retargeting
    // Humanoid de Unity) para guardarlo como pose de reacción: recibir un golpe, guardia y golpes de puño.
    internal static class UalFightClips
    {
        private const string Path = "Assets/Party/Art/Characters/Animations/Alarma_Pelea_UAL.fbx";
        private const int Samples = 25;
        // Máximo perfil del torso respecto del rival: los clips de boxeo ponen los hombros hasta 76° de lado.
        private const float MaxBlade = 25f;
        // Pose → clip de la biblioteca, tramo usado (0 a 1) y cuánto dura en el juego (segundos).
        private static readonly Dictionary<ReactionPose, (string clip, float from, float to, float seconds)> Poses = new()
        {
            [ReactionPose.Golpeado] = ("Hit_Chest", 0f, 1f, .45f),
            [ReactionPose.GolpeadoCabeza] = ("Hit_Head", 0f, 1f, .5f),
            [ReactionPose.Guardia] = ("Punch_Jab", 0f, .02f, 1f),
            [ReactionPose.PunoJab] = ("Punch_Jab", 0f, 1f, .55f),
            [ReactionPose.PunoCross] = ("Punch_Cross", 0f, 1f, .7f),
        };

        // Clips de Mixamo (fuera de Git, Generated/CC5Review/Mixamo): si están, reemplazan a los de la biblioteca.
        // Tramo elegido para que el puño llegue al 45 % del golpe, como espera NpcReactions (medido en Blender:
        // el jab conecta a la mitad del clip y el cross a un tercio). La guardia se repite entera.
        private const string MixamoFolder = "Assets/Party/Generated/CC5Review/Mixamo/";
        private static readonly Dictionary<ReactionPose, (string file, float from, float to, float seconds)> Mixamo = new()
        {
            [ReactionPose.Golpeado] = ("Pelea_GolpeCuerpo", 0f, .6f, .5f),
            [ReactionPose.GolpeadoCabeza] = ("Pelea_GolpeCabeza", 0f, .8f, .5f),
            [ReactionPose.Guardia] = ("Pelea_Guardia", 0f, 1f, 3.6f),
            [ReactionPose.PunoJab] = ("Pelea_Jab", 0f, 1f, .55f),
            [ReactionPose.PunoCross] = ("Pelea_Cross", 0f, .71f, .7f),
        };

        internal static bool Handles(ReactionPose pose) => Poses.ContainsKey(pose);

        // Muestrea la pose sobre «avatar» y la deja como clip del civil; null si falta el FBX (queda sin esa pose).
        internal static CivilianLocomotion.Clip Bake(ReactionPose pose, Animator avatar, CivilianLocomotion motion)
        {
            var (from, to, seconds) = (0f, 1f, 1f);
            var clip = MixamoClip(pose, ref from, ref to, ref seconds);
            float unusedFrom = 0f, unusedTo = 1f, unusedSeconds = 1f;
            var aim = MixamoClip(ReactionPose.PunoJab, ref unusedFrom, ref unusedTo, ref unusedSeconds) ?? clip; // la guardia gira como el jab
            if (clip == null)
            {
                var clips = Load();
                string name;
                (name, from, to, seconds) = Poses[pose];
                if (clips == null || !clips.TryGetValue(name, out clip)) return null;
                aim = clip;
            }
            if (!avatar.isHuman) return null;
            var root = avatar.transform;
            var (position, rotation) = (root.localPosition, root.localRotation);
            var hips = avatar.GetBoneTransform(HumanBodyBones.Hips);
            var keys = new Quaternion[Samples * motion.BoneCount];
            var pelvis = new Vector3[Samples];
            try
            {
                // El clip de la biblioteca pega con el cuerpo de perfil (guardia de boxeo): se gira la cadera para que
                // el puño vaya hacia adelante, donde el civil mira al jugador. Los golpes recibidos quedan como están.
                bool fighting = pose is not (ReactionPose.Golpeado or ReactionPose.GolpeadoCabeza);
                float turn = fighting ? PunchTurn(avatar, motion, pose == ReactionPose.Guardia ? aim : clip) : 0f;
                motion.SampleIdle();
                Vector3 front = Front(avatar);
                for (int sample = 0; sample < Samples; sample++)
                {
                    Pose(avatar, motion, clip, Mathf.Lerp(from, to, sample / (float)(Samples - 1)) * clip.length);
                    if (hips && Mathf.Abs(turn) > .5f)
                    {
                        Vector3 pivot = new Vector3(root.position.x, hips.position.y, root.position.z);
                        Quaternion yaw = Quaternion.AngleAxis(-turn, root.up); // gira todo el cuerpo desde la cadera
                        hips.SetPositionAndRotation(pivot + yaw * (hips.position - pivot), yaw * hips.rotation);
                    }
                    if (fighting) Square(avatar, front);
                    motion.ReadPose(keys, sample * motion.BoneCount, out pelvis[sample]);
                }
            }
            finally
            {
                root.SetLocalPositionAndRotation(position, rotation);
                motion.SampleIdle();
            }
            return new CivilianLocomotion.Clip(seconds, 1f, keys, pelvis);
        }

        private static void Pose(Animator avatar, CivilianLocomotion motion, AnimationClip clip, float time)
        {
            var root = avatar.transform;
            var (position, rotation) = (root.localPosition, root.localRotation);
            motion.SampleIdle();
            clip.SampleAnimation(avatar.gameObject, time);
            root.SetLocalPositionAndRotation(position, rotation); // el clip no mueve al civil, solo su cuerpo
        }

        // Frente del civil en reposo, desde la línea de los hombros (perpendicular, hacia adelante).
        private static Vector3 Front(Animator avatar)
        {
            var left = avatar.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var right = avatar.GetBoneTransform(HumanBodyBones.RightUpperArm);
            return left && right ? Vector3.ProjectOnPlane(Vector3.Cross(right.position - left.position, avatar.transform.up), avatar.transform.up) : Vector3.zero;
        }

        // Gira la columna hacia el rival hasta dejar el torso a MaxBlade de perfil como mucho. Los brazos conservan su
        // dirección en el mundo (el puño sigue yendo al rival) y las piernas su postura de pelea.
        private static void Square(Animator avatar, Vector3 front)
        {
            var spine = avatar.GetBoneTransform(HumanBodyBones.Spine);
            var arms = new[] { avatar.GetBoneTransform(HumanBodyBones.LeftUpperArm), avatar.GetBoneTransform(HumanBodyBones.RightUpperArm) };
            Vector3 chest = Front(avatar);
            if (!spine || !arms[0] || !arms[1] || front.sqrMagnitude < 1e-6f || chest.sqrMagnitude < 1e-6f) return;
            Vector3 up = avatar.transform.up;
            float blade = Vector3.SignedAngle(front, chest, up);
            float excess = blade - Mathf.Clamp(blade, -MaxBlade, MaxBlade);
            if (Mathf.Abs(excess) < .5f) return;
            var armRotations = arms.Select(arm => arm.rotation).ToArray();
            spine.rotation = Quaternion.AngleAxis(-excess, up) * spine.rotation;
            for (int i = 0; i < arms.Length; i++) arms[i].rotation = armRotations[i];
        }

        // Cuántos grados queda girado el golpe respecto del frente del civil: en el cuadro de brazo más estirado, la
        // dirección del pecho al puño que pega. El frente sale de los hombros en reposo (no del objeto del modelo, que
        // puede venir girado al importar). Lo mismo para la guardia, que sale del mismo clip.
        private static float PunchTurn(Animator avatar, CivilianLocomotion motion, AnimationClip clip)
        {
            var up = avatar.transform.up;
            var chest = avatar.GetBoneTransform(HumanBodyBones.UpperChest) ?? avatar.GetBoneTransform(HumanBodyBones.Chest);
            var left = avatar.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var right = avatar.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var hands = new[] { avatar.GetBoneTransform(HumanBodyBones.LeftHand), avatar.GetBoneTransform(HumanBodyBones.RightHand) };
            if (!chest || !left || !right || !hands[0] || !hands[1]) return 0f;
            motion.SampleIdle();
            Vector3 front = Vector3.ProjectOnPlane(Vector3.Cross(right.position - left.position, up), up);
            if (front.sqrMagnitude < 1e-6f) return 0f;
            float best = 0f, turn = 0f;
            for (int sample = 0; sample < Samples; sample++)
            {
                Pose(avatar, motion, clip, sample / (float)(Samples - 1) * clip.length);
                foreach (var hand in hands)
                {
                    Vector3 reach = Vector3.ProjectOnPlane(hand.position - chest.position, up);
                    if (reach.magnitude <= best) continue;
                    best = reach.magnitude;
                    turn = Vector3.SignedAngle(front, reach, up);
                }
            }
            return turn;
        }

        // Clip de Mixamo para la pose (importado como Humanoid) y su tramo; null si no está descargado.
        private static AnimationClip MixamoClip(ReactionPose pose, ref float from, ref float to, ref float seconds)
        {
            if (!Mixamo.TryGetValue(pose, out var entry)) return null;
            string path = MixamoFolder + entry.file + ".fbx";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) return null;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.SaveAndReimport();
            }
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
            if (clip != null) (from, to, seconds) = (entry.from, entry.to, entry.seconds);
            return clip;
        }

        private static Dictionary<string, AnimationClip> cache;

        private static Dictionary<string, AnimationClip> Load()
        {
            if (cache != null && cache.Values.All(c => c != null)) return cache;
            if (!(AssetImporter.GetAtPath(Path) is ModelImporter importer))
            {
                Debug.LogWarning("Falta " + Path + " (export_ual_fight.py): los civiles quedan sin poses de pelea.");
                return null;
            }
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.SaveAndReimport();
            }
            cache = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                .GroupBy(c => c.name.Substring(c.name.LastIndexOf('|') + 1)).ToDictionary(g => g.Key, g => g.First()); // «Armature|Hit_Chest» → «Hit_Chest»
            return cache;
        }
    }
}
