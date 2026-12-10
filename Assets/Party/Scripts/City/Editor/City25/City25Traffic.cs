using System;
using System.Collections.Generic;
using System.Linq;
using Alarma.Police;
using Alarma.Police.Editor;
using Alarma.Core.Editor;
using Alarma.AI.CityLife;
using UnityEditor;
using UnityEngine;
using Alarma.Traffic;
using Alarma.Vehicles;

namespace Alarma.City.Editor
{
    // Tráfico: red de carriles desde city_traffic.json y autos con conductor que comparten el reloj de los semáforos.
    internal static class City25Traffic
    {
        internal const int VehicleLayer = 28;

        private const int DriversPerModel = 3; // cada modelo sale con varios conductores distintos

        public static TrafficPopulation Build(string folder, TrafficSignalNetwork signals, Transform observer, GameObject[] civilians,
            PedestrianActor[] driversOnFoot, PedestrianActor[] staffTemplates, City25World.Result world,
            GameObject police, GameObject[] policeUniforms, CityBusinessUniforms wardrobe)
        {
            var data = City25Paths.Read<CityTraffic>(City25Paths.Plan + "/city_traffic.json");
            var links = new List<(Vector2[], int[], int, int, int, float)>(data.links.Length);
            foreach (var l in data.links)
            {
                var path = new Vector2[l.points.Length / 2];
                for (int i = 0; i < path.Length; i++) path[i] = new Vector2(l.points[2 * i], l.points[2 * i + 1]);
                if (path.Length < 2 || l.next.Length == 0) throw new InvalidOperationException("Hay un carril sin recorrido o sin salida en city_traffic.json.");
                if (l.signal >= signals.Count) throw new InvalidOperationException("Un carril apunta a un semáforo que no existe.");
                links.Add((path, l.next, l.control, l.signal, l.axis, l.speed));
            }
            var network = ScriptableObject.CreateInstance<RoadNetwork>();
            network.Build(links);
            AssetDatabase.CreateAsset(network, folder + "/Data/RoadNetwork.asset");
            var cars = City25Kit.Cars.SelectMany((id, m) => Enumerable.Range(0, DriversPerModel).Select(v =>
                Car(folder, id, v, civilians[(m * DriversPerModel + v) % civilians.Length], civilians[(m * DriversPerModel + v + 5) % civilians.Length],
                    driversOnFoot[(m * DriversPerModel + v) % driversOnFoot.Length]))).ToArray();
            var population = new GameObject("Tráfico").AddComponent<TrafficPopulation>();
            var serviceBays = City25VehicleBays.Build(world, network, staffTemplates, wardrobe);
            City25FuelPavement.Build(folder, world, serviceBays);
            population.Configure(network, signals, cars, observer, serviceBays);
            if (police != null)
            {
                var patrols = policeUniforms.Select((passenger, i) => Car(folder, "Car_Police", i,
                    policeUniforms[(i + 1) % policeUniforms.Length], passenger, null, police: true)).ToArray();
                var transport = police.AddComponent<PolicePatrolTransport>();
                transport.Configure(network, signals, patrols, observer, PoliceAssets.Settings().CityPatrols, PoliceAssets.Settings().ExitCarSeconds); // de ronda y en servicio (PoliceDispatcher)
                police.GetComponent<PoliceDispatcher>().UseTransport(transport);
                police.GetComponent<WantedSearch>().UseTransport(transport);
                police.GetComponent<PoliceWitness>().UseTransport(transport);
            }
            return population;
        }

        // Auto de tráfico: modelo, cuerpo cinemático en la capa de vehículos (28), conductor de tráfico y un civil al volante.
        private static TrafficCar Car(string folder, string id, int variant, GameObject driverModel, GameObject riderModel,
            PedestrianActor pedestrian, bool police = false)
        {
            var root = new GameObject("Trafico_" + id + "_" + variant);
            try
            {
                string path = police ? City25Paths.Vehicles + "/Car_Police.fbx" : City25Kit.TrafficCarPath(id);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                model.transform.SetParent(root.transform, false);
                ValidateFrontDoors(model);
                var bounds = City25Kit.Bounds(root);
                var box = root.AddComponent<BoxCollider>(); box.center = bounds.center; box.size = bounds.size;
                var rigidbody = root.AddComponent<Rigidbody>(); rigidbody.isKinematic = true; rigidbody.interpolation = RigidbodyInterpolation.None;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = VehicleLayer;
                // Ejes Wheel_ si el FBX los trae; si no, las llantas Tire_, que tienen su centro en el eje.
                var parts = root.GetComponentsInChildren<Transform>(true);
                var wheels = parts.Where(t => t.name.StartsWith("Wheel_", StringComparison.Ordinal)).ToArray();
                if (wheels.Length != 4) wheels = parts.Where(t => t.name.StartsWith("Tire_", StringComparison.Ordinal)).ToArray();
                if (wheels.Length != 4) throw new InvalidOperationException($"{id} tiene {wheels.Length} ruedas; se esperaban 4 (Wheel_ o Tire_).");
                // Radio real de la rueda para que gire a la velocidad justa.
                float radius = wheels[0].GetComponentsInChildren<Renderer>(true).Where(t => t.name.StartsWith("Tire_", StringComparison.Ordinal)).Select(t => t.bounds.extents.y).DefaultIfEmpty(.34f).Max();
                var driver = root.AddComponent<TrafficCar>(); driver.Configure(wheels, bounds.extents, radius);
                // Choques: si un jugador lo choca sale empujado y girando, y su conductor retoma el carril.
                root.AddComponent<CarShove>();
                var seated = Seat(root, driverModel, "Seat_Driver", true);
                // Solo los autos cuyo conductor tiene cuerpo de peatón (puede bajar y huir) se pueden robar. Todos los civiles
                // lo tienen, también pickups, SUV y furgonetas; los que no caben en una plaza de servicio igual no van a
                // cargar combustible ni al taller (TrafficCar.CanVisitService mide el auto).
                bool stealable = false;
                if (pedestrian != null && HasParts(root, "Door_FL", "FuelInlet", "DoorAccess_FL", "Seat_Driver", "SteeringGrip", "CabinFloor"))
                {
                    var walk = UnityEngine.Object.Instantiate(pedestrian, root.transform);
                    walk.name = "Conductor a pie";
                    walk.enabled = false;
                    walk.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
                    var animator = walk.GetComponentInChildren<Animator>();
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    walk.GetComponent<PedestrianPresentation>().WalkOnly(0f);
                    var service = root.AddComponent<VehicleServiceDriver>();
                    service.Configure(seated, walk.gameObject, animator, walk.ConfigureReach(),
                        City25Kit.Part(model, "Door_FL"), City25Kit.Part(model, "FuelInlet"), City25Kit.Part(model, "DoorAccess_FL"));
                    driver.ConfigureServiceDriver(service);
                    stealable = !police;
                }
                var rider = Seat(root, riderModel, "Seat_Passenger", false);
                if (stealable)
                {
                    // Robar y manejar (E): el conductor sale arrastrado y huye; el auto pasa a física de ruedas.
                    root.AddComponent<CarjackedDriver>().Configure(EventAssets.CrimeReports(), EventAssets.Noise());
                    var steeringWheel = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("SteeringWheel", StringComparison.Ordinal));
                    root.AddComponent<DrivableCar>().Configure(DrivingSettings(), wheels, radius, City25Kit.Part(root, "Seat_Driver"),
                        City25Kit.Part(model, "SteeringGrip"), steeringWheel, City25Kit.Part(model, "Door_FL"), City25Kit.Part(model, "DoorAccess_FL"),
                        City25Kit.Part(root, "CabinFloor").GetComponent<Renderer>(), rider);
                    // Atropello: daña a las personas que toca mientras lo maneja un jugador.
                    root.AddComponent<CarImpact>();
                    // Choques contra otros autos: reparte el golpe como entre dos autos de peso parecido.
                    root.AddComponent<CarCrash>();
                    // Volcado o caído bajo el nivel de la calle: vuelve al último lugar seguro.
                    root.AddComponent<CarRecovery>();
                }
                // Vidrios que se rajan y rompen a balazos o en choques; la carrocería pierde vida (humo, motor muerto).
                root.AddComponent<CarDamage>();
                if (police)
                {
                    // Con el sospechoso manejando, embiste de costado (PIT) en vez de esperar a que se detenga.
                    root.AddComponent<PatrolRam>();
                    root.AddComponent<PolicePatrolCrew>().Configure(City25Kit.Part(model, "Door_FR"), City25Kit.Part(model, "DoorAccess_FR"),
                        City25Kit.Part(model, "Door_FL"), City25Kit.Part(model, "DoorAccess_FL"), seated, rider,
                        City25Kit.Part(model, "LightBarRed").GetComponent<Renderer>(), City25Kit.Part(model, "LightBarBlue").GetComponent<Renderer>());
                }
                else
                {
                    root.AddComponent<CarAppearance>().Configure(AssetDatabase.LoadAssetAtPath<CarPalette>("Assets/Party/Data/CarPalette.asset"), true, City25Kit.PaintRenderers(root, id), rider);
                    // Disparos cerca: bocina, apuro y, si queda atascado, el conductor baja y huye.
                    root.AddComponent<TrafficPanic>().Configure(PanicSettings(), EventAssets.Noise());
                }
                var amber = City25Kit.WithMaterial(root.transform, "Alarma_Indicator");
                // El auto mira a +Z: la izquierda es -X en su espacio local.
                root.AddComponent<CarLights>().Configure(driver, City25Kit.WithMaterial(root.transform, "Alarma_TailLight"),
                    amber.Where(r => root.transform.InverseTransformPoint(r.bounds.center).x < 0f).ToArray(),
                    amber.Where(r => root.transform.InverseTransformPoint(r.bounds.center).x > 0f).ToArray());
                return PrefabUtility.SaveAsPrefabAsset(root, folder + "/Prefabs/Trafico_" + id + "_" + variant + ".prefab").GetComponent<TrafficCar>();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        // Ajustes de manejo de los autos robados (Data/Vehicles/Conduccion.asset); se crea con los valores por defecto.
        internal static CarDrivingSettings DrivingSettings()
        {
            const string folder = "Assets/Party/Data/Vehicles", path = folder + "/Conduccion.asset";
            var settings = AssetDatabase.LoadAssetAtPath<CarDrivingSettings>(path);
            if (settings != null) return settings;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Party/Data", "Vehicles");
            settings = ScriptableObject.CreateInstance<CarDrivingSettings>();
            AssetDatabase.CreateAsset(settings, path);
            return settings;
        }

        private static bool HasParts(GameObject root, params string[] names)
        {
            var parts = root.GetComponentsInChildren<Transform>(true);
            return names.All(name => parts.Any(t => t.name == name || t.name.StartsWith(name + ".", StringComparison.Ordinal)));
        }

        // Ajustes del pánico del tráfico (Data/Vehicles/PanicoTrafico.asset); se crea con los valores por defecto.
        private static TrafficPanicSettings PanicSettings()
        {
            const string folder = "Assets/Party/Data/Vehicles", path = folder + "/PanicoTrafico.asset";
            var settings = AssetDatabase.LoadAssetAtPath<TrafficPanicSettings>(path);
            if (settings != null) return settings;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Party/Data", "Vehicles");
            settings = ScriptableObject.CreateInstance<TrafficPanicSettings>();
            AssetDatabase.CreateAsset(settings, path);
            return settings;
        }

        private static void ValidateFrontDoors(GameObject model)
        {
            foreach (string side in new[] { "FL", "FR" })
            {
                Transform hinge = City25Kit.Part(model, "Door_" + side);
                Transform panel = City25Kit.Part(model, "DoorPanel_" + side);
                Transform glass = City25Kit.Part(model, "DoorGlass_" + side);
                Transform access = City25Kit.Part(model, "DoorAccess_" + side);
                if (!panel.IsChildOf(hinge) || !glass.IsChildOf(hinge) || access.IsChildOf(hinge))
                    throw new InvalidOperationException($"{model.name}: el panel y el vidrio deben seguir la bisagra {side} y el acceso debe quedar fijo.");
            }
        }

        // El conductor usa su propio modelo con una pose fija ajustada al asiento.
        private static GameObject Seat(GameObject car, GameObject model, string seatName, bool driving)
        {
            var person = (GameObject)PrefabUtility.InstantiatePrefab(model);
            person.name = (driving ? "Conductor_" : "Acompanante_") + model.name;
            person.transform.SetParent(car.transform, false);
            person.GetComponentInChildren<Animator>().enabled = false; // pose fija: nada la sobrescribe
            foreach (var t in person.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = VehicleLayer;
                if (t.name.StartsWith("ShoppingBag_", StringComparison.Ordinal) || t.name.StartsWith("Grip_", StringComparison.Ordinal)) t.gameObject.SetActive(false);
            }
            var floor = City25Kit.Part(car, "CabinFloor").GetComponent<Renderer>().bounds;
            floor.center = car.transform.InverseTransformPoint(floor.center);
            SeatedPose.Apply(person.transform, car.transform, City25Kit.Part(car, seatName), driving, floor);
            foreach (var skin in person.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // La pose cambia la forma: se amplían los límites para que no desaparezca al mirarlo de cerca.
                skin.localBounds = new Bounds(skin.localBounds.center, skin.localBounds.size + Vector3.one);
                skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return person;
        }
    }
}
