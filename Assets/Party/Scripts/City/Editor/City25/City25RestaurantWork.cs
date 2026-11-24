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
        internal static readonly string[] Tools = { "EspatulaCocina", "PanoMesa", "BandejaDespacho", "MaquinaCafeServicio", "VasoPreparacion",
            "PinzasServicio", "MesaPreparacion", "DelantalComida", "CofiaCocina", "PorcionesPreparacion", "MesaDespacho", "BaseBarista" };
        internal static string PathFor(string id) => Folder + "/" + id + ".fbx";
        [Serializable] private sealed class GripTable { public GripEntry[] grips; }
        [Serializable] private sealed class GripEntry { public string tool; public float[] angles; }

        internal static Dictionary<string, float[]> LoadGrips()
        {
            var data = City25Paths.Read<GripTable>(Folder + "/kitchen_grips.json");
            if (data.grips.Length != 5 || data.grips.Any(entry => entry.angles.Length != 15
                || entry.angles.Any(angle => float.IsNaN(angle) || angle < 0f || angle > 100f)))
                throw new InvalidOperationException("Los agarres de cocina necesitan quince ángulos válidos por utensilio.");
            return data.grips.ToDictionary(entry => entry.tool, entry => entry.angles);
        }

        internal static RestaurantToolWork Place(Transform shop, Transform root, PedestrianActor worker, string role,
            IReadOnlyDictionary<string, float[]> angles)
        {
            string model;
            Vector3 at, first, second, grip;
            Vector3 fingers = Vector3.forward, normal = Vector3.down;
            Quaternion facing = worker.transform.rotation;
            GameObject stream = null, liquid = null;
            Transform ingredient = null;
            switch (role)
            {
                case "barista":
                    model = "VasoPreparacion";
                    var outlet = ConfigureMachine(shop, root);
                    stream = outlet.gameObject;
                    var spout = outlet.GetComponent<Renderer>().bounds;
                    at = shop.TransformPoint(new Vector3(6.96f, 1.206f, -7.18f));
                    first = new Vector3(spout.center.x, spout.min.y - .098f, spout.center.z);
                    second = first;
                    grip = new Vector3(.048f, .062f, 0f);
                    normal = Vector3.left;
                    break;
                case "despacho":
                    model = "BandejaDespacho";
                    var counter = At("MesaDespacho", root, shop.TransformPoint(new Vector3(-5.22f, 0f, -7.05f)), shop.rotation);
                    AddSolids(counter, "CubiertaDespacho", "CuerpoDespacho");
                    at = shop.TransformPoint(new Vector3(-5.12f, 1.192f, -7.20f));
                    first = at + shop.forward * .042f + Vector3.up * .055f;
                    second = first - shop.right * .12f + shop.forward * .035f;
                    grip = new Vector3(.146f, .024f, -.012f);
                    fingers = new Vector3(-.42f, 0f, .91f);
                    break;
                case "mesero":
                    model = "PanoMesa";
                    var console = At("MesaDespacho", root, shop.TransformPoint(new Vector3(-8.88f, 0f, 2.59f)), shop.rotation);
                    AddSolids(console, "CubiertaDespacho", "CuerpoDespacho");
                    at = shop.TransformPoint(new Vector3(-8.78f, 1.188f, 2.43f));
                    first = at + shop.forward * .035f + Vector3.up * .009f;
                    second = first - shop.right * .12f;
                    grip = Vector3.up * .031f;
                    break;
                default:
                    model = role == "cocinero" ? "EspatulaCocina" : "PinzasServicio";
                    Vector3 place = worker.transform.position;
                    Vector3 forward = worker.transform.forward, right = worker.transform.right;
                    var station = At("MesaPreparacion", root, AtHeight(place + forward * .55f, shop, .900f), facing);
                    AddSolids(station, "CubiertaDeAcero", "TablaDeTrabajo");
                    facing *= Quaternion.Euler(0f, 180f, 0f);
                    at = AtHeight(place + right * .16f + forward * .43f, shop, 1.208f);
                    first = AtHeight(place + right * .203f + forward * .465f, shop, 1.215f);
                    second = first - right * .164f;
                    grip = new Vector3(0f, model == "EspatulaCocina" ? .030f : .039f, .061f);
                    fingers = Vector3.back;
                    ingredient = At("PorcionesPreparacion", root, first + forward * .143f - Vector3.up * .007f, worker.transform.rotation).transform;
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
                grip, fingers, normal, angles[model], true, stream, liquid, ingredient);
            return work;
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

        private static Transform ConfigureMachine(Transform shop, Transform root)
        {
            foreach (var mesh in shop.GetComponentsInChildren<MeshRenderer>(true))
                if (mesh.name.StartsWith("SodaFountain", StringComparison.Ordinal)
                    || mesh.name.StartsWith("Nozzle", StringComparison.Ordinal))
                    mesh.gameObject.SetActive(false);
            var baseUnit = At("BaseBarista", root, shop.TransformPoint(new Vector3(6.80f, .900f, -6.94f)), shop.rotation);
            AddSolids(baseUnit, "BaseDeBarista", "CubiertaDeBarista");
            var machine = At("MaquinaCafeServicio", root, shop.TransformPoint(new Vector3(6.8f, 1.200f, -6.92f)),
                Quaternion.LookRotation(-shop.forward));
            var stream = Part(machine, "ChorroDeCafe");
            stream.gameObject.SetActive(false);
            AddSolids(machine, "PlanchaDeGoteo", "EspaldaCafe", "LateralCafe", "CabezalCafe", "SalidaDeCafe");
            return stream;
        }

        private static void AddSolids(GameObject root, params string[] parts)
        {
            foreach (var mesh in root.GetComponentsInChildren<MeshFilter>())
                if (parts.Any(part => mesh.name.StartsWith(part, StringComparison.Ordinal)))
                    mesh.gameObject.AddComponent<MeshCollider>();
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

        private static Transform Part(GameObject root, string name)
            => root.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith(name, StringComparison.Ordinal));
    }
}
