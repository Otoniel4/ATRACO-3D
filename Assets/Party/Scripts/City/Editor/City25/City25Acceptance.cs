using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Alarma.City.Playtest;
using Alarma.Traffic;

namespace Alarma.City.Editor
{
    // Comprobaciones antes de guardar la escena: todo el plano colocado, suelo con colisión, escondite pisable y locales en su sitio.
    internal static class City25Acceptance
    {
        [Serializable]
        private sealed class Evidence
        {
            public int objects, groundSectors, places, stationDisplayCarsRemoved, treesInRoadRemoved, staffedFuelStations, fuelQueueSpaces;
            public float spawnGroundHeight;
            public Vector3 spawnPosition;
            public bool spawnFree, play_tested;
        }

        public static string Validate(Scene scene, City25World.Result world, CityObjects city, ReviewPlayerMotor player)
        {
            int expected = city.objects.Count(o => o.kit != "Lot" && o.kit != "Sewer") - world.StationDisplayCars - world.TreesInRoad;
            if (world.Placed != expected) throw new InvalidOperationException($"Se colocaron {world.Placed} de {expected} objetos del plano.");
            if (world.Ground.Any(g => !g.GetComponentsInChildren<MeshCollider>(true).Any(c => c.sharedMesh != null))) throw new InvalidOperationException("Hay sectores de suelo sin colisión.");
            Physics.SyncTransforms();
            var physics = scene.GetPhysicsScene();
            var controller = player.GetComponent<CharacterController>();
            var spawn = player.transform.position;
            bool free = ReviewPlayerGrounding.TryResolve(physics, spawn, controller.height, controller.radius,
                controller.slopeLimit, out var grounded, out var hit);
            if (!free || Mathf.Abs(hit.point.y) > .3f) throw new InvalidOperationException("El marcador PlayerSpawn debe tener piso de planta baja y espacio libre para el jugador.");
            // La misma regla de Play ignora las capas 29–31 y valida el cuerpo completo dentro del recibidor.
            player.transform.position = grounded;
            // Cada local debe quedar donde dice el plano: confirma ejes, escala y giro del kit en Unity.
            foreach (var (data, instance) in world.Places)
            {
                // Solo el modelo del edificio (primer hijo): guardias, cajero y compradores no cuentan. Si el modelo trae
                // patio propio (escondite), se mide la casa, marcada como «Edificio».
                var model = instance.transform.GetChild(0);
                var building = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Edificio") ?? model;
                var renderers = building.GetComponentsInChildren<Renderer>(true);
                var bounds = renderers[0].bounds; foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                if (Vector2.Distance(new Vector2(bounds.center.x, bounds.center.z), new Vector2(data.x, data.y)) > 1.5f)
                    throw new InvalidOperationException($"{data.place.name} quedó fuera de su lugar en el plano.");
            }
            var (stations, spaces) = ValidateFuelStations(scene, FuelNames(world));
            return JsonUtility.ToJson(new Evidence { objects = world.Placed, groundSectors = world.Ground.Count, places = world.Places.Count,
                stationDisplayCarsRemoved = world.StationDisplayCars, treesInRoadRemoved = world.TreesInRoad, staffedFuelStations = stations, fuelQueueSpaces = spaces,
                spawnGroundHeight = hit.point.y, spawnPosition = grounded, spawnFree = free, play_tested = false }, true);
        }

        public static string[] FuelNames(City25World.Result world)
            => world.Places.Where(p => p.data.place.kind == "gasolinera").Select(p => p.instance.name).ToArray();

        public static (int Stations, int QueueSpaces) ValidateFuelStations(Scene scene, string[] names)
        {
            var roots = scene.GetRootGameObjects();
            var population = roots.SelectMany(root => root.GetComponentsInChildren<TrafficPopulation>(true)).SingleOrDefault();
            var bays = roots.SelectMany(root => root.GetComponentsInChildren<VehicleServiceBay>(true))
                .Where(bay => bay.Kind == VehicleServiceKind.Fuel).ToArray();
            foreach (string name in names)
            {
                var station = bays.Where(candidate => candidate.transform.parent.name == name).ToArray();
                if (station.Length == 0)
                    throw new InvalidOperationException($"{name}: falta el surtidor de servicio.");
                foreach (var bay in station)
                {
                    string label = $"{name}, {bay.name}";
                    if (bay.Arrival == null || bay.Arrival.Length < 2 || bay.Departure == null || bay.Departure.Length < 2)
                        throw new InvalidOperationException($"{label}: falta la ruta de entrada o de salida.");
                    if (!bay.HasPavedAccess)
                        throw new InvalidOperationException($"{label}: falta el pavimento de entrada o de salida.");
                    if (bay.Attendant == null || !bay.Attendant.isActiveAndEnabled || !bay.Attendant.IsConfigured)
                        throw new InvalidOperationException($"{label}: falta el encargado, su agarre o la caja de cobro.");
                    if (population == null || !population.CanSendCarsTo(bay))
                        throw new InvalidOperationException($"{label}: falta la conexión del surtidor con el tráfico.");
                }
            }
            return (names.Length, bays.Sum(bay => bay.WaitingSpaces));
        }
    }
}
