using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Alarma.Networking.Editor
{
    // Ejecutable de Windows solo con la escena Boot, para probar la sala por Relay en computadoras separadas: una crea
    // la sala y las demás entran con el código. Se guarda en Build/PruebaRed (fuera de Git).
    internal static class NetworkTestBuild
    {
        private const string Output = "Build/PruebaRed/Alarma.exe";

        [MenuItem("Alarma/Red/Compilar prueba de red (Windows)")]
        private static void Build()
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { BootSceneBuilder.ScenePath },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            // Ventana (no pantalla completa) para poder abrir varias copias y ver el menú cómodo.
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.runInBackground = true; // la copia sin foco sigue conectada
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
                Debug.Log($"Alarma: prueba de red compilada en {Output} ({report.summary.totalSize / (1024 * 1024)} MB).");
            else Debug.LogError("Alarma: la prueba de red no compiló: " + report.summary.result);
        }
    }
}
