using System.IO;
using System.Linq;
using Alarma.UI.Lobby;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Alarma.Networking.Editor
{
    // Arma la escena Boot de Task 02: NetworkManager con Unity Transport, jugador de prueba (cápsula), menú Crear /
    // Unirse y la raíz de composición que conecta el menú con la sala por Relay. Se puede rehacer cuando haga falta.
    internal static class BootSceneBuilder
    {
        internal const string ScenePath = "Assets/Party/Scenes/Boot.unity";
        private const string PawnPath = "Assets/Party/Prefabs/Red/JugadorPrueba.prefab";

        [MenuItem("Alarma/Red/Crear escena Boot")]
        private static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var pawn = BuildPawn();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var camera = new GameObject("Cámara") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.transform.SetPositionAndRotation(new Vector3(0f, 9f, -11f), Quaternion.Euler(38f, 0f, 0f));
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Piso";
            floor.transform.localScale = new Vector3(3f, 1f, 3f);

            var managerObject = new GameObject("NetworkManager");
            var transport = managerObject.AddComponent<UnityTransport>();
            var manager = managerObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = pawn };
            manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = pawn });

            _ = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var menuObject = new GameObject("Menú en línea");
            var menu = menuObject.AddComponent<SessionMenu>();
            var bootstrap = new GameObject("Arranque de red").AddComponent<NetworkBootstrap>();
            var serialized = new SerializedObject(bootstrap);
            serialized.FindProperty("menu").objectReferenceValue = menu;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild(ScenePath);
            Debug.Log("Alarma: escena Boot lista en " + ScenePath + " (NetworkManager, jugador de prueba y menú Crear / Unirse).");
        }

        private static GameObject BuildPawn()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PawnPath));
            var root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            root.name = "JugadorPrueba";
            root.AddComponent<NetworkObject>();
            var sync = root.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Owner; // el movimiento lo manda su dueño
            var pawn = root.AddComponent<TestPawn>();
            var serialized = new SerializedObject(pawn);
            serialized.FindProperty("body").objectReferenceValue = root.GetComponent<Renderer>();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PawnPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void AddToBuild(string path)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
