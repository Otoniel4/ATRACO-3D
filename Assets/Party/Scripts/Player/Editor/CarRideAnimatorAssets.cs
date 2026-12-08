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
    // Pone los clips de autos en el Animator de cada protagonista: capa «Vehículo» (todo el cuerpo) que maneja
    // CarRideAnimator. Los clips salen del FBX de locomoción (retarget_ual_clips.py, Universal Animation Library CC0) del
    // pack de cada personaje y se copian con su ruta de huesos, como los de uso de objetos.
    public static class CarRideAnimatorAssets
    {
        private const string Folder = "Assets/Party/Art/Characters/Animations";
        private const string ManifestPath = Folder + "/locomotion_clips.json";
        // Paso → clip del manifiesto y si su avance lo marca «VehiculoTiempo» (el de manejar se repite solo).
        private static readonly (CarRidePose pose, string clip, bool timed)[] States =
        {
            (CarRidePose.Door, "AbrirPuerta", true), (CarRidePose.GetIn, "Sentarse", true),
            (CarRidePose.Drive, "Manejar", false), (CarRidePose.GetOut, "Pararse", true),
        };

        public static void AddTo(IEnumerable<GameObject> roles)
        {
            if (!File.Exists(ManifestPath))
            {
                Debug.LogWarning("Faltan los clips de locomoción (retarget_ual_clips.py): los autos se usarán solo con la postura por IK.");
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
                Debug.LogWarning("El rol " + role.name + " no tiene Animator Controller: queda sin clips de autos.", role);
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
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(controller)).Replace('\\', '/') + "/Autos/" + roleId;
            Directory.CreateDirectory(folder);
            var clips = States.ToDictionary(s => s.pose, s => ClipRemapper.Remap(
                sourceClips.TryGetValue(s.clip, out var clip) ? clip : throw new InvalidOperationException("Falta el clip " + s.clip + " en " + source + ": corre retarget_ual_clips.py."),
                animator.transform, rootBone, folder + "/" + s.clip + ".anim", !s.timed));
            Rebuild(controller, clips);
            EditorUtility.SetDirty(controller);
        }

        // Estado vacío de espera y un estado por paso: entra cuando «Vehiculo» vale su número y vuelve a la espera con 0.
        // Write Defaults apagado: con peso 0 la capa no pisa la locomoción.
        private static void Rebuild(AnimatorController controller, Dictionary<CarRidePose, AnimationClip> clips)
        {
            for (int i = controller.layers.Length - 1; i >= 0; i--)
                if (controller.layers[i].name == CarRideAnimation.Layer) controller.RemoveLayer(i);
            foreach (var parameter in controller.parameters.Where(p => p.name == CarRideAnimation.PoseParameter || p.name == CarRideAnimation.TimeParameter).ToArray())
                controller.RemoveParameter(parameter);
            controller.AddParameter(CarRideAnimation.PoseParameter, AnimatorControllerParameterType.Int);
            controller.AddParameter(CarRideAnimation.TimeParameter, AnimatorControllerParameterType.Float);

            var machine = new AnimatorStateMachine { name = CarRideAnimation.Layer, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(machine, controller);
            var waiting = machine.AddState("Sin auto");
            waiting.writeDefaultValues = false;
            machine.defaultState = waiting;
            foreach (var (pose, _, timed) in States)
            {
                var state = machine.AddState(pose.ToString());
                state.motion = clips[pose];
                state.writeDefaultValues = false;
                if (timed) { state.timeParameterActive = true; state.timeParameter = CarRideAnimation.TimeParameter; }
                var enter = machine.AddAnyStateTransition(state);
                enter.hasExitTime = false; enter.duration = .2f; enter.canTransitionToSelf = false;
                enter.AddCondition(AnimatorConditionMode.Equals, (int)pose, CarRideAnimation.PoseParameter);
                var leave = state.AddTransition(waiting);
                leave.hasExitTime = false; leave.duration = .2f;
                leave.AddCondition(AnimatorConditionMode.Equals, (int)CarRidePose.None, CarRideAnimation.PoseParameter);
            }
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = CarRideAnimation.Layer, stateMachine = machine, defaultWeight = 0f, blendingMode = AnimatorLayerBlendingMode.Override,
            });
        }

        // Forma de locomotion_clips.json.
        [Serializable] private sealed class Manifest { public FileEntry[] files = Array.Empty<FileEntry>(); public RoleEntry[] roles = Array.Empty<RoleEntry>(); public ClipEntry[] clips = Array.Empty<ClipEntry>(); }
        [Serializable] private sealed class FileEntry { public string pack, file; }
        [Serializable] private sealed class RoleEntry { public string id, pack; }
        [Serializable] private sealed class ClipEntry { public string id; public bool loop; }
    }
}
