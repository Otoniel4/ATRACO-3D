using System;
using System.IO;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.AI.Reactions;
using Alarma.Core.Editor;
using UnityEditor;
using UnityEngine;
using Alarma.AI.Security;

namespace Alarma.Police.Editor
{
    public static class PoliceAssets
    {
        private const string Pistol = "Assets/Party/Art/Weapons/Weapon_Pistol.fbx";
        private const string SettingsPath = "Assets/Party/Data/Police/Policia.asset";
        private const int NpcLayer = 29;

        public static GameObject Install(string output, GameObject[] uniforms)
        {
            var settings = LoadOrCreateSettings();
            var officers = uniforms.Select(uniform => MakeOfficer(output, uniform, settings)).ToArray();
            var root = new GameObject("Policía");
            var pool = root.AddComponent<PoliceOfficerPool>();
            pool.Configure(officers);
            var dispatcher = root.AddComponent<PoliceDispatcher>();
            dispatcher.Configure(EventAssets.CrimeReports(), EventAssets.PoliceResponse(), EventAssets.Wanted(), settings, pool, EventAssets.Radar());
            dispatcher.UseDifficulty(EventAssets.Difficulty());
            dispatcher.UseNotoriety(EventAssets.Notoriety());
            // Estrellas de búsqueda: suben con denuncias, alarmas y disparos.
            root.AddComponent<WantedTracker>().Configure(EventAssets.CrimeReports(), EventAssets.Noise(), EventAssets.Suspects(), EventAssets.Wanted());
            // Zona de búsqueda y huida (como en los juegos de mundo abierto) y la policía como testigo directo.
            root.AddComponent<WantedSearch>().Configure(EventAssets.Wanted(), EventAssets.PoliceSearch(), EventAssets.Suspects(), settings, dispatcher);
            root.AddComponent<PoliceWitness>().Configure(EventAssets.Noise(), EventAssets.CrimeReports(), EventAssets.Wanted(), EventAssets.Suspects(), settings, dispatcher);
            return root;
        }

        // Ajustes de la policía (Data/Police/Policia.asset).
        public static PoliceSettings Settings() => LoadOrCreateSettings();

        private static PoliceSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PoliceSettings>(SettingsPath);
            if (settings != null) return settings;
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            settings = ScriptableObject.CreateInstance<PoliceSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            return settings;
        }

        private static PoliceOfficer MakeOfficer(string output, GameObject model, PoliceSettings settings)
        {
            var root = new GameObject("Agente_" + model.name) { layer = NpcLayer };
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                foreach (var part in visual.GetComponentsInChildren<Transform>(true))
                    part.gameObject.layer = NpcLayer;
                var avatar = visual.GetComponentInChildren<Animator>(true);
                var movement = visual.GetComponent<CivilianLocomotion>();
                if (!avatar || !avatar.isHuman || !movement || avatar.enabled)
                    throw new InvalidOperationException("Falta el cuerpo Humanoid preparado del agente " + model.name);

                var poses = PoliceHumanoidPoses.Bake(avatar, movement);
                movement.SampleIdle();
                // Brazos que no atraviesan el chaleco ni el cinturón en ninguna animación (se corrige cada cuadro).
                root.AddComponent<ArmBodyClearance>().Configure(avatar, TorsoVertices.Gather(avatar));
                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.radius = .25f;
                capsule.height = Mathf.Clamp(Vector3.Dot(avatar.GetBoneTransform(HumanBodyBones.Head).position -
                    root.transform.position, root.transform.up) + .20f, 1.5f, 1.95f);
                capsule.center = Vector3.up * (capsule.height * .5f);
                var ragdoll = root.AddComponent<NpcRagdoll>();
                ragdoll.BuildNative(avatar, capsule);
                var poseDriver = root.AddComponent<PoliceAnimator>();
                poseDriver.ConfigureNative(avatar, movement, poses, ragdoll, settings);
                var motor = root.AddComponent<NpcFleeMotor>();
                var grip = visual.GetComponentsInChildren<Transform>(true).Single(part => part.name == "Grip_R6_Uniforme");
                var sidearm = MakeSidearm(root, grip, settings);
                var officer = root.AddComponent<PoliceOfficer>();
                var vitality = root.AddComponent<NpcVitality>();
                vitality.Configure(avatar, EventAssets.HealthBars(), settings.MaxHealth);
                officer.Configure(settings, motor, poseDriver, ragdoll, sidearm, EventAssets.Suspects(), vitality);
                return PrefabUtility.SaveAsPrefabAsset(root, output + "/Prefabs/" + root.name + ".prefab").GetComponent<PoliceOfficer>();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static PoliceSidearm MakeSidearm(GameObject root, Transform grip, PoliceSettings settings)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Pistol) ?? throw new FileNotFoundException("Falta la pistola", Pistol);
            var holder = new GameObject("Pistola en mano") { layer = NpcLayer }.transform;
            holder.SetParent(grip, false);
            Vector3 scale = holder.lossyScale;
            holder.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder);
            foreach (var part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = NpcLayer;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            var hand = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == "Grip_R");
            if (hand != null) model.transform.position += holder.position - hand.position;
            var muzzle = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == "MuzzlePoint") ?? holder;
            holder.gameObject.SetActive(false);
            var sidearm = root.AddComponent<PoliceSidearm>();
            sidearm.Configure(holder, muzzle, EventAssets.Noise(), settings);
            return sidearm;
        }
    }
}
