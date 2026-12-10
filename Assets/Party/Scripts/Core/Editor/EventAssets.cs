using System.IO;
using UnityEditor;
using UnityEngine;
using Alarma.Core.Events;
using Alarma.Core.Sets;
using Alarma.Core.Settings;

namespace Alarma.Core.Editor
{
    // Canales de eventos y conjuntos compartidos (Data/Events): los crea una vez y todos los sistemas usan el mismo asset.
    public static class EventAssets
    {
        private const string Folder = "Assets/Party/Data/Events/";

        // Denuncias de los testigos: las oyen el aviso en pantalla y la central de policía.
        public static CrimeReportChannel CrimeReports() => LoadOrCreate<CrimeReportChannel>("Denuncias");

        // Ruido de disparos y estallidos: lo avisan las armas y lo oyen los civiles (y más adelante guardias y alerta).
        public static CameraSightingChannel CameraSightings() => LoadOrCreate<CameraSightingChannel>("Camaras");

        public static NoiseChannel Noise() => LoadOrCreate<NoiseChannel>("Ruido");

        public static IntimidationChannel Intimidations() => LoadOrCreate<IntimidationChannel>("Intimidaciones");

        // Respuesta policial: cuenta regresiva, llegada y retirada.
        public static PoliceResponseChannel PoliceResponse() => LoadOrCreate<PoliceResponseChannel>("RespuestaPolicial");

        // Alerta de los locales: nivel y sospecha; la oyen el medidor en pantalla y la alarma.
        public static AlertChannel Alerts() => LoadOrCreate<AlertChannel>("Alerta");

        // A quiénes puede buscar la policía (los jugadores se anotan solos).
        public static SuspectSet Suspects() => LoadOrCreate<SuspectSet>("Sospechosos");

        // Estrellas de búsqueda: las sube WantedTracker y las leen la central y la interfaz.
        public static WantedLevelChannel Wanted() => LoadOrCreate<WantedLevelChannel>("NivelDeBusqueda");
        // Atraco exitoso: lo publica el reducidor de la guarida al cobrar; lo oyen la interfaz y la misión.
        public static HeistCompletedChannel HeistCompleted() => LoadOrCreate<HeistCompletedChannel>("AtracoExitoso");
        // Notoriedad de la banda: la suben los atracos exitosos y la leen la central, los locales, el reducidor y la interfaz.
        public static Notoriety Notoriety() => LoadOrCreate<Notoriety>("Notoriedad");
        public static PoliceSearchChannel PoliceSearch() => LoadOrCreate<PoliceSearchChannel>("ZonaDeBusqueda");
        // Destino marcado en el mapa grande y recorrido de la guía.
        public static RouteChannel Route() => LoadOrCreate<RouteChannel>("RutaDelMapa");

        // Policías y patrullas en servicio que se marcan en el minimapa y el mapa.
        public static RadarContactSet Radar() => LoadOrCreate<RadarContactSet>("Radar");

        // Vidas de guardias y policías que la interfaz dibuja sobre sus cabezas.
        public static HealthBarSet HealthBars() => LoadOrCreate<HealthBarSet>("BarrasDeVida");

        // Dificultad elegida y sus tres niveles (Data/Dificultad). Los valores se pueden ajustar en cada asset.
        public static DifficultySelection Difficulty()
        {
            const string folder = "Assets/Party/Data/Dificultad/";
            var selection = AssetDatabase.LoadAssetAtPath<DifficultySelection>(folder + "Dificultad.asset");
            if (selection != null && selection.Current != null) return selection;
            Directory.CreateDirectory(folder);
            DifficultyLevel Level(string file, string title, string text, float damage, float delay, float officers, float warn, float compliance, float reward)
            {
                var level = AssetDatabase.LoadAssetAtPath<DifficultyLevel>(folder + file + ".asset");
                if (level != null) return level;
                level = ScriptableObject.CreateInstance<DifficultyLevel>();
                level.Configure(title, text, damage, delay, officers, warn, compliance, reward);
                AssetDatabase.CreateAsset(level, folder + file + ".asset");
                return level;
            }
            var levels = new[]
            {
                Level("Facil", "Fácil", "Para aprender: recibes la mitad de daño, la policía tarda más, manda menos agentes y te da más tiempo para rendirte.", .5f, 6f, .6f, 1.6f, 10f, 1f),
                Level("Normal", "Normal", "La experiencia pensada: guardias y policías peligrosos pero justos.", .8f, 1.5f, 1f, 1f, 6f, 1f),
                Level("Dificil", "Difícil", "Para expertos: más daño, la policía sale al instante y en mayor número, y los guardias se rinden menos. El reducidor paga un 25 % más.", 1.25f, 0f, 1.4f, .7f, 3f, 1.25f),
            };
            if (selection == null)
            {
                selection = ScriptableObject.CreateInstance<DifficultySelection>();
                AssetDatabase.CreateAsset(selection, folder + "Dificultad.asset");
            }
            selection.Configure(levels, 1);
            EditorUtility.SetDirty(selection);
            AssetDatabase.SaveAssets();
            return selection;
        }

        private static T LoadOrCreate<T>(string name) where T : ScriptableObject
        {
            string path = Folder + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
