using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Alarma.City.Editor
{
    // Genera en una ruta propia. El informe cambia solo después de guardar la escena nueva.
    internal sealed class City25BuildRecovery
    {
        private const string RecoveryRoot = "Library/Alarma/City25Recovery";
        private readonly string revision = Guid.NewGuid().ToString("N");
        private readonly SceneSetup[] previousScenes;
        private readonly string fallbackScene;
        private readonly bool previousHasContent;
        private bool stageStarted;
        private bool publishedMainReport;
        public string Output => City25Paths.Revisions + "/R_" + revision;
        public string ScenePath => Output + City25Paths.SceneSuffix;
        public bool Published { get; private set; }

        public City25BuildRecovery(string lastCity)
        {
            previousScenes = EditorSceneManager.GetSceneManagerSetup();
            previousHasContent = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Any(scene => scene.isLoaded && scene.rootCount > 0);
            fallbackScene = City25Paths.IsCityScene(lastCity) && File.Exists(lastCity) ? lastCity : City25Paths.Scene;
        }

        public Scene OpenStage()
        {
            stageStarted = true;
            // Las colisiones de la ciudad anterior no deben participar en la validación.
            var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!stage.IsValid() || !stage.isLoaded
                || SceneManager.GetActiveScene() != stage && !SceneManager.SetActiveScene(stage))
                throw new IOException("No se pudo activar la escena de preparación.");
            return stage;
        }

        public Scene SaveAndOpenStage(Scene stage)
        {
            // Importar la copia antes de abrirla evita que Unity trate su escritura como una edición externa.
            if (!EditorSceneManager.SaveScene(stage, ScenePath, saveAsCopy: true))
                throw new IOException("No se pudo guardar la escena de la ciudad.");
            AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceSynchronousImport);
            var saved = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!saved.IsValid() || !saved.isLoaded || saved.path != ScenePath
                || !saved.GetRootGameObjects().Any(root => root.GetComponentInChildren<Camera>() != null))
                throw new IOException("La copia guardada no cargó una escena con cámara.");
            return saved;
        }

        public void Publish(string report)
        {
            if (!stageStarted || !File.Exists(ScenePath) || !File.Exists(ScenePath + ".meta"))
                throw new IOException("La escena nueva debe estar guardada e importada antes de publicar.");
            Directory.CreateDirectory(RecoveryRoot);
            string temporary = Path.Combine(RecoveryRoot, revision + ".json.tmp");
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
                writer.Write(report);
            try
            {
                if (File.Exists(City25Paths.Report)) File.Replace(temporary, City25Paths.Report, null);
                else File.Move(temporary, City25Paths.Report);
                publishedMainReport = true;
            }
            catch (IOException error)
            {
                // Un informe bloqueado no invalida una escena que ya se guardó y abrió con cámara.
                File.WriteAllText(Output + "/BuildReport.json", report);
                Debug.LogWarning("Alarma: se usará el informe de la revisión nueva. No se pudo actualizar "
                    + City25Paths.Report + ": " + error.Message);
            }
            Published = true;
        }

        // Después de publicar, retira las ciudades anteriores: cada una ocupa unos 270 MB y 34 acumuladas llegaron a
        // 6 GB. Se conservan la nueva, las que figuran en Build Settings y las que .gitignore exceptúa (están en Git).
        // Devuelve cuántas borró; si alguna no se puede borrar queda en disco y solo se avisa.
        public int RemoveOlderRevisions()
        {
            if (!Published || !publishedMainReport || !Directory.Exists(City25Paths.Revisions)) return 0;
            var keep = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal) { "R_" + revision };
            foreach (var entry in EditorBuildSettings.scenes) Keep(keep, entry.path);
            if (File.Exists(".gitignore"))
                foreach (string line in File.ReadAllLines(".gitignore"))
                    if (line.StartsWith("!", StringComparison.Ordinal)) Keep(keep, line);
            int removed = 0;
            foreach (string folder in Directory.GetDirectories(City25Paths.Revisions, "R_*"))
            {
                string name = Path.GetFileName(folder);
                // Solo carpetas con el nombre que genera esta clase y que no sean enlaces a otro lugar.
                if (keep.Contains(name) || name.Length != 34 || !Guid.TryParseExact(name.Substring(2), "N", out _)
                    || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) continue;
                if (AssetDatabase.DeleteAsset(City25Paths.Revisions + "/" + name)) removed++;
                else Debug.LogWarning("No se pudo retirar la ciudad anterior " + name + "; queda en disco.");
            }
            return removed;
        }

        private static void Keep(System.Collections.Generic.HashSet<string> keep, string text)
        {
            const string marker = "Revisiones/R_";
            int at = text == null ? -1 : text.IndexOf(marker, StringComparison.Ordinal);
            if (at >= 0 && text.Length >= at + marker.Length + 32) keep.Add("R_" + text.Substring(at + marker.Length, 32));
        }

        public string Restore()
        {
            if (Published) return "La ciudad nueva ya quedó guardada.";
            string result = "La ciudad guardada se conserva en " + fallbackScene + ".";
            if (stageStarted || !previousHasContent && File.Exists(fallbackScene))
            {
                bool validSetup = previousScenes.Any(s => s.isLoaded && s.isActive)
                    && previousScenes.All(s => !string.IsNullOrEmpty(s.path) && File.Exists(s.path));
                if (validSetup && (previousHasContent || !File.Exists(fallbackScene)))
                    EditorSceneManager.RestoreSceneManagerSetup(previousScenes);
                else if (File.Exists(fallbackScene))
                    EditorSceneManager.OpenScene(fallbackScene, OpenSceneMode.Single);
                else
                    return "La preparación incompleta se conserva en " + Output + ".";
                result = "Se volvió a abrir la escena anterior.";
            }

            // El editor puede bloquear la limpieza. Solo se intenta retirar esta revisión fallida.
            string full = Path.GetFullPath(Output);
            if (!string.Equals(Path.GetDirectoryName(full), Path.GetFullPath(City25Paths.Revisions), StringComparison.OrdinalIgnoreCase)
                || Path.GetFileName(full) != "R_" + revision)
                throw new IOException("Ruta de preparación inesperada: " + Output);
            if (Directory.Exists(full) && ((File.GetAttributes(full) & FileAttributes.ReparsePoint) != 0
                || !AssetDatabase.DeleteAsset(Output)))
                Debug.LogWarning("La ciudad anterior está disponible. La preparación incompleta quedó en " + Output + ".");
            return result;
        }
    }
}
