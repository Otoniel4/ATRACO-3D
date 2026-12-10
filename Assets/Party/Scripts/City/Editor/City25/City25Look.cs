using System.Linq;
using Alarma.AI.CityLife.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Alarma.City.Editor
{
    // Aspecto de la ciudad: posproceso (tono, brillo, color), cielo y objetos chicos que dejan de dibujarse de lejos.
    // El perfil y el cielo son assets en Party/Data/Graphics: se crean una vez y Alain puede retocarlos en el Inspector
    // sin regenerar la ciudad (no se pisan si ya existen).
    internal static class City25Look
    {
        private const string Folder = "Assets/Party/Data/Graphics";
        private const string ProfilePath = Folder + "/AspectoCiudad.asset";
        private const string SkyPath = Folder + "/CieloCiudad.mat";
        // Fracción de la altura de pantalla bajo la cual un objeto chico ya no se dibuja (un hidrante desaparece a ~60 m).
        private const float DetailCull = .015f;
        // Más chico que esto (m): no proyecta sombra (hidrantes, buzones, papeleras, bolardos).
        private const float NoShadowSize = 1.3f;
        // Más grande que esto (m): edificio o lugar, siempre se dibuja.
        private const float DetailMaxSize = 12f;
        public static readonly Color Haze = new Color(.70f, .79f, .86f);

        public static void Apply(Camera camera, City25World.Result world)
        {
            FlatMaterialLibrary.EnsureFolder(Folder);
            var volume = new GameObject("Aspecto (posproceso)").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            RenderSettings.skybox = Sky();
            RenderSettings.fogColor = Haze;
            camera.clearFlags = CameraClearFlags.Skybox;
            int culled = 0, unshadowed = 0;
            foreach (var sector in world.Sectors)
                foreach (Transform item in sector.Root.transform)
                    Detail(item.gameObject, ref culled, ref unshadowed);
            Debug.Log($"Aspecto: posproceso y cielo listos; {culled} objetos chicos se ocultan de lejos y {unshadowed} no proyectan sombra.");
        }

        private static void Detail(GameObject item, ref int culled, ref int unshadowed)
        {
            // Autos y piezas que se mueven tienen su propia gestión.
            if (item.GetComponentInChildren<Rigidbody>(true) != null || item.GetComponent<LODGroup>() != null) return;
            var renderers = item.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer).ToArray();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (size > DetailMaxSize) return;
            var group = item.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(DetailCull, renderers) });
            group.RecalculateBounds();
            culled++;
            if (size >= NoShadowSize) return;
            foreach (var r in renderers) r.shadowCastingMode = ShadowCastingMode.Off;
            unshadowed++;
        }

        private static VolumeProfile Profile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            // Tono de cine que no quema los blancos de las fachadas.
            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);
            // Brillo suave en vidrios, luces y vitrinas.
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(.35f);
            bloom.scatter.Override(.6f);
            // Colores planos más vivos y algo de contraste: el estilo low-poly se ve menos lavado.
            var color = profile.Add<ColorAdjustments>();
            color.postExposure.Override(.15f);
            color.contrast.Override(12f);
            color.saturation.Override(18f);
            var white = profile.Add<WhiteBalance>();
            white.temperature.Override(6f);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(.18f);
            vignette.smoothness.Override(.45f);
            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static Material Sky()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            if (sky != null) return sky;
            sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", .035f);
            sky.SetFloat("_AtmosphereThickness", .85f);
            sky.SetColor("_SkyTint", new Color(.46f, .62f, .86f));
            // El suelo del cielo igual a la niebla: sin la franja marrón bajo el horizonte.
            sky.SetColor("_GroundColor", Haze);
            sky.SetFloat("_Exposure", 1.15f);
            AssetDatabase.CreateAsset(sky, SkyPath);
            return sky;
        }
    }
}
