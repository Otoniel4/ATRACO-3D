using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Alarma.City.Playtest.Editor;
using Alarma.Core.Editor;
using Alarma.Heist.Loot;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Lo que se puede robar en cada local: cajones de efectivo de los mostradores, vitrinas de la joyería y cajas
    // fuertes de la trastienda (joyería y banco), con la nota del código cerca de la caja o en la oficina.
    // Cada objeto robable lleva una caja de detección (trigger) que envuelve el mueble para que la tecla E lo encuentre.
    internal static class City25Loot
    {
        private const string Paper = "Assets/Party/Art/Props/ShopObjects/Materials/R44_cream.mat";
        private const string Ink = "Assets/Party/Art/Props/ShopObjects/Materials/R44_dark.mat";
        private static readonly Regex CaseName = new Regex(@"^(SideCase|ServiceCase|Island)(\.\d+)?$");

        // Estrellas de un golpe con alarma según el local: los chicos dejan escapar; joyería y banco traen a toda la policía.
        private static int Heat(string kind) => kind switch { "banco" => 4, "joyeria" => 4, "supermercado" => 2, _ => 1 };

        public static (int registers, int cases, int safes) Place(City25World.Result world)
        {
            var settings = LootAssets.Settings();
            var noise = EventAssets.Noise();
            var reports = EventAssets.CrimeReports();
            var suspects = EventAssets.Suspects();
            var wanted = EventAssets.Wanted();
            var notoriety = EventAssets.Notoriety();
            int registers = 0, cases = 0, safes = 0, restocked = 0;
            int heists = 0;
            foreach (var (data, instance) in world.Places)
            {
                var shop = instance.transform;
                var parts = shop.GetComponentsInChildren<Transform>(true);

                var drawers = parts.Where(t => t.name == "Cajón de efectivo").ToArray();
                foreach (var drawer in drawers)
                {
                    var register = new GameObject("Caja registradora (robable)");
                    register.transform.SetParent(drawer.parent, false);
                    register.transform.SetPositionAndRotation(drawer.position, drawer.rotation);
                    Trigger(register, new Vector3(0f, .15f, 0f), new Vector3(.7f, .45f, .6f));
                    // Tres fajos a lo largo del cajón, sobre su tapa: se ven cuando el cajón sale.
                    var bills = new GameObject("Billetes del cajón").transform;
                    bills.SetParent(drawer.parent, false);
                    bills.SetPositionAndRotation(drawer.position, drawer.rotation);
                    var stacks = new[] { -.078f, 0f, .078f }
                        .Select(x => CashStack(bills, new Vector3(x, .035f, 0f), new Vector3(.07f, .028f, .15f))).ToArray();
                    register.AddComponent<CashRegister>().Configure(settings, noise, drawer, bills, stacks);
                    registers++;
                }

                var jewels = parts.Where(t => t.name.StartsWith("Prop_JewelrySet")).ToArray();
                var glassParts = parts.Where(t => t.name.Contains("Glass") && t.GetComponent<Renderer>() != null).ToArray();
                foreach (var body in parts.Where(t => CaseName.IsMatch(t.name) && t.GetComponent<Renderer>() != null))
                {
                    var box = LocalBounds(shop, body);
                    var glass = glassParts.Where(g => g.name.StartsWith(Regex.Replace(body.name, @"\.\d+$", "") + "Glass")
                        && Inside(box, shop.InverseTransformPoint(g.GetComponent<Renderer>().bounds.center), .05f, 1f)).ToArray();
                    if (glass.Length == 0) continue; // sin vidrio no es una vitrina (el mostrador de la caja, por ejemplo)
                    foreach (var g in glass) box.Encapsulate(LocalBounds(shop, g));
                    var inside = jewels.Where(j => Inside(box, shop.InverseTransformPoint(j.position), .05f, .3f))
                        .Select(j => j.gameObject).ToArray();
                    var showcase = new GameObject("Vitrina (robable)");
                    showcase.transform.SetParent(shop, false);
                    showcase.transform.localPosition = box.center;
                    Trigger(showcase, Vector3.zero, box.size + new Vector3(.06f, .06f, .06f));
                    showcase.AddComponent<DisplayCase>().Configure(settings, noise, reports, glass.Select(g => g.gameObject).ToArray(), inside);
                    cases++;
                }

                var shopSafes = new List<Safe>();
                // Solo las cajas que se ven: las que una planta alta reemplazó quedan ocultas y no se roban.
                foreach (var model in parts.Where(t => t.name.StartsWith("Prop_Safe") && t.gameObject.activeInHierarchy))
                {
                    var box = LocalBounds(shop, model);
                    var holder = new GameObject("Caja fuerte (robable)");
                    holder.transform.SetParent(shop, false);
                    holder.transform.localPosition = box.center;
                    Trigger(holder, Vector3.zero, box.size + new Vector3(.12f, .06f, .12f));
                    var door = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("DoorPivot"));
                    var safe = holder.AddComponent<Safe>();
                    // Cuatro fajos en el piso de la caja, a escala de su tamaño.
                    var vault = new GameObject("Billetes de la caja fuerte").transform;
                    vault.SetParent(holder.transform, false);
                    var stackSize = new Vector3(Mathf.Min(.075f, box.size.x * .2f), .03f, Mathf.Min(.16f, box.size.z * .35f));
                    var piles = new List<Transform>();
                    foreach (float x in new[] { -.18f, .18f })
                        foreach (float z in new[] { -.15f, .15f })
                            piles.Add(CashStack(vault, new Vector3(box.size.x * x, -box.size.y * .38f, box.size.z * z), stackSize));
                    safe.Configure(settings, noise, door, vault, piles.ToArray());
                    shopSafes.Add(safe);
                    safes++;
                }
                if (shopSafes.Count > 0) PlaceNote(shop, parts, drawers, shopSafes.ToArray());
                // Repone botín y personal cuando los jugadores se van lejos un rato.
                if (shop.GetComponentInChildren<Alarma.Core.Contracts.IRestockable>(true) != null)
                {
                    // Origen del botín: con qué tipo de local se vende y si el golpe sigue limpio (sin alarma).
                    var heist = shop.gameObject.AddComponent<Alarma.Heist.HeistPlace>();
                    heist.Configure(data.place.kind, shop.GetComponent<Alarma.Heist.Alert.ShopAlert>(), Heat(data.place.kind), wanted, notoriety);
                    // Joyería: asalto a mano armada (encañonar a uno agacha a todo el personal; sin eso no se tocan las vitrinas).
                    if (data.place.kind == "joyeria") heist.UseHoldUp(EventAssets.Intimidations());
                    heists++;
                    shop.gameObject.AddComponent<ShopRestock>().Configure(settings, suspects);
                    restocked++;
                }
            }
            Debug.Log($"Robo: {registers} cajas registradoras, {cases} vitrinas y {safes} cajas fuertes; {restocked} locales se reponen, {heists} con origen de botín.");
            return (registers, cases, safes);
        }

        // La nota del código: junto al cajón de la caja; sin caja (banco), sobre un archivador de la oficina.
        private static void PlaceNote(Transform shop, Transform[] parts, Transform[] drawers, Safe[] safes)
        {
            Vector3 position;
            Quaternion rotation;
            if (drawers.Length > 0)
            {
                var drawer = drawers[0];
                rotation = Quaternion.Euler(0f, drawer.eulerAngles.y + 14f, 0f);
                position = drawer.position + drawer.right * .30f + Vector3.up * .038f;
            }
            else
            {
                var cabinet = parts.FirstOrDefault(t => t.name.StartsWith("FileCabinet") && t.GetComponent<Renderer>() != null);
                var bounds = cabinet != null ? cabinet.GetComponent<Renderer>().bounds : safes[0].GetComponent<Collider>().bounds;
                position = new Vector3(bounds.center.x, bounds.max.y + .003f, bounds.center.z);
                rotation = Quaternion.Euler(0f, shop.eulerAngles.y - 9f, 0f);
            }
            var note = Block("Nota con el código", shop, Paper, new Vector3(.15f, .004f, .105f));
            note.transform.SetPositionAndRotation(position, rotation);
            for (int line = 0; line < 3; line++)
            {
                var ink = Block("Renglón", note.transform, Ink, new Vector3(.10f - line * .02f, .001f, .008f));
                ink.transform.localPosition = new Vector3(-.01f * line, .0025f, .03f - line * .025f);
            }
            Trigger(note, new Vector3(0f, .03f, 0f), new Vector3(.24f, .1f, .2f));
            note.AddComponent<SafeCodeNote>().Configure(safes);
        }

        // Un fajo (Prop_CashStack) con la base en «basePoint» y del tamaño pedido: ancho en x, alto en y, largo en z.
        private static Transform CashStack(Transform parent, Vector3 basePoint, Vector3 size)
        {
            var holder = new GameObject("Fajo de billetes").transform;
            holder.SetParent(parent, false);
            holder.localPosition = basePoint;
            var fit = new GameObject("Tamaño").transform; // escala sin rotación: el modelo puede venir girado del FBX
            fit.SetParent(holder, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(LootAssets.CashModel(), fit);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            var bounds = MeshBounds(fit, model.transform);
            if (bounds.size.x > bounds.size.z) // el largo del billete va en z
            {
                model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * model.transform.localRotation;
                bounds = MeshBounds(fit, model.transform);
            }
            model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            fit.localScale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
            return holder;
        }

        private static Bounds MeshBounds(Transform space, Transform part)
        {
            bool first = true;
            var bounds = new Bounds();
            foreach (var filter in part.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var mesh = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = space.InverseTransformPoint(filter.transform.TransformPoint(mesh.center
                        + Vector3.Scale(mesh.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                    if (first) { bounds = new Bounds(corner, Vector3.zero); first = false; }
                    else bounds.Encapsulate(corner);
                }
            }
            if (first) throw new System.InvalidOperationException("El fajo de billetes no tiene malla.");
            return bounds;
        }

        private static GameObject Block(string name, Transform parent, string materialPath, Vector3 size)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            Object.DestroyImmediate(block.GetComponent<Collider>());
            // El cubo se escala dentro de un contenedor sin escala: así sus hijos y su collider no heredan la forma.
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            block.transform.SetParent(holder.transform, false);
            block.transform.localScale = size;
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material != null) block.GetComponent<Renderer>().sharedMaterial = material;
            return holder;
        }

        private static void Trigger(GameObject owner, Vector3 center, Vector3 size)
        {
            var box = owner.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = center;
            box.size = size;
        }

        // Caja del mueble en el espacio del local (sus muebles están alineados con él), a partir de las mallas.
        private static Bounds LocalBounds(Transform shop, Transform part)
        {
            var bounds = new Bounds(shop.InverseTransformPoint(part.position), Vector3.zero);
            foreach (var filter in part.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var mesh = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mesh.center + Vector3.Scale(mesh.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    bounds.Encapsulate(shop.InverseTransformPoint(filter.transform.TransformPoint(corner)));
                }
            }
            return bounds;
        }

        private static bool Inside(Bounds box, Vector3 point, float side, float above)
            => point.x >= box.min.x - side && point.x <= box.max.x + side && point.z >= box.min.z - side && point.z <= box.max.z + side
               && point.y >= box.min.y - side && point.y <= box.max.y + above;
    }
}
