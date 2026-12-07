using System.IO;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.AI.Security;
using Alarma.Core.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Alarma.AI.Editor
{
    // Herramienta del editor para revisar la pose de puesto del guardia sin regenerar la ciudad: toma el uniforme ya
    // generado, le calcula las poses con NativeNpcGestures y guarda capturas desde varios ángulos (reposo base y pose
    // de puesto). Se lanza dejando en Library/Alarma/guardpose.request la ruta del prefab del uniforme.
    [InitializeOnLoad]
    public static class GuardPoseCapture
    {
        private const string Request = "Library/Alarma/guardpose.request";
        private const string Output = "Library/Alarma/GuardPose";
        private const int Size = 768;
        private static double nextPoll;

        static GuardPoseCapture() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            AssetDatabase.Refresh(); // compila primero lo que haya cambiado
            if (EditorApplication.isCompiling) return;
            string path = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            try { Capture(path); }
            catch (System.Exception error) { File.WriteAllText(Output + "/error.txt", error.ToString()); }
        }

        private static void Capture(string uniformPath)
        {
            Directory.CreateDirectory(Output);
            foreach (var old in Directory.GetFiles(Output)) File.Delete(old);
            var uniform = AssetDatabase.LoadAssetAtPath<GameObject>(uniformPath)
                          ?? throw new FileNotFoundException("No hay uniforme en " + uniformPath);
            var scene = EditorSceneManager.NewPreviewScene();
            var texture = new RenderTexture(Size, Size, 24) { antiAliasing = 4 };
            try
            {
                var body = Object.Instantiate(uniform);
                SceneManager.MoveGameObjectToScene(body, scene);
                body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Light(scene, new Vector3(35f, 160f, 0f), 1.25f);
                Light(scene, new Vector3(20f, -30f, 0f), .55f);
                var avatar = body.GetComponentInChildren<Animator>(true);
                var motion = body.GetComponent<CivilianLocomotion>();
                var vest = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Frente de vigilancia");
                var camera = new GameObject("Cámara").AddComponent<Camera>();
                SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.scene = scene;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.55f, .6f, .66f);
                camera.fieldOfView = 30f;
                camera.targetTexture = texture;

                if (vest == null) // uniforme de policía: solo el reposo, desde tres lados
                {
                    motion.SampleIdle();
                    var officerClearance = body.AddComponent<ArmBodyClearance>();
                    officerClearance.Configure(avatar, TorsoVertices.Gather(avatar));
                    Report(motion, officerClearance);
                    motion.SampleIdle();
                    officerClearance.Resolve();
                    Bake(body, scene);
                    Shoot(camera, texture, "calentar", new Vector3(0f, 1.15f, 3.2f), 1.05f);
                    Shoot(camera, texture, "reposo_frente", new Vector3(0f, 1.15f, 3.2f), 1.05f);
                    Shoot(camera, texture, "reposo_tres_cuartos", new Vector3(2.1f, 1.3f, 2.4f), 1.1f);
                    Shoot(camera, texture, "reposo_costado", new Vector3(3.2f, 1.2f, 0f), 1.05f);
                    return;
                }
                motion.SampleIdle();
                var inHand = GuardAssets.MakeBatons(body.transform, uniform.name, out var onBelt);
                var clearance = body.AddComponent<ArmBodyClearance>();
                clearance.Configure(avatar, TorsoVertices.Gather(avatar));
                var poses = NativeNpcGestures.CreateGuard(avatar, motion, .45f, clearance, GuardAssets.Handle(onBelt), inHand);
                Report(motion, clearance);
                motion.SampleIdle();
                var baked = Bake(body, scene);
                Shoot(camera, texture, "calentar", new Vector3(0f, 1.15f, 3.2f), 1.05f); // el primer render sale vacío
                Shoot(camera, texture, "reposo_frente", new Vector3(0f, 1.15f, 3.2f), 1.05f);
                Object.DestroyImmediate(baked);
                motion.Sample(poses[(int)GuardPose.Quieto], 0f);
                Bake(body, scene);
                Shoot(camera, texture, "puesto_frente", new Vector3(0f, 1.15f, 3.2f), 1.05f);
                Shoot(camera, texture, "puesto_tres_cuartos", new Vector3(2.1f, 1.3f, 2.4f), 1.1f);
                Shoot(camera, texture, "puesto_costado", new Vector3(3.2f, 1.2f, 0f), 1.05f);
                Shoot(camera, texture, "puesto_atras", new Vector3(-.8f, 1.3f, -3.1f), 1.1f);
                Shoot(camera, texture, "puesto_brazos_cerca", new Vector3(.55f, 1.25f, 1.25f), 1.12f);
                Shoot(camera, texture, "puesto_desde_arriba", new Vector3(0f, 2.9f, 1.3f), 1.0f);
                // Desenfundar en cuatro momentos; la porra cambia del cinturón a la mano en GuardBody.GrabAt.
                foreach (float phase in new[] { .25f, .5f, .75f, 1f })
                {
                    Object.DestroyImmediate(scene.GetRootGameObjects().First(root => root.name == "Horneado"));
                    foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.enabled = true;
                    motion.Sample(poses[(int)GuardPose.Desenfundar], phase);
                    clearance.Resolve();
                    inHand.gameObject.SetActive(phase >= GuardBody.GrabAt);
                    onBelt.gameObject.SetActive(phase < GuardBody.GrabAt);
                    Bake(body, scene);
                    Shoot(camera, texture, $"desenfundar_{phase * 100f:0}", new Vector3(1.6f, 1.35f, 2.6f), 1.05f);
                }
                // Con la porra en la mano: correr y golpear.
                var sprint = (CivilianLocomotion.Clip)new SerializedObject(new SerializedObject(motion).FindProperty("clips").objectReferenceValue)
                    .FindProperty("sprint").boxedValue;
                foreach (var (name, clip, phase) in new[] { ("correr_0", sprint, 0f), ("correr_50", sprint, .5f),
                             ("golpe_35", poses[(int)GuardPose.Golpear], .35f), ("golpe_50", poses[(int)GuardPose.Golpear], .5f) })
                {
                    Object.DestroyImmediate(scene.GetRootGameObjects().First(root => root.name == "Horneado"));
                    foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.enabled = true;
                    motion.Sample(clip, phase);
                    clearance.Resolve();
                    Bake(body, scene);
                    Shoot(camera, texture, name, new Vector3(2.4f, 1.35f, 1.6f), 1.05f);
                }
            }
            finally
            {
                texture.Release();
                Object.DestroyImmediate(texture);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // Cuánto entran los brazos en el tronco al caminar y correr, antes y después de la corrección de cada cuadro.
        private static void Report(CivilianLocomotion motion, ArmBodyClearance clearance)
        {
            var clips = new SerializedObject(new SerializedObject(motion).FindProperty("clips").objectReferenceValue);
            var lines = new System.Collections.Generic.List<string>();
            foreach (var (name, field) in new[] { ("reposo", "idle"), ("caminar", "walk"), ("correr", "sprint") })
            {
                var clip = (CivilianLocomotion.Clip)clips.FindProperty(field).boxedValue;
                float before = float.NegativeInfinity, after = float.NegativeInfinity;
                for (int i = 0; i < 24; i++)
                {
                    motion.Sample(clip, i / 23f);
                    before = Mathf.Max(before, clearance.Depth());
                    clearance.Resolve();
                    after = Mathf.Max(after, clearance.Depth());
                }
                lines.Add($"{name}: entra {Mathf.Max(0f, before) * 100f:0.0} cm sin corregir, {Mathf.Max(0f, after) * 100f:0.0} cm corregido");
            }
            File.WriteAllLines(Output + "/choques.txt", lines);
        }

        // En una escena de vista previa la piel no se recalcula con la pose: se hornea cada malla en su pose actual.
        private static GameObject Bake(GameObject body, Scene scene)
        {
            var holder = new GameObject("Horneado");
            SceneManager.MoveGameObjectToScene(holder, scene);
            foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                var copy = new GameObject(skin.name);
                copy.transform.SetParent(holder.transform, false);
                copy.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                copy.AddComponent<MeshFilter>().sharedMesh = mesh;
                copy.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                skin.enabled = false;
            }
            return holder;
        }

        private static void Light(Scene scene, Vector3 euler, float intensity)
        {
            var light = new GameObject("Luz").AddComponent<Light>();
            SceneManager.MoveGameObjectToScene(light.gameObject, scene);
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.transform.rotation = Quaternion.Euler(euler);
        }

        private static void Shoot(Camera camera, RenderTexture texture, string name, Vector3 position, float lookHeight)
        {
            camera.transform.position = position;
            camera.transform.LookAt(new Vector3(0f, lookHeight, 0f));
            var request = new RenderPipeline.StandardRequest { destination = texture };
            if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
            else camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            if (name != "calentar") File.WriteAllBytes($"{Output}/{name}.png", image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }
    }
}
