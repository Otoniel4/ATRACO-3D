using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.AI.Reactions;
using Alarma.Core.Editor;
using Alarma.Core.Events;
using UnityEditor;
using UnityEngine;

namespace Alarma.AI.Editor
{
    public static class NpcReactionAssets
    {
        private const string SettingsPath = "Assets/Party/Data/NPC/ReaccionesCiviles.asset";
        private const string PhonePath = "Assets/Party/Art/Props/Prop_NpcPhone";

        [Serializable] private sealed class PhoneManifest { public PhoneMaterial[] materials; }
        [Serializable] private sealed class PhoneMaterial { public string name, color; public bool unlit; }

        private readonly struct PhoneArt
        {
            internal readonly GameObject Model;
            internal readonly Material Back, Fill;
            internal readonly Dictionary<string, Material> Materials;
            internal readonly HandPose Grip, RunningFist;
            internal readonly TextAsset Capture;
            internal readonly TextAsset Expressions;

            internal PhoneArt(string output)
            {
                Model = AssetDatabase.LoadAssetAtPath<GameObject>(PhonePath + ".fbx")
                    ?? throw new FileNotFoundException("Falta el celular de los testigos.");
                Capture = AssetDatabase.LoadAssetAtPath<TextAsset>(PhoneCapture.Path)
                    ?? throw new FileNotFoundException("Falta la captura de celular de Rocketbox.", PhoneCapture.Path);
                Expressions = AssetDatabase.LoadAssetAtPath<TextAsset>(FaceCapture.Path)
                    ?? throw new FileNotFoundException("Falta la captura facial de CREMA-D.", FaceCapture.Path);
                var manifest = JsonUtility.FromJson<PhoneManifest>(File.ReadAllText(PhonePath + ".json"));
                Materials = new Dictionary<string, Material>();
                foreach (var entry in manifest.materials)
                {
                    if (!ColorUtility.TryParseHtmlString("#" + entry.color, out var color))
                        throw new InvalidDataException("Color inválido del celular: " + entry.name);
                    Materials.Add(entry.name, SolidMaterial(output, entry.name, color, entry.unlit));
                }
                Back = SolidMaterial(output, "AvisoFondo", new Color(.10f, .12f, .15f), true);
                Fill = SolidMaterial(output, "AvisoProgreso", new Color(.44f, .82f, .87f), true);
                Grip = ScriptableObject.CreateInstance<HandPose>();
                Grip.Id = "Celular";
                Grip.Thumb = new Vector3(3f, 9f, 8f);
                Grip.Index = new Vector3(5f, 10f, 7f);
                Grip.Middle = new Vector3(5f, 12f, 8f);
                Grip.Ring = new Vector3(7f, 14f, 9f);
                Grip.Pinky = new Vector3(10f, 16f, 12f);
                AssetDatabase.CreateAsset(Grip, $"{output}/Controllers/AgarreCelular.asset");
                RunningFist = ScriptableObject.CreateInstance<HandPose>();
                RunningFist.Id = "PunoCarrera";
                RunningFist.Thumb = new Vector3(14f, 22f, 15f);
                RunningFist.ThumbLift = 20f;
                RunningFist.Index = new Vector3(64f, 78f, 34f);
                RunningFist.Middle = new Vector3(69f, 82f, 35f);
                RunningFist.Ring = new Vector3(73f, 86f, 37f);
                RunningFist.Pinky = new Vector3(75f, 88f, 39f);
                AssetDatabase.CreateAsset(RunningFist, $"{output}/Controllers/PunoCarrera.asset");
            }
        }

        public static void PrepareNative(string output, IEnumerable<(GameObject prefab, GameObject model)> civilians)
        {
            var settings = LoadOrCreateSettings();
            var noise = EventAssets.Noise();
            var reports = EventAssets.CrimeReports();
            var phone = new PhoneArt(output);
            var libraries = new Dictionary<Avatar, NativeReactionLibrary>();
            var doubles = new Dictionary<GameObject, NpcReactions>();
            foreach (var (prefab, model) in civilians)
            {
                string path = AssetDatabase.GetAssetPath(prefab);
                var contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var avatar = contents.GetComponentsInChildren<Animator>(true).Single();
                    if (!doubles.TryGetValue(model, out var reaction))
                    {
                        reaction = MakeDouble(output, model, settings, noise, reports, libraries, phone);
                        doubles.Add(model, reaction);
                    }
                    var trigger = contents.AddComponent<NpcReactionTrigger>();
                    trigger.Configure(reaction, noise, avatar.transform);
                    trigger.UseIntimidations(EventAssets.Intimidations());
                    // Si este civil trabaja en un local, da la alarma cuando una cámara cercana ve el delito.
                    contents.AddComponent<StaffAlarm>().Configure(EventAssets.CameraSightings(), reports);
                    if (!PrefabUtility.SaveAsPrefabAsset(contents, path))
                        throw new IOException("No se guardó la reacción en " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
        }

        private static NpcReactions MakeDouble(string output, GameObject model, NpcReactionSettings settings,
            NoiseChannel noise, CrimeReportChannel reports, Dictionary<Avatar, NativeReactionLibrary> libraries,
            PhoneArt phone)
        {
            var root = new GameObject("Reaccion_" + model.name) { layer = 29 };
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                foreach (var part in visual.GetComponentsInChildren<Transform>(true))
                {
                    part.gameObject.layer = root.layer;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(part.gameObject);
                }
                var avatar = visual.GetComponentsInChildren<Animator>(true).Single();
                var face = visual.GetComponent<HumanoidFace>();
                if (!face) throw new InvalidOperationException($"{model.name}: falta el rig de expresión facial.");
                face.UseCapture(phone.Expressions);
                PrefabUtility.RecordPrefabInstancePropertyModifications(face);
                var motion = visual.GetComponent<CivilianLocomotion>()
                    ?? throw new InvalidOperationException($"{model.name}: falta la carrera del Avatar importado.");
                if (!libraries.TryGetValue(avatar.avatar, out var gestures))
                {
                    string path = $"{output}/Controllers/Reacciones_{model.name}.asset";
                    gestures = NativeNpcGestures.Create(avatar, motion, path);
                    libraries.Add(avatar.avatar, gestures);
                }
                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.height = 1.7f;
                capsule.radius = .23f;
                capsule.center = new Vector3(0f, .85f, 0f);

                var ragdoll = root.AddComponent<NpcRagdoll>();
                ragdoll.BuildNative(avatar, capsule);
                var poses = root.AddComponent<NpcReactionAnimator>();
                poses.ConfigureNative(avatar, motion, gestures, ragdoll, settings.GetUpSeconds, phone.RunningFist);
                var motor = root.AddComponent<NpcFleeMotor>();
                var witnessPhone = MakePhone(root, avatar, phone);
                root.AddComponent<NpcReactions>().Configure(settings, noise, poses, motor, ragdoll, reports, witnessPhone);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, output + "/Prefabs/" + root.name + ".prefab")
                    ?? throw new IOException("No se guardó el prefab " + root.name);
                return prefab.GetComponent<NpcReactions>();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static WitnessPhone MakePhone(GameObject root, Animator avatar, PhoneArt art)
        {
            var wrist = avatar.GetBoneTransform(HumanBodyBones.RightHand);
            bool claudia = root.name.IndexOf("claudia", StringComparison.OrdinalIgnoreCase) >= 0;
            bool carla = root.name.IndexOf("carla", StringComparison.OrdinalIgnoreCase) >= 0;
            bool lowElbow = claudia || root.name.IndexOf("eric", StringComparison.OrdinalIgnoreCase) >= 0;
            // La misma palma sostiene el celular desde que lo saca hasta que lo guarda.
            var grip = HandsetGripCalibration.Fit(avatar, wrist, art.Grip, lowElbow ? .071f : 0f, claudia ? -18f : 0f);
            var phone = new GameObject("Celular") { layer = root.layer };
            phone.transform.SetParent(wrist, true);
            var prop = (GameObject)PrefabUtility.InstantiatePrefab(art.Model, phone.transform);
            foreach (var part in prop.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = root.layer;
            foreach (var surface in prop.GetComponentsInChildren<Renderer>(true))
            {
                surface.sharedMaterials = surface.sharedMaterials.Select(source => source &&
                    art.Materials.TryGetValue(source.name.Split('.')[0], out var material) ? material : source).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(surface);
            }
            phone.transform.SetLocalPositionAndRotation(grip.position, grip.rotation);
            phone.AddComponent<BoxCollider>().size = new Vector3(.0774f, .152f, .014f);
            var handset = phone.AddComponent<Rigidbody>();
            handset.mass = .185f;
            handset.isKinematic = true;
            handset.detectCollisions = false;
            var bar = new GameObject("Progreso del aviso") { layer = root.layer };
            bar.transform.SetParent(root.transform, false);
            bar.transform.position = avatar.GetBoneTransform(HumanBodyBones.Head).position + root.transform.up * .35f;
            const float width = .38f;
            Quad("Fondo", art.Back, new Vector3(width + .025f, .065f, 1f));
            var progress = Quad("Avance", art.Fill, new Vector3(width, .04f, 1f));
            phone.SetActive(false);
            bar.SetActive(false);
            var witness = root.AddComponent<WitnessPhone>();
            witness.Configure(phone, bar.transform, progress, width, grip, grip);
            var (ear, profile) = HeadContact(avatar);
            witness.ConfigureContact(avatar, ear, profile, handset, art.Grip);
            witness.ConfigureCapture(art.Capture, claudia || carla, lowElbow);
            return witness;

            Transform Quad(string name, Material material, Vector3 scale)
            {
                var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
                panel.name = name;
                panel.layer = root.layer;
                UnityEngine.Object.DestroyImmediate(panel.GetComponent<Collider>());
                panel.GetComponent<Renderer>().sharedMaterial = material;
                panel.transform.SetParent(bar.transform, false);
                panel.transform.localScale = scale;
                return panel.transform;
            }
        }

        private static (Vector3 ear, Vector3[] profile) HeadContact(Animator avatar)
        {
            // Mide la oreja y el lado derecho de la cara sobre la malla escaneada.
            var frame = avatar.transform;
            var head = avatar.GetBoneTransform(HumanBodyBones.Head);
            var eye = avatar.GetBoneTransform(HumanBodyBones.RightEye)
                ?? head.GetComponentsInChildren<Transform>(true).FirstOrDefault(bone => bone.name == "eye_r");
            float height = eye != null ? Vector3.Dot(eye.position - head.position, frame.up) - .016f : .08f;
            var ear = head.position + frame.right * .077f + frame.up * height + frame.forward * .011f;
            var skin = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            var mesh = new Mesh();
            try
            {
                skin.BakeMesh(mesh);
                var profile = new Dictionary<Vector2Int, (float side, Vector3 point)>();
                float best = float.NegativeInfinity;
                foreach (Vector3 vertex in mesh.vertices)
                {
                    Vector3 point = skin.transform.TransformPoint(vertex);
                    Vector3 direction = point - head.position;
                    float side = Vector3.Dot(direction, frame.right);
                    float y = Vector3.Dot(direction, frame.up);
                    float z = Vector3.Dot(direction, frame.forward);
                    if (side >= .015f && y >= -.062f && y <= .21f && Mathf.Abs(z) <= .15f)
                    {
                        var cell = new Vector2Int(Mathf.RoundToInt(y / .006f), Mathf.RoundToInt(z / .006f));
                        if (!profile.TryGetValue(cell, out var old) || side > old.side)
                            profile[cell] = (side, head.InverseTransformPoint(point));
                    }
                    float above = Mathf.Abs(y - height);
                    float depth = Mathf.Abs(z - .011f);
                    if (side < .048f || side > .12f || above > .014f || depth > .038f) continue;
                    float score = side - .75f * above - .38f * depth;
                    if (score <= best) continue;
                    best = score;
                    ear = point;
                }
                return (ear, profile.Values.Select(sample => sample.point).ToArray());
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        private static Material SolidMaterial(string output, string id, Color color, bool unlit)
        {
            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")
                ?? throw new InvalidOperationException("Falta el shader del celular.");
            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, $"{output}/Materials/{id}.mat");
            return material;
        }

        private static NpcReactionSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<NpcReactionSettings>(SettingsPath);
            if (settings != null) return settings;
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            settings = ScriptableObject.CreateInstance<NpcReactionSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            return settings;
        }
    }
}
