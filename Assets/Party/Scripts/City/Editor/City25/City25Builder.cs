using System;
using Alarma.AI.Editor;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Alarma.AI.CityLife;
using Alarma.AI.CityLife.Editor;
using Alarma.Core.Settings;
using Alarma.City.Playtest;
using Alarma.City.Playtest.Editor;
using Alarma.Police.Editor;

namespace Alarma.City.Editor
{
    // «Crear y probar juego»: prepara el kit y el suelo, arma la escena, la comprueba y entra en Play.
    // Si nada cambió desde la última preparación, abre la escena guardada directamente.
    public static class City25Builder
    {
        private const string Version = "ciudad25-255";
        private const float ActiveRadius = 420f, FarClip = 450f;
        private static bool building;

        [MenuItem("Alarma/Crear y probar juego", false, 0)]
        public static void BuildAndPlay()
        {
            if (building || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (ReportCompileFailure()) return;
            building = true;
            City25BuildRecovery recovery = null;
            try
            {
                if (PrefabStageUtility.GetCurrentPrefabStage() != null)
                {
                    StageUtility.GoToMainStage();
                    if (PrefabStageUtility.GetCurrentPrefabStage() != null) return;
                }
                ReviewSceneProtection.Capture();
                string stamp = Stamp();
                var ready = ReadReport();
                if (ready != null && ready.version == Version + "|" + stamp)
                {
                    EditorSceneManager.OpenScene(ready.scene, OpenSceneMode.Single);
                    SelectBuildScene(ready.scene);
                    StartPlay();
                    return;
                }
                Debug.Log($"Alarma: generando {Version}.");
                var fallback = ready ?? ReadReport(output: City25Paths.PreviousOutput) ?? ReadReport(output: City25Paths.LegacyOutput);
                recovery = new City25BuildRecovery(fallback?.scene);
                string output = recovery.Output;
                PrepareOutput(output);
                City25InterfaceAssets.Prepare();
                var stage = recovery.OpenStage();
                var map = City25Map.Create(output);
                EditorUtility.DisplayProgressBar(City25Paths.DisplayName, "Kit y suelo", .05f);
                var prefabs = City25Kit.Prepare(City25Kit.Manifest(), output);
                EditorUtility.DisplayProgressBar(City25Paths.DisplayName, "Protagonistas", .45f);
                var roles = City25Characters.Prepare(output);
                var appearances = CityHeistCast.Prepare(output);
                var cast = CityRocketboxCast.Prepare(output);
                var guards = cast.GuardUniforms.Select(uniform => GuardAssets.MakeGuard(output, uniform)).ToArray();
                var shoppers = cast.Shoppers;
                var city = City25Paths.Read<CityObjects>(City25Paths.Plan + "/city_objects.json");
                var ground = City25Paths.Read<GroundManifest>(City25Paths.Ground + "/ground.json");
                var world = City25World.Build(prefabs, city, ground);
                City25SurfaceLook.Install(output, world);
                EditorUtility.DisplayProgressBar(City25Paths.DisplayName, "Jugador, mapa y luz", .9f);
                var hideout = map.Places.FirstOrDefault(p => p.Category == "escondite") ?? throw new InvalidOperationException("El plano no tiene escondite.");
                var streamer = world.Root.AddComponent<CitySectorStreamer>();
                var settings = Settings();
                var hideoutModel = world.Places.Single(p => p.data.place.kind == "escondite").instance;
                // Camioneta negra de la banda en el garaje (cuatro puertas), con la persiana que se abre sola al manejarla.
                City25HideoutCar.Place(hideoutModel, output);
                var entrance = hideoutModel.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == "PlayerSpawn")
                    ?? throw new InvalidOperationException("El modelo de la guarida no tiene el marcador PlayerSpawn dentro del recibidor.");
                var rig = ReviewPlayerRig.Create(streamer, entrance.position, roles, FarClip, settings);
                rig.Character.UseRoleAppearances(appearances, CityHeistCast.WalkSpeed, CityHeistCast.SprintSpeed);
                rig.Player.transform.rotation = Quaternion.Euler(0f, entrance.eulerAngles.y, 0f);
                rig.Camera.ResetView(entrance.eulerAngles.y);
                streamer.Configure(rig.Player.transform, world.Sectors, ground.half, ActiveRadius);
                var (shops, shopDoors) = City25Shops.Build(output, world,
                    City25Paths.Read<ShopLayouts>(City25Paths.Shops + "/shop_layouts.json"), shoppers, cast.ShopUniforms);
                shops = shops.Concat(City25ServiceSites.Build(output, world, prefabs, shoppers, cast.ShopUniforms)).ToArray();
                var doors = new GameObject("Puertas").AddComponent<ReviewDoorInteraction>();
                foreach (var shop in shops) shop.Traffic.ConfigureBlocker(rig.Player.transform);
                int sentries = City25Security.Place(output, world, guards, cast.PoliceUniforms, shoppers);
                UseStationJail(rig, world.Places.Single(p => p.data.place.kind == "comisaria").instance);
                // Policía a pie (Task 19): prefab del agente y central que responde a las denuncias.
                var policeResponse = PoliceAssets.Install(output, cast.PoliceUniforms);
                // Cámaras de seguridad en los locales (Task 15): ven a quien lleva un arma en la mano y avisan.
                int cameras = City25Cameras.Place(world);
                // Alerta de cada local con cámaras: sigilo, sospecha, alarma, policía en camino y asalto.
                City25Alerts.Place(world);
                // Robo en los locales: cajas registradoras, vitrinas y cajas fuertes con su nota.
                // Bóveda del banco (reja con tarjeta o hackeo, puerta que solo abre la termita): antes del botín, para que el
                // banco se reponga con ella.
                City25BankVault.Install(world);
                var (registers, showcases, vaults) = City25Loot.Place(world);
                var life = City25Paths.Read<CityLife>(City25Paths.Plan + "/city_life.json");
                var signals = City25Life.Signals(life, world.Signals);
                City25Life.Pedestrians(output, life, signals, cast.Walkers, rig.Player.transform, shops, ShopperSettings(), world);
                City25Traffic.Build(output, signals, rig.Player.transform, cast.Civilians, shoppers, shoppers, world, policeResponse, cast.PoliceUniforms, cast.ShopUniforms);
                // Incluye todos los accesos preparados, también los de anexos y sectores distantes.
                var hinged = world.Root.GetComponentsInChildren<ShopDoor>(true).Union(shopDoors).ToArray();
                var sliding = world.Root.GetComponentsInChildren<ReviewSlidingDoor>(true);
                doors.Configure(rig.Input, rig.Player.transform, hinged, sliding);
                Debug.Log($"Alarma: {hinged.Length} puertas abatibles y {sliding.Length} accesos corredizos conectados al jugador.");
                var sun = ReviewPlayerRig.Lighting(180, 430);
                sun.color = new Color(1f, .95f, .86f);
                sun.intensity = 1.38f;
                sun.shadowStrength = .84f;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(.62f, .70f, .78f);
                RenderSettings.ambientEquatorColor = new Color(.46f, .52f, .57f);
                RenderSettings.ambientGroundColor = new Color(.27f, .30f, .32f);
                // Posproceso, cielo y objetos chicos que no se dibujan de lejos (más fluido).
                City25Look.Apply(rig.Camera.GetComponent<Camera>(), world);
                // Caras superpuestas en el mismo plano (losas, fachadas): se adelanta 1 cm la menor para que no parpadeen.
                Debug.Log(City25Paths.DisplayName + ": caras sin parpadeo corregidas: " + City25DepthFix.Apply(world, output));
                var ui = ReviewPlayerRig.CreateInterface(rig, streamer, doors, map, settings, "Personajes: Microsoft Rocketbox (MIT)");
                // Dinero de la banda: tienda en el tablero, guardado y cobro del botín al entrar a la guarida, y fianza.
                City25Economy.Place(hideoutModel, rig, ui);
                City25Route.Place(output, rig);
                // Menú de inicio con la ciudad de fondo (planos cerca de la guarida).
                City25MainMenu.Place(ui, rig, map, hideoutModel);
                // Sonido: disparos, alarmas, caja, pasos, interfaz, fondo de ciudad y música de persecución.
                City25Audio.Place();
                // Ajustes de dibujo que no cambian la imagen (sondas de luz sin hornear): medidos con PerformanceProbe.
                City25RenderBudget.Apply(stage, output);
                string acceptance = City25Acceptance.Validate(stage, world, city, rig.Player);
                File.WriteAllText(output + "/Acceptance.json", acceptance);
                string[] fuelNames = City25Acceptance.FuelNames(world);
                AssetDatabase.SaveAssets();
                var saved = recovery.SaveAndOpenStage(stage);
                var (stations, spaces) = City25Acceptance.ValidateFuelStations(saved, fuelNames);
                Debug.Log($"Alarma: escena guardada con {stations} gasolineras atendidas y {spaces} plazas de espera.");
                var record = new City25Record { complete = true, version = Version + "|" + stamp, scene = recovery.ScenePath, objects = world.Placed, sectors = world.Sectors.Length, places = map.Places.Length };
                recovery.Publish(JsonUtility.ToJson(record, true));
                SelectBuildScene(recovery.ScenePath);
                // La escena nueva ya está abierta y elegida: las ciudades anteriores sobran.
                int retired = recovery.RemoveOlderRevisions();
                if (retired > 0) Debug.Log($"Alarma: se retiraron {retired} ciudades anteriores para liberar espacio.");
                Debug.Log($"Alarma: ciudad de 1 × 1 km lista con {world.Placed} objetos en {world.Sectors.Length} sectores, {signals.Count} semáforos con ciclo, peatones en las aceras, autos con conductor, {shops.Length} locales con interior, {sentries} guardias y policías, {cameras} cámaras, {registers} cajas, {showcases} vitrinas, {vaults} cajas fuertes y {map.Places.Length} lugares en el mapa. Inicio en el escondite; M: mapa, Esc: menú.");
                StartPlay();
            }
            catch (Exception error)
            {
                string recovered = "No se reemplazó la ciudad guardada.";
                if (recovery != null)
                {
                    try { recovered = recovery.Restore(); }
                    catch (Exception restoreError)
                    {
                        Debug.LogException(restoreError);
                        recovered = "La ciudad anterior sigue guardada. Puedes abrir su escena desde Project.";
                    }
                }
                if (!(error is OperationCanceledException)) { Debug.LogException(error); EditorUtility.DisplayDialog(City25Paths.DisplayName + " interrumpida", error.Message + "\n\n" + recovered + "\nRevisa Console.", "Cerrar"); }
            }
            finally { building = false; EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("Alarma/Crear y probar juego", true)]
        private static bool CanBuild() => !building && !EditorApplication.isCompiling && !EditorApplication.isUpdating && !EditorApplication.isPlayingOrWillChangePlaymode;

        // Celda 01 de la comisaría: el arrestado queda de pie al lado del detenido, mirando la reja; al salir, frente a la puerta.
        private static void UseStationJail(ReviewPlayerRig.Parts rig, GameObject station)
        {
            Vector3 detainee = City25Kit.Part(station, "Detainee_01").position;
            Vector3 gate = City25Kit.Part(station, "CellThreshold_01").position;
            Vector3 side = Vector3.ProjectOnPlane(City25Kit.Part(station, "CellOpen_01").position - gate, Vector3.up).normalized;
            Vector3 cell = detainee + side * 1.2f;
            Vector3 facing = Vector3.ProjectOnPlane(gate - cell, Vector3.up);
            var threshold = City25Kit.Part(station, "CellThreshold_01");
            var door = station.GetComponentsInChildren<ReviewSlidingDoor>(true).Single(d => d.Gateway == threshold);
            rig.Life.UseJail(new Pose(cell, Quaternion.LookRotation(facing)), door, City25Kit.Part(station, "PatrolOrigin").position, rig.Loot);
        }

        // Los ajustes iniciales viven en Party/Data para que se puedan editar sin regenerar la ciudad.
        private static GameSettings Settings()
        {
            const string path = "Assets/Party/Data/GameSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(path);
            if (settings == null) { settings = ScriptableObject.CreateInstance<GameSettings>(); AssetDatabase.CreateAsset(settings, path); }
            return settings;
        }

        private static PedestrianSettings ShopperSettings()
        {
            const string path = "Assets/Party/Data/ShopperSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<PedestrianSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PedestrianSettings>();
                settings.PerDistrict = 4; settings.ShopperFraction = 1; settings.PopulationBudget = 16; settings.BrowseSeconds = 2.5f;
                settings.BuyChance = .8f;
                settings.ActivationRadius = 90; settings.DeactivationRadius = 140;
                AssetDatabase.CreateAsset(settings, path);
            }
            return settings;
        }

        private static City25Record ReadReport(string scene = null, string output = null)
        {
            string root = output ?? City25Paths.OutputForScene(scene) ?? City25Paths.Output;
            string revisions = root + "/Revisiones";
            var reports = new[] { root + "/BuildReport.json" }.AsEnumerable();
            if (Directory.Exists(revisions))
                reports = reports.Concat(Directory.EnumerateDirectories(revisions, "R_*")
                    .Select(folder => Path.Combine(folder, "BuildReport.json")));
            foreach (string report in reports.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc))
            {
                try
                {
                    var ready = JsonUtility.FromJson<City25Record>(File.ReadAllText(report));
                    if (ready != null && ready.complete && (scene == null || ready.scene == scene)
                        && City25Paths.OutputForScene(ready.scene) == root && File.Exists(ready.scene)) return ready;
                }
                catch (ArgumentException) { }
                catch (IOException) { }
            }
            return null;
        }

        private static void SelectBuildScene(string scene)
        {
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Any(entry => entry.path == scene)) return;
            for (int i = 0; i < scenes.Length; i++)
            {
                if (!City25Paths.IsCityScene(scenes[i].path)) continue;
                scenes[i] = new EditorBuildSettingsScene(scene, scenes[i].enabled);
                EditorBuildSettings.scenes = scenes;
                return;
            }
        }

        private static void PrepareOutput(string output)
        {
            foreach (string child in new[] { "Art", "Data", "Materials", "Controllers", "Prefabs", "Scenes" }) FlatMaterialLibrary.EnsureFolder(output + "/" + child);
        }

        [InitializeOnLoadMethod]
        private static void RegisterPlayReporter() => EditorApplication.playModeStateChanged += ReportSceneInPlay;

        private static void ReportSceneInPlay(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            string scene = SceneManager.GetActiveScene().path;
            if (!City25Paths.IsCityScene(scene)) return;
            string prepared = ReadReport(scene)?.version;
            string revision = prepared?.Split('|')[0];
            if (revision == Version) Debug.Log($"Alarma: jugando {revision}.");
            else Debug.LogWarning($"Alarma: jugando {revision ?? "una ciudad sin informe"}. Para probar {Version}, sal de Play y usa Alarma > Crear y probar juego.");
        }

        private static void StartPlay()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isCompiling || EditorApplication.isUpdating) { StartPlay(); return; }
                if (ReportCompileFailure()) return;
                EditorApplication.ExecuteMenuItem("Window/General/Game"); EditorApplication.EnterPlaymode();
            };
        }

        private static bool ReportCompileFailure()
        {
            if (!EditorUtility.scriptCompilationFailed) return false;
            Debug.LogWarning("Alarma: Unity todavía tiene errores de compilación. Revisa el primer error CS de Console. " +
                "Si acabas de corregir los archivos, usa Assets > Refresh y espera a que termine la compilación antes de volver a intentar.");
            return true;
        }

        // Cambia cuando se regenera el plano, el kit, el suelo o el mapa: entonces hay que preparar de nuevo.
        private static string Stamp() => string.Join(",", new[]
        {
            City25Paths.Plan + "/city_objects.json", City25Paths.Plan + "/city_plan.json", City25Paths.Plan + "/city_life.json", City25Paths.Plan + "/city_traffic.json", City25Paths.Kit + "/kit.json", City25Paths.Kit + "/street_kit.json", City25Paths.Kit + "/district_kit.json", City25Paths.Vehicles + "/vehicle_materials.json", City25Paths.Shops + "/shop_layouts.json", City25Paths.Shops + "/hideout_materials.json", City25Paths.Shops + "/service_materials.json", City25Paths.Ground + "/ground.json", City25Paths.MapData + "/map_places.json",
            "Assets/Party/Data/Items/item_actions.json", // animaciones y datos de uso de los objetos (ItemActionAssets)
            City25Paths.Shops + "/station_materials.json",
            City25UpperShops.PlanPath, City25UpperShops.PalettePath, City25RetailStock.PlanPath, City25RetailStock.PalettePath,
            City25Products.RetailCatalogPath, City25Products.HandPoses,
            City25SurfaceLook.WorldManifest, City25SurfaceLook.CivilManifest,
            "Assets/Party/Data/NPC/Guardias.asset", "Assets/Party/Data/Police/Policia.asset", City25Paths.Finishes,
            Alarma.AI.Reactions.PhoneCapture.Path, Alarma.AI.CityLife.FaceCapture.Path,
            "Assets/Party/Art/Props/ShopObjects/catalog.json",
            "Assets/Party/Scripts/City/Editor/City25/City25Products.cs",
            ActionClips + "/item_action_clips.json"      // clips de cuerpo para usar objetos (ItemActionAnimatorAssets)
        }.Select(ContentHash).Concat(Directory.GetFiles(City25Paths.Shops, "Local_*.fbx").Concat(Directory.GetFiles(City25Paths.Shops, "Atencion_*.fbx")).Concat(Directory.GetFiles(ActionClips, "*.fbx"))
            .Concat(Directory.GetFiles("Assets/Party/Art/Props/ShopObjects", "*.fbx"))
            .Concat(Directory.GetFiles(City25Paths.Vehicles + "/Fuel", "*.fbx"))
            .Concat(Directory.GetFiles(City25Paths.Ground, "*.fbx")).Concat(Directory.GetFiles(City25Paths.Navigation, "*.png"))
            .Concat(Directory.GetFiles(City25SurfaceLook.Root, "*.png")).Append(City25Paths.Weapons + "/Weapon_Pistol.fbx")
            .Concat(Directory.GetFiles(City25Paths.Details, "*.fbx"))
            .Append(City25Paths.Shops + "/" + City25Office.ModelId + ".fbx")
            .OrderBy(path => path, StringComparer.Ordinal).Select(ModelHash)).Concat(RigScripts.SelectMany(folder => Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
            .OrderBy(path => path, StringComparer.Ordinal).Select(ContentHash))
            .Concat(Directory.GetFiles("Assets/Party/Data/ShopAnimations", "*.asset").OrderBy(path => path, StringComparer.Ordinal).Select(ContentHash))
            .Concat(City25Characters.Inputs.Concat(CityHeistCast.Inputs).Select(ModelHash))
            .Concat(CityRocketboxCast.Inputs.Where(File.Exists).Select(ModelHash))
            .Concat(City25Masks.Inputs.Where(File.Exists).Select(ModelHash)));

        // El código de los componentes que el constructor arma y guarda en la escena (jugador, inventario e interfaz):
        // si cambia, la escena guardada queda vieja y hay que prepararla otra vez.
        private static readonly string[] RigScripts = { "Assets/Party/Scripts/Player", "Assets/Party/Scripts/UI", "Assets/Party/Scripts/City/PlaytestR7", "Assets/Party/Scripts/City/Editor/PlaytestR7", "Assets/Party/Scripts/City/Editor/City25", "Assets/Party/Scripts/Animation",
                                                            "Assets/Party/Scripts/AI/Reactions", "Assets/Party/Scripts/AI/Editor", "Assets/Party/Scripts/AI/CityLifeR5", "Assets/Party/Scripts/AI/Street", "Assets/Party/Scripts/AI/Security", "Assets/Party/Scripts/AI/Pathing", "Assets/Party/Scripts/Police" };
        private const string ActionClips = "Assets/Party/Art/Characters/Animations";

        private static string ModelHash(string path)
        {
            using (var model = File.OpenRead(path))
            using (var algorithm = SHA256.Create())
                return BitConverter.ToString(algorithm.ComputeHash(model)).Replace("-", string.Empty);
        }

        // Las fechas cambian al clonar Git; el contenido permite reutilizar la escena respaldada en otro equipo.
        private static string ContentHash(string path)
        {
            using (var algorithm = SHA256.Create())
                return BitConverter.ToString(algorithm.ComputeHash(Encoding.UTF8.GetBytes(
                    File.ReadAllText(path).Replace("\r\n", "\n")))).Replace("-", string.Empty);
        }
    }
}
