using System;
using System.Collections.Generic;
using System.Linq;
using Alarma.AI.CityLife;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal static class City25RestaurantWork
    {
        internal const string Folder = City25Paths.Shops + "/RestaurantInteriors";
        internal static Vector3 DispatchPosition => new(-6.13f, .10f, -6.98f);
        internal static Vector3 CleanerPosition => new(-8.14f, .10f, -7.82f);
        internal static readonly string[] Tools = { "EspatulaCocina", "PanoMesa", "BandejaDespacho", "MaquinaCafeServicio", "VasoPreparacion",
            "PinzasServicio", "MesaPreparacion", "DelantalComida", "CofiaCocina", "PorcionesPreparacion",
            "FreidoraDonas", "EstacionGlaseado", "PaseCafe", "DonaDeTrabajo", "PasePedidos", "MuebleCafe", "MuebleAderezos",
            "MesaAltaServicio", "BateaMenaje", "LavadoPersonal" };
        internal static string PathFor(string id) => Folder + "/" + id + ".fbx";
        [Serializable] private sealed class GripTable { public GripEntry[] grips; }
        [Serializable] private sealed class GripEntry { public string tool; public float[] angles; }
        [Serializable] internal sealed class MotionData { public MotionTrack[] tracks; }
        [Serializable] internal sealed class MotionTrack
        {
            public string role;
            public float seconds;
            public float[] values;

            internal AnimationCurve Curve()
            {
                float step = 1f / (values.Length - 1);
                var keys = new Keyframe[values.Length];
                for (int i = 0; i < keys.Length; i++)
                {
                    float before = i == 0 ? 0f : (values[i] - values[i - 1]) / step;
                    float after = i == keys.Length - 1 ? 0f : (values[i + 1] - values[i]) / step;
                    keys[i] = new Keyframe(i * step, values[i], before, after);
                }
                return new AnimationCurve(keys);
            }
        }

        internal static Dictionary<string, MotionTrack> LoadMotion()
        {
            var tracks = City25Paths.Read<MotionData>(Folder + "/service_motion.json").tracks;
            if (tracks.Length != 4 || tracks.Any(track => track.values.Length < 2 || track.seconds <= 0f))
                throw new InvalidOperationException("Faltan curvas de preparación o asiento de Blender.");
            return tracks.ToDictionary(track => track.role);
        }

        internal static Dictionary<string, float[]> LoadGrips()
        {
            var data = City25Paths.Read<GripTable>(Folder + "/kitchen_grips.json");
            if (data.grips.Length != 5 || data.grips.Any(entry => entry.angles.Length != 15
                || entry.angles.Any(angle => float.IsNaN(angle) || angle < 0f || angle > 100f)))
                throw new InvalidOperationException("Los agarres de cocina necesitan quince ángulos válidos por utensilio.");
            return data.grips.ToDictionary(entry => entry.tool, entry => entry.angles);
        }

        internal static RestaurantToolWork Place(Transform shop, Transform root, PedestrianActor worker, string role,
            IReadOnlyDictionary<string, float[]> angles, IReadOnlyDictionary<string, MotionTrack> motion)
        {
            string model;
            Vector3 at, first, second, grip;
            Vector3 fingers = Vector3.forward, normal = Vector3.down;
            Quaternion facing = worker.transform.rotation;
            GameObject stream = null, liquid = null;
            Transform ingredient = null;
            Transform serving = null, idle = null, button = null, deliveryStand = null;
            var activity = root.GetComponent<ShopActivity>();
            if (role == "mesero")
            {
                PlaceCleaner(shop, root, worker, activity, angles);
                return null;
            }
            bool bakery = activity.Tasks.ShopId.StartsWith("Donas El Patrullero", StringComparison.Ordinal);
            switch (role)
            {
                case "barista":
                    model = "VasoPreparacion";
                    facing = shop.rotation;
                    worker.transform.SetPositionAndRotation(shop.TransformPoint(new Vector3(6.93f, .10f, -7.52f)), facing);
                    var (outlet, control) = ConfigureMachine(shop, root);
                    button = control;
                    stream = outlet.gameObject;
                    var spout = outlet.GetComponent<Renderer>().bounds;
                    at = shop.TransformPoint(new Vector3(7.29f, 1.206f, -7.18f));
                    first = new Vector3(spout.center.x, spout.min.y - .098f, spout.center.z);
                    second = first;
                    grip = new Vector3(.048f, .062f, 0f);
                    normal = Vector3.left;
                    var pass = At("PaseCafe", root, shop.TransformPoint(new Vector3(5.94f, 1.20f, -6.91f)), shop.rotation);
                    AddSolids(pass, "CorchoDeApoyo", "BasePase", "PedestalPase", "AnclajeAlPiso", "PlacaAtornillada");
                    serving = Marker(root, "Entrega de café", shop.TransformPoint(new Vector3(5.94f, 1.272f, -6.91f)));
                    deliveryStand = Marker(root, "Puesto de entrega del barista", shop.TransformPoint(new Vector3(5.76f, .10f, -7.44f)));
                    idle = Marker(root, "Acomodo de vasos limpios", shop.TransformPoint(new Vector3(7.32f, 1.255f, -7.23f)));
                    var stand = WalkableMarker(root, shop, "Recogida de café", 6f, -6f);
                    activity.ConfigureRestaurant(stand, serving, motion["sentarse"].Curve());
                    break;
                case "despacho":
                    model = "BandejaDespacho";
                    facing = Quaternion.LookRotation(shop.right);
                    worker.transform.SetPositionAndRotation(shop.TransformPoint(DispatchPosition), facing);
                    var counter = At("PasePedidos", root, shop.TransformPoint(new Vector3(-5.46f, 0f, -7.05f)), shop.rotation);
                    AddSolids(counter, "CubiertaDespacho", "CuerpoDespacho", "Zocalo", "FrenteListonado", "PlacaAtornillada");
                    at = shop.TransformPoint(new Vector3(-5.86f, 1.190f, -7.10f));
                    first = at + shop.forward * .06f + Vector3.up * .065f;
                    second = first + shop.right * .03f + shop.forward * .07f;
                    grip = new Vector3(.146f, .024f, -.012f);
                    fingers = new Vector3(-.42f, 0f, .91f);
                    serving = Marker(root, "Entrega de comida", shop.TransformPoint(new Vector3(-5.84f, 1.190f, -6.82f)));
                    var pickup = WalkableMarker(root, shop, "Recogida de comida", -6f, -6f);
                    var waiting = new[] { -3f, -1f, 1f, 2.5f }
                        .Select(x => WalkableMarker(root, shop, "Espera de pedido", x, -4.5f)).ToArray();
                    activity.ConfigureFoodPickup(pickup, serving, waiting);
                    break;
                default:
                    model = role == "cocinero" ? "EspatulaCocina" : "PinzasServicio";
                    Vector3 place = worker.transform.position;
                    Vector3 forward = worker.transform.forward, right = worker.transform.right;
                    var station = At("MesaPreparacion", root, AtHeight(place + forward * .53f, shop, .900f), facing);
                    AddSolids(station, "CubiertaDeAcero", "TablaDeTrabajo", "ZocaloTrabajo", "CajonTrabajo", "Reborde");
                    if (bakery)
                    {
                        string fixture = role == "cocinero" ? "FreidoraDonas" : "EstacionGlaseado";
                        At(fixture, root, AtHeight(place + forward * .575f + right * .101f, shop, 1.112f), facing);
                    }
                    facing *= Quaternion.Euler(0f, 180f, 0f);
                    Vector3 dockSide = place + right * .17f + forward * .53f;
                    Bounds board = station.GetComponentsInChildren<MeshRenderer>()
                        .Where(mesh => mesh.name.StartsWith("TablaDeTrabajo", StringComparison.Ordinal))
                        .OrderBy(mesh => (mesh.bounds.center - dockSide).sqrMagnitude).First().bounds;
                    at = board.center - forward * .040f;
                    at.y = board.max.y + .006f;
                    first = AtHeight(place + right * .176f + forward * .445f, shop, 1.222f);
                    second = first - right * .164f;
                    grip = new Vector3(0f, model == "EspatulaCocina" ? .036f : .045f, .071f);
                    fingers = Vector3.back;
                    ingredient = At(bakery ? "DonaDeTrabajo" : "PorcionesPreparacion", root,
                        first + forward * .143f - Vector3.up * .016f, worker.transform.rotation).transform;
                    break;
            }

            var reach = worker.GetComponent<PedestrianReach>() ?? worker.gameObject.AddComponent<PedestrianReach>();
            reach.Configure(worker.Grip);
            var instrument = At(model, root, at, facing);
            if (stream != null)
            {
                liquid = Part(instrument, "CafeServido").gameObject;
                liquid.SetActive(false);
            }
            var work = worker.gameObject.AddComponent<RestaurantToolWork>();
            work.Configure(reach, instrument.transform, Marker(root, "Trabajo - " + role, first), Marker(root, "Fin - " + role, second),
                grip, fingers, normal, angles[model], role == "barista", stream, liquid, ingredient);
            if (motion.TryGetValue(role, out var track))
                work.ConfigureService(track.Curve(), track.seconds, serving,
                    stream != null ? AssetDatabase.LoadAssetAtPath<GameObject>(PathFor(model)) : null,
                    bakery && ingredient != null, role == "cocinera", idle);
            else if (serving != null) work.ConfigureService(null, .65f, serving);
            if (button != null) work.ConfigureCoffee(button, deliveryStand);
            if (role == "despacho")
            {
                var stand = Marker(root, "Puesto del encargado", worker.transform.position);
                stand.rotation = worker.transform.rotation;
                var standBy = WalkableMarker(root, shop, "Espera del encargado", 6.5f, -5.5f);
                worker.gameObject.AddComponent<RestaurantWaiter>().Configure(activity, work, stand, standBy, angles["VasoPreparacion"]);
            }
            return work;
        }

        private static void PlaceCleaner(Transform shop, Transform root, PedestrianActor worker, ShopActivity activity,
            IReadOnlyDictionary<string, float[]> angles)
        {
            Quaternion facing = Quaternion.LookRotation(-shop.right);
            var home = WalkableMarker(root, shop, "Puesto del auxiliar", CleanerPosition.x, CleanerPosition.z);
            home.rotation = facing;
            worker.transform.SetPositionAndRotation(home.position, facing);
            var reach = worker.GetComponent<PedestrianReach>() ?? worker.gameObject.AddComponent<PedestrianReach>();
            reach.Configure(worker.Grip);

            Vector3 washPosition = new(-9f, 0f, -8.10f);
            var wash = At("LavadoPersonal", root, shop.TransformPoint(washPosition), shop.rotation);
            AddSolids(wash, "CuerpoLavado", "ZocaloLavado", "PuertaLavado", "Escurridor", "ApoyoTraseroLavado",
                "SalpicaderoLavado", "BordeCubeta", "ParedCubeta", "BaseCubeta", "TabiqueLavado");
            var drainboard = Part(wash, "Escurridor").GetComponent<MeshRenderer>().bounds;
            Vector3 top = Vector3.up * (drainboard.max.y - shop.position.y);
            Vector3 tubPosition = washPosition + top + Vector3.forward * .35f;
            var tub = At("BateaMenaje", root, shop.TransformPoint(tubPosition), shop.rotation);
            AddSolids(tub, "FondoBatea", "CostadoBatea", "CantoBatea", "AsaBatea");

            Vector3 clothPosition = washPosition + top + new Vector3(.15f, .006f, .70f);
            var clothDock = Marker(root, "Apoyo del paño", shop.TransformPoint(clothPosition));
            var cloth = At("PanoMesa", clothDock, clothDock.position, facing);
            clothDock.rotation = cloth.transform.rotation;
            cloth.transform.SetParent(clothDock, true);
            var dirtyDock = Marker(root, "Batea de lavado", shop.TransformPoint(tubPosition + Vector3.up * .029f));
            var closer = Marker(root, "Acceso al puesto", shop.TransformPoint(CleanerPosition - Vector3.right * .31f));
            var prepStand = Marker(root, "Frente al escurridor", shop.TransformPoint(new Vector3(-8.47f, .10f, -7.56f)));
            Vector3 prepPoint = washPosition + top + new Vector3(-.025f, .006f, .71f);
            var prepSurface = Marker(root, "Superficie para preparar", shop.TransformPoint(prepPoint));
            var cleaner = worker.gameObject.AddComponent<RestaurantTableCleaner>();
            cleaner.Configure(activity, home, closer, clothDock, dirtyDock, prepStand, prepSurface,
                AssetDatabase.LoadAssetAtPath<GameObject>(PathFor("PanoMesa")), cloth,
                angles["PanoMesa"], angles["VasoPreparacion"], angles["BandejaDespacho"]);
            activity.ConfigureCleaning(cleaner);
        }

        internal static void Dress(GameObject person, string role)
        {
            var body = person.transform;
            var bones = person.GetComponentsInChildren<Transform>(true);
            var shoulder = RigBones.Find(body, HumanBodyBones.RightUpperArm);
            var opposite = RigBones.Find(body, HumanBodyBones.LeftUpperArm);
            var chest = RigBones.Find(body, HumanBodyBones.Chest) ?? RigBones.Find(body, HumanBodyBones.Spine);
            if (shoulder == null || opposite == null || chest == null)
                throw new InvalidOperationException("Faltan hombros o torso para el uniforme de " + person.name);
            Vector3 width = shoulder.position - opposite.position;
            Vector3 front = (shoulder.position + opposite.position) * .5f - Vector3.up * .24f + body.forward * .119f;
            var apron = At("DelantalComida", chest, front, body.rotation).transform;
            apron.localScale *= Mathf.Clamp(width.magnitude / .33f, .88f, 1.16f);
            if (role is not ("cocinero" or "cocinera")) return;
            var head = Array.Find(bones, bone => bone.name == "Head");
            if (head == null) throw new InvalidOperationException("Falta la cabeza del uniforme de " + person.name);
            At("CofiaCocina", head, head.position + Vector3.up * .135f, body.rotation);
        }

        private static (Transform stream, Transform control) ConfigureMachine(Transform shop, Transform root)
        {
            var baseUnit = At("MuebleCafe", root, shop.TransformPoint(new Vector3(6.80f, 0f, -6.94f)), shop.rotation);
            AddSolids(baseUnit, "CuerpoCafe", "CubiertaCafe", "Zocalo", "PuertaCafe");
            var machine = At("MaquinaCafeServicio", root, shop.TransformPoint(new Vector3(6.96f, 1.200f, -6.96f)),
                Quaternion.LookRotation(-shop.forward));
            var stream = Part(machine, "ChorroDeCafe");
            Vector3 dimensions = stream.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            // Engrosa el chorro en pantalla sin alejarlo de la salida ni del borde del vaso.
            float tallest = Mathf.Max(dimensions.x, dimensions.y, dimensions.z);
            stream.localScale = Vector3.Scale(stream.localScale, new Vector3(dimensions.x == tallest ? 1f : 2.3f,
                dimensions.y == tallest ? 1f : 2.3f, dimensions.z == tallest ? 1f : 2.3f));
            Transform control = machine.GetComponentsInChildren<MeshFilter>()
                .Where(mesh => mesh.name.StartsWith("BotonDeCafe", StringComparison.Ordinal))
                .OrderBy(mesh => (mesh.transform.position - stream.position).sqrMagnitude).First().transform;
            var indicator = Marker(stream, "Indicador de extracción", control.position - shop.forward * .025f).gameObject.AddComponent<Light>();
            indicator.color = new Color(1f, .57f, .18f);
            indicator.range = .34f;
            indicator.intensity = .55f;
            stream.gameObject.SetActive(false);
            AddSolids(machine, "PlanchaDeGoteo", "EspaldaCafe", "LateralCafe", "CabezalCafe", "SalidaDeCafe");
            return (stream, control);
        }

        internal static void PlaceCondiments(Transform shop)
        {
            var counter = At("MuebleAderezos", shop, shop.TransformPoint(new Vector3(-4.6f, 0f, -10.35f)), shop.rotation);
            AddSolids(counter, "CuerpoAderezos", "ZocaloAderezos", "CubiertaAderezos", "PuertaAderezos",
                "RespaldoAderezos", "BandejaAderezos", "DispensadorAderezos", "TapaAderezos", "BoquillaAderezos");
        }

        internal static void PlaceServiceTable(Transform shop)
        {
            var table = At("MesaAltaServicio", shop, shop.TransformPoint(new Vector3(-3.60f, 0f, 3f)), shop.rotation);
            AddSolids(table, "CubiertaServicio", "EncimeraServicio", "PieServicio", "BaseServicio", "Travesano");
        }

        private static void AddSolids(GameObject root, params string[] parts)
        {
            foreach (var mesh in root.GetComponentsInChildren<MeshFilter>())
                if (mesh.sharedMesh != null && parts.Any(part => mesh.name.StartsWith(part, StringComparison.Ordinal)))
                    mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
        }

        private static Vector3 AtHeight(Vector3 point, Transform shop, float height)
        {
            point.y = shop.position.y + height;
            return point;
        }

        private static GameObject At(string id, Transform root, Vector3 position, Quaternion facing)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PathFor(id))
                ?? throw new InvalidOperationException("Falta el utensilio de restaurante " + id);
            var result = (GameObject)PrefabUtility.InstantiatePrefab(asset, root);
            result.transform.SetPositionAndRotation(position, facing * result.transform.localRotation);
            return result;
        }

        private static Transform Marker(Transform parent, string name, Vector3 position)
        {
            var mark = new GameObject(name).transform;
            mark.SetParent(parent, false);
            mark.position = position;
            return mark;
        }

        private static Transform WalkableMarker(Transform root, Transform shop, string name, float x, float z)
        {
            var traffic = root.GetComponent<CityTrafficController>();
            Vector3 wanted = shop.TransformPoint(new Vector3(x, .1f, z));
            var cell = traffic.Graph.Cells.OrderBy(c => (c.Position - wanted).sqrMagnitude).First();
            var offset = shop.InverseTransformVector(cell.Position - wanted);
            if (new Vector2(offset.x, offset.z).sqrMagnitude > .12f * .12f)
                throw new InvalidOperationException($"{shop.name}: el punto {name} quedó fuera del pasillo del restaurante.");
            return Marker(root, name, cell.Position);
        }

        private static Transform Part(GameObject root, string name)
            => root.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith(name, StringComparison.Ordinal));
    }
}
