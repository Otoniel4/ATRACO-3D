using System.Collections.Generic;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.AI.Security;
using Alarma.Core.Editor;
using Alarma.Police;
using UnityEngine;
using UnityEditor;

namespace Alarma.City.Editor
{
    // Guardias en la puerta de los locales que vale la pena robar y policías en la entrada de las comisarías.
    internal static class City25Security
    {
        // Tipo de lugar → cuántos y si son policías (con pistola) o guardias (con porra).
        private static readonly Dictionary<string, (int count, bool police)> Posts = new Dictionary<string, (int, bool)>
        {
            ["banco"] = (2, false), ["joyeria"] = (1, false), ["supermercado"] = (1, false),
            ["minimarket"] = (1, false), ["comisaria"] = (2, true),
        };

        public static int Place(string output, City25World.Result world, GameObject[] guards, GameObject[] police, PedestrianActor[] civilians)
        {
            int placed = 0;
            int nextGuard = 0;
            GameObject NewGuard(Transform site) => (GameObject)PrefabUtility.InstantiatePrefab(guards[nextGuard++ % guards.Length], site);
            var upper = City25UpperShops.Load().ToDictionary(plan => plan.kind);
            Physics.SyncTransforms();
            foreach (var (data, instance) in world.Places)
            {
                if (!Posts.TryGetValue(data.place.kind, out var post)) continue;
                // Junto a la puerta, al centro de la fachada (frente +Z), mirando a la calle.
                var entry = instance.GetComponent<ShopDoor>();
                Vector3 street = data.front != null && data.front.Length == 2
                    ? City25Paths.World(data.front[0], data.front[1]).normalized : instance.transform.forward;
                Vector3 front = entry != null ? entry.Gateway.position
                    : instance.transform.position + street * (data.size[1] * .5f);
                Vector3 tangent = Vector3.Cross(Vector3.up, street);
                for (int i = 0; i < post.count; i++)
                {
                    float side = post.count == 1 ? 2.4f : (i == 0 ? -2.4f : 2.4f);
                    Vector3 spot = front + tangent * side + street * .9f;
                    if (Physics.Raycast(spot + Vector3.up * 1.5f, Vector3.down, out var hit, 4f,  // bajo el toldo
                         ~((1 << 28) | (1 << 29) | (1 << 30)), QueryTriggerInteraction.Ignore))
                        spot.y = hit.point.y;
                    var person = post.police ? StationOfficer(police[i % police.Length], instance.transform)
                        : NewGuard(instance.transform);
                    person.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(street));
                    placed++;
                }
                if (post.police && entry != null) placed += FurnishStation(output, instance, police, civilians, world);
                if (!upper.TryGetValue(data.place.kind, out var plan)) continue;
                foreach (var position in plan.guards)
                {
                    var person = NewGuard(instance.transform);
                    person.name += " · planta alta";
                    person.transform.SetPositionAndRotation(instance.transform.TransformPoint(position.position),
                        Quaternion.LookRotation(instance.transform.TransformDirection(position.look)));
                    placed++;
                }
            }
            return placed;
        }

        private static GameObject StationOfficer(GameObject uniform, Transform station)
        {
            var officer = (GameObject)PrefabUtility.InstantiatePrefab(uniform, station);
            foreach (var part in officer.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 29;
            var capsule = officer.AddComponent<CapsuleCollider>();
            capsule.height = 1.75f;
            capsule.radius = .25f;
            capsule.center = Vector3.up * .875f;
            officer.AddComponent<SentryLook>();
            return officer;
        }

        private static int FurnishStation(string output, GameObject station, GameObject[] police, PedestrianActor[] civilians, City25World.Result world)
        {
            string[] posts = { "Recepcion", "Despacho", "Espera", "Custodia", "Operador", "Radio", "Vigilancia", "Supervisor" };
            for (int i = 0; i < posts.Length; i++)
            {
                string label = posts[i];
                Transform mark = City25Kit.Part(station, "PoliceStaff_" + label);
                Transform look = City25Kit.Part(station, "PoliceLook_" + label);
                var officer = StationOfficer(police[i % police.Length], station.transform);
                officer.name = "Agente_" + label;
                officer.transform.SetPositionAndRotation(mark.position, Quaternion.LookRotation(look.position - mark.position));
                if (label == "Espera" || label == "Custodia") continue;
                if (officer.TryGetComponent<SentryLook>(out var lookout)) lookout.enabled = false;
                var desktop = City25Kit.Part(station, "OfficeDesktop_" + label);
                City25Office.Install(officer, station.transform, desktop.position);
            }
            for (int cell = 1; cell <= 2; cell++)
            {
                Transform space = City25Kit.Part(station, $"Detainee_{cell:00}");
                Transform gate = City25Kit.Part(station, $"CellThreshold_{cell:00}");
                var resident = Object.Instantiate(civilians[cell * 3], station.transform);
                resident.name = $"Detenido · celda {cell:00}";
                foreach (var behavior in resident.GetComponentsInChildren<Behaviour>(true))
                    if (!(behavior is Animator)) behavior.enabled = false;
                foreach (var item in resident.GetComponentsInChildren<Transform>(true))
                    if (item.name.StartsWith("ShoppingBag_", System.StringComparison.Ordinal)) item.gameObject.SetActive(false);
                resident.transform.SetPositionAndRotation(space.position,
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(gate.position - space.position, Vector3.up)));
            }
            foreach (Transform marker in station.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("StationLight_", System.StringComparison.Ordinal)).ToArray())
            {
                var light = new GameObject("Luz interior").AddComponent<Light>();
                light.transform.SetParent(marker, false);
                light.type = LightType.Point;
                light.color = new Color(.84f, .91f, 1f);
                light.intensity = 1.35f;
                light.range = 8f;
                light.shadows = LightShadows.None;
            }
            InstallBoard(output, station, world, "DispatchBoard", 0f, new Vector2(6.8f, 1.6f));
            InstallBoard(output, station, world, "DispatchBoard_Recepcion", 180f, new Vector2(3.5f, .96f));
            return posts.Length;
        }

        private static void InstallBoard(string output, GameObject station, City25World.Result world, string marker, float yaw, Vector2 size)
        {
            var point = City25Kit.Part(station, marker);
            var board = new GameObject("Estado del despacho");
            board.transform.SetParent(station.transform, false);
            board.transform.SetPositionAndRotation(point.position, station.transform.rotation * Quaternion.Euler(0f, yaw, 0f));
            var text = board.AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 48;
            text.color = new Color(.8f, .96f, .96f);
            string materialPath = output + "/Art/DispatchText.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Party/Art/Materials/Shaders/DispatchScreenText.shader");
                if (shader == null) throw new System.InvalidOperationException("Falta el shader de la pantalla de despacho.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            var renderer = text.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.enabled = false;
            var locations = world.Places.Where(place => place.data.place.kind != "comisaria").ToArray();
            board.AddComponent<PoliceDispatchBoard>().Configure(EventAssets.CrimeReports(), EventAssets.PoliceResponse(),
                text, size, locations.Select(place => place.instance.transform).ToArray(),
                locations.Select(place => place.data.place.name).ToArray());
        }
    }
}
