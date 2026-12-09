using System;
using System.IO;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.AI.Reactions;
using Alarma.AI.Security;
using Alarma.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace Alarma.AI.Editor
{
    public static class GuardAssets
    {
        private const string Baton = "Assets/Party/Art/Weapons/Weapon_Baton.fbx";
        private const string SettingsPath = "Assets/Party/Data/NPC/Guardias.asset";
        private const int NpcLayer = 29;
        private const float RingBelowHandle = .13f; // del agarre del mango al punto de la vara que entra en el aro

        public static GameObject MakeGuard(string output, GameObject uniform)
        {
            var root = new GameObject("Guardia_" + uniform.name) { layer = NpcLayer };
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(uniform, root.transform);
                foreach (var part in visual.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = NpcLayer;
                var avatar = visual.GetComponentInChildren<Animator>(true);
                var movement = visual.GetComponent<CivilianLocomotion>();
                if (!avatar || !avatar.isHuman || !movement || avatar.enabled)
                    throw new InvalidOperationException("Falta el esqueleto Humanoid de " + uniform.name);
                var vestFront = visual.GetComponentsInChildren<Transform>(true).Single(part => part.name == "Frente de vigilancia");
                var settings = LoadOrCreateSettings();
                movement.SampleIdle();
                var batonInHand = MakeBatons(visual.transform, uniform.name, out var batonOnBelt);
                var clearance = root.AddComponent<ArmBodyClearance>();
                clearance.Configure(avatar, TorsoVertices.Gather(avatar));
                var poses = NativeNpcGestures.CreateGuard(avatar, movement, Mathf.Clamp(settings.HitAt, .18f, .82f), clearance,
                    Handle(batonOnBelt), batonInHand);

                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.radius = .27f;
                capsule.height = Mathf.Clamp(avatar.GetBoneTransform(HumanBodyBones.Head).position.y + .20f, 1.48f, 1.98f);
                capsule.center = Vector3.up * (capsule.height * .5f);
                var physics = root.AddComponent<Rigidbody>();
                physics.isKinematic = true;
                physics.useGravity = false;
                physics.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var contactShapes = root.AddComponent<GuardArmContacts>().Configure(avatar, capsule, vestFront);
                var ragdoll = root.AddComponent<NpcRagdoll>();
                ragdoll.BuildNative(avatar, capsule, contactShapes);
                var body = root.AddComponent<GuardBody>();
                body.ConfigureNative(avatar, batonInHand, batonOnBelt, movement, poses, ragdoll, settings);
                var motor = root.AddComponent<NpcFleeMotor>();
                var vitality = root.AddComponent<NpcVitality>();
                vitality.Configure(avatar, EventAssets.HealthBars(), settings.MaxHealth);
                var guard = root.AddComponent<SecurityGuard>();
                guard.Configure(settings, motor, body, ragdoll, null, EventAssets.Suspects(), EventAssets.Noise(), vitality);
                guard.UseDifficulty(EventAssets.Difficulty());
                root.AddComponent<GuardHandsUp>().Configure(avatar);
                movement.Sample(poses[(int)GuardPose.Quieto], 0f);
                return PrefabUtility.SaveAsPrefabAsset(root, output + "/Prefabs/" + root.name + ".prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static GuardSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<GuardSettings>(SettingsPath);
            if (settings != null) return settings;
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            settings = ScriptableObject.CreateInstance<GuardSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            return settings;
        }

        // Dos porras (Weapon_Baton): una en el agarre de la mano derecha, apagada en el puesto, y otra colgada en el aro
        // del cinturón (Funda_Porra), visible mientras no está en la mano. GuardBody alterna cuál se ve al desenfundar.
        internal static Transform MakeBatons(Transform visual, string id, out Transform onBelt)
        {
            var parts = visual.GetComponentsInChildren<Transform>(true);
            var grip = parts.FirstOrDefault(t => t.name.StartsWith("Grip_R6_", StringComparison.Ordinal))
                       ?? throw new InvalidOperationException(id + " no tiene el agarre Grip_R6 de la mano derecha.");
            var ring = parts.FirstOrDefault(t => t.name == "Funda_Porra")
                       ?? throw new InvalidOperationException(id + " no tiene el aro de la porra (Funda_Porra) en el cinturón.");

            // En la mano, la vara sale por el lado del pulgar del puño (del nudillo del meñique al del índice), inclinada
            // hacia los dedos: al correr apunta en diagonal adelante y abajo. Sigue a la mano al correr y al golpear en vez
            // de quedar fija y atravesar el brazo.
            var avatar = visual.GetComponentInChildren<Animator>(true);
            Vector3 index = avatar.GetBoneTransform(HumanBodyBones.RightIndexProximal).position;
            Vector3 little = (avatar.GetBoneTransform(HumanBodyBones.RightLittleProximal)
                              ?? avatar.GetBoneTransform(HumanBodyBones.RightRingProximal)).position;
            Vector3 fingers = ((index + little) * .5f - avatar.GetBoneTransform(HumanBodyBones.RightHand).position).normalized;
            Vector3 shaft = Vector3.Slerp((index - little).normalized, fingers, .45f);
            var inHand = Holder("Porra en mano", grip, Quaternion.LookRotation(Vector3.ProjectOnPlane(fingers, shaft), shaft));
            var model = Spawn(inHand);
            var hand = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Grip_R");
            if (hand != null) model.position += inHand.position - hand.position; // el mango queda en la palma
            inHand.gameObject.SetActive(false);

            // Colgada: la vara apunta hacia abajo, un poco hacia adelante, y pasa por el aro justo bajo el tope del mango.
            onBelt = Holder("Porra en cinturón", ring, visual.rotation * Quaternion.Euler(172f, 0f, 0f));
            Spawn(onBelt).localPosition = Vector3.down * RingBelowHandle;
            return inHand;

            Transform Holder(string name, Transform parent, Quaternion rotation)
            {
                var holder = new GameObject(name) { layer = NpcLayer }.transform;
                holder.SetParent(parent, false);
                Vector3 scale = holder.lossyScale;
                holder.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z); // tamaño real aunque el hueso tenga escala
                holder.rotation = rotation;
                return holder;
            }

            Transform Spawn(Transform holder)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Baton) ?? throw new FileNotFoundException("Falta la porra", Baton);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                instance.transform.SetParent(holder, false);
                foreach (var t in instance.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = NpcLayer;
                foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
                return instance.transform;
            }
        }

        // Mango de la porra colgada: lo que la mano derecha va a buscar al desenfundar.
        internal static Transform Handle(Transform onBelt)
            => onBelt.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Grip_R") ?? onBelt;
    }
}
