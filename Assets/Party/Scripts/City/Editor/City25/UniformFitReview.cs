using System.IO;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Herramienta del editor para revisar el uniforme sin regenerar la ciudad: viste de nuevo el cuerpo base generado
    // con CityServiceUniform (código actual) en una carpeta de revisión y pide a GuardPoseCapture las capturas.
    // Se lanza dejando en Library/Alarma/uniformfit.request tres líneas: cuerpo base, uniforme de referencia (de él se
    // toma el material de la ropa) y «seguridad», «patrulla» o «tactico».
    [InitializeOnLoad]
    public static class UniformFitReview
    {
        private const string Request = "Library/Alarma/uniformfit.request";
        private const string CaptureRequest = "Library/Alarma/guardpose.request";
        private const string Folder = "Assets/Party/Generated/RevisionUniforme";
        private static double nextPoll;

        static UniformFitReview() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            AssetDatabase.Refresh();
            if (EditorApplication.isCompiling) return;
            var lines = File.ReadAllLines(Request);
            File.Delete(Request);
            try { File.WriteAllText(CaptureRequest, Build(lines[0].Trim(), lines[1].Trim(), lines[2].Trim())); }
            catch (System.Exception error)
            {
                Directory.CreateDirectory("Library/Alarma/GuardPose");
                File.WriteAllText("Library/Alarma/GuardPose/error.txt", error.ToString());
            }
        }

        private static string Build(string basePath, string referencePath, string role)
        {
            AssetDatabase.DeleteAsset(Folder); // cada revisión parte de cero: reusar las mallas dejaba el uniforme vacío
            foreach (var sub in new[] { Folder, Folder + "/Materials", Folder + "/Prefabs" })
                if (!AssetDatabase.IsValidFolder(sub))
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(sub).Replace('\\', '/'), Path.GetFileName(sub));
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(basePath) ?? throw new FileNotFoundException(basePath);
            var reference = AssetDatabase.LoadAssetAtPath<GameObject>(referencePath) ?? throw new FileNotFoundException(referencePath);
            var body = (GameObject)PrefabUtility.InstantiatePrefab(source);
            body.name = "Revision_" + role;
            try
            {
                var skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
                CityRenderpeoplePilot.Dress(skin, reference.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial);
                bool police = role != "seguridad";
                CityServiceUniform.Fit(body, skin, Folder, police, glasses: !police, tactical: role == "tactico");
                string path = $"{Folder}/Prefabs/{body.name}.prefab";
                PrefabUtility.SaveAsPrefabAsset(body, path);
                return path;
            }
            finally { Object.DestroyImmediate(body); }
        }
    }
}
