using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Editor;

namespace Alarma.Player.Editor
{
    // Pone en el Animator de cada protagonista dos capas de cuerpo entero con clips de la Universal Animation Library
    // (CC0, pasados al esqueleto del pack por retarget_ual_clips.py):
    // - «Agachado»: mezcla AgachadoQuieto y AgachadoCaminar según el paso (CrouchAnimator).
    // - «Combate»: guardia, jab, cross, gancho y las reacciones a un golpe en el pecho o en la cabeza (MeleeAnimator).
    // - «Armas»: postura del cuerpo con pistola o arma larga, lista o apuntando (WeaponPostureAnimator). Solo si están
    //   los clips de Mixamo (fuera de Git); sin ellos el arma se sostiene solo con IK de manos.
    // Los clips se copian con la ruta de huesos de cada rol, igual que los de autos.
    public static class PlayerBodyLayerAssets
    {
        private const string Folder = "Assets/Party/Art/Characters/Animations";
        private const string ManifestPath = Folder + "/locomotion_clips.json";
        // Pose de pelea → clip y si su avance lo marca «CombateTiempo» (la guardia se repite sola).
        private static readonly (MeleePose pose, string clip, bool timed)[] Fight =
        {
            (MeleePose.Guard, "Guardia", false), (MeleePose.Jab, "PunoJab", true), (MeleePose.Cross, "PunoCross", true),
            (MeleePose.HitChest, "GolpePecho", true), (MeleePose.HitHead, "GolpeCabeza", true), (MeleePose.Hook, "PunoGancho", true),
        };
        private static readonly string[] CrouchClips = { "AgachadoQuieto", "AgachadoCaminar" };
        // Postura con arma → clip de Mixamo (en bucle; recargar y sacar avanzan con «ArmaTiempo»).
        private static readonly (WeaponPosture posture, string clip)[] Weapons =
        {
            (WeaponPosture.PistolReady, "PistolaLista"), (WeaponPosture.PistolAim, "PistolaApuntar"),
            (WeaponPosture.LongReady, "RifleQuieto"), (WeaponPosture.LongAim, "RifleApuntar"),
            (WeaponPosture.PistolReload, "PistolaRecarga"), (WeaponPosture.LongReload, "RifleRecarga"),
            (WeaponPosture.PistolDraw, "PistolaSacar"), (WeaponPosture.LongDraw, "RifleSacar"),
        };

        public static void AddTo(IEnumerable<GameObject> roles)
        {
            if (!File.Exists(ManifestPath))
            {
                Debug.LogWarning("Faltan los clips de locomoción (retarget_ual_clips.py): sin capas de agachado ni de pelea.");
                return;
            }
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            foreach (var file in manifest.files) ClipRemapper.ConfigureImport(Folder + "/" + file.file, name => manifest.clips.Any(c => c.id == name && c.loop));
            foreach (var role in roles) AddTo(role, manifest);
            AssetDatabase.SaveAssets();
        }

        private static void AddTo(GameObject role, Manifest manifest)
        {
            var animator = role.GetComponentInChildren<Animator>(true);
            if (animator == null || !(animator.runtimeAnimatorController is AnimatorController controller))
            {
                Debug.LogWarning("El rol " + role.name + " no tiene Animator Controller: queda sin agachado ni pelea con clips.", role);
                return;
            }
            var rootBone = ClipRemapper.RootBone(animator.transform)
                           ?? throw new InvalidOperationException("El rol " + role.name + " no tiene el esqueleto del pack (Root/Body).");
            string roleId = rootBone.parent != null && rootBone.parent.name.EndsWith("_Rig", StringComparison.Ordinal)
                ? rootBone.parent.name.Substring(0, rootBone.parent.name.Length - 4) : role.name.Replace("_Visual", "");
            string pack = manifest.roles.FirstOrDefault(r => r.id == roleId)?.pack ?? "Men";
            string source = Folder + "/" + manifest.files.First(f => f.pack == pack).file;
            var sourceClips = AssetDatabase.LoadAllAssetsAtPath(source).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToDictionary(c => c.name);
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(controller)).Replace('\\', '/') + "/Cuerpo/" + roleId;
            Directory.CreateDirectory(folder);
            AnimationClip Clip(string name, bool loop) => ClipRemapper.Remap(
                sourceClips.TryGetValue(name, out var clip) ? clip : throw new InvalidOperationException("Falta el clip " + name + " en " + source + ": corre retarget_ual_clips.py."),
                animator.transform, rootBone, folder + "/" + name + ".anim", loop);

            RemoveLayer(controller, CrouchAnimation.Layer, CrouchAnimation.WalkParameter, CrouchAnimation.RateParameter);
            RemoveLayer(controller, CombatAnimation.Layer, CombatAnimation.PoseParameter, CombatAnimation.TimeParameter);
            RemoveLayer(controller, WeaponAnimation.Layer, WeaponAnimation.Parameter, WeaponAnimation.TimeParameter);
            BuildCrouch(controller, Clip(CrouchClips[0], true), Clip(CrouchClips[1], true));
            BuildFight(controller, Fight.ToDictionary(f => f.pose, f => Clip(f.clip, !f.timed)));
            if (Weapons.All(w => sourceClips.ContainsKey(w.clip)))
                BuildWeapons(controller, Weapons.ToDictionary(w => w.posture, w => Clip(w.clip, !WeaponAnimation.IsTimed(w.posture))));
            EditorUtility.SetDirty(controller);
        }

        private static void RemoveLayer(AnimatorController controller, string layer, params string[] parameters)
        {
            for (int i = controller.layers.Length - 1; i >= 0; i--)
                if (controller.layers[i].name == layer) controller.RemoveLayer(i);
            foreach (var parameter in controller.parameters.Where(p => parameters.Contains(p.name)).ToArray())
                controller.RemoveParameter(parameter);
        }

        // Un solo estado con mezcla 1D quieto → caminando; «AgachadoRitmo» acelera el ciclo al paso del jugador.
        private static void BuildCrouch(AnimatorController controller, AnimationClip still, AnimationClip walking)
        {
            controller.AddParameter(CrouchAnimation.WalkParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter { name = CrouchAnimation.RateParameter, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var tree = new BlendTree
            {
                name = "Agachado", blendType = BlendTreeType.Simple1D, blendParameter = CrouchAnimation.WalkParameter,
                useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy,
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.AddChild(still, 0f);
            tree.AddChild(walking, 1f);
            var machine = NewMachine(controller, CrouchAnimation.Layer);
            var state = machine.AddState("Agachado");
            state.motion = tree;
            state.writeDefaultValues = false;
            state.speedParameterActive = true;
            state.speedParameter = CrouchAnimation.RateParameter;
            machine.defaultState = state;
            AddLayer(controller, CrouchAnimation.Layer, machine);
        }

        // Estado vacío y uno por pose: entra cuando «Combate» vale su número y vuelve a la espera con 0.
        // Write Defaults apagado: con peso 0 la capa no pisa la locomoción.
        private static void BuildFight(AnimatorController controller, Dictionary<MeleePose, AnimationClip> clips)
        {
            controller.AddParameter(CombatAnimation.PoseParameter, AnimatorControllerParameterType.Int);
            controller.AddParameter(CombatAnimation.TimeParameter, AnimatorControllerParameterType.Float);
            var machine = NewMachine(controller, CombatAnimation.Layer);
            var waiting = machine.AddState("Sin pelea");
            waiting.writeDefaultValues = false;
            machine.defaultState = waiting;
            foreach (var (pose, _, timed) in Fight)
            {
                var state = machine.AddState(pose.ToString());
                state.motion = clips[pose];
                state.writeDefaultValues = false;
                if (timed) { state.timeParameterActive = true; state.timeParameter = CombatAnimation.TimeParameter; }
                var enter = machine.AddAnyStateTransition(state);
                enter.hasExitTime = false; enter.duration = timed ? .06f : .15f; enter.canTransitionToSelf = timed;
                enter.AddCondition(AnimatorConditionMode.Equals, (int)pose, CombatAnimation.PoseParameter);
                var leave = state.AddTransition(waiting);
                leave.hasExitTime = false; leave.duration = .15f;
                leave.AddCondition(AnimatorConditionMode.Equals, (int)MeleePose.None, CombatAnimation.PoseParameter);
            }
            AddLayer(controller, CombatAnimation.Layer, machine);
        }

        // Un estado por postura; «Arma» elige cuál. El peso de la capa (WeaponPostureAnimator) la enciende o apaga.
        private static void BuildWeapons(AnimatorController controller, Dictionary<WeaponPosture, AnimationClip> clips)
        {
            controller.AddParameter(WeaponAnimation.Parameter, AnimatorControllerParameterType.Int);
            controller.AddParameter(WeaponAnimation.TimeParameter, AnimatorControllerParameterType.Float);
            var machine = NewMachine(controller, WeaponAnimation.Layer);
            foreach (var (posture, clip) in clips)
            {
                var state = machine.AddState(posture.ToString());
                state.motion = clip;
                state.writeDefaultValues = false;
                bool timed = WeaponAnimation.IsTimed(posture);
                if (timed) { state.timeParameterActive = true; state.timeParameter = WeaponAnimation.TimeParameter; }
                if (posture == WeaponPosture.PistolReady) machine.defaultState = state;
                var enter = machine.AddAnyStateTransition(state);
                enter.hasExitTime = false; enter.duration = timed ? .12f : .2f; enter.canTransitionToSelf = false;
                enter.AddCondition(AnimatorConditionMode.Equals, (int)posture, WeaponAnimation.Parameter);
            }
            AddLayer(controller, WeaponAnimation.Layer, machine);
            // Justo encima de la locomoción: las acciones (disparar, recargar), la pelea, el auto y el agachado la pisan.
            var layers = controller.layers.ToList();
            var weapons = layers[layers.Count - 1];
            layers.RemoveAt(layers.Count - 1);
            layers.Insert(1, weapons);
            controller.layers = layers.ToArray();
        }

        private static AnimatorStateMachine NewMachine(AnimatorController controller, string name)
        {
            var machine = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(machine, controller);
            return machine;
        }

        private static void AddLayer(AnimatorController controller, string name, AnimatorStateMachine machine)
            => controller.AddLayer(new AnimatorControllerLayer
            {
                name = name, stateMachine = machine, defaultWeight = 0f, blendingMode = AnimatorLayerBlendingMode.Override,
            });

        // Forma de locomotion_clips.json.
        [Serializable] private sealed class Manifest { public FileEntry[] files = Array.Empty<FileEntry>(); public RoleEntry[] roles = Array.Empty<RoleEntry>(); public ClipEntry[] clips = Array.Empty<ClipEntry>(); }
        [Serializable] private sealed class FileEntry { public string pack, file; }
        [Serializable] private sealed class RoleEntry { public string id, pack; }
        [Serializable] private sealed class ClipEntry { public string id; public bool loop; }
    }
}
