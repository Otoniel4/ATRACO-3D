using System;
using System.Linq;
using Alarma.City.Playtest;
using Alarma.City.Playtest.Editor;
using Alarma.Core.Editor;
using Alarma.Economy;
using Alarma.Player.Items;
using Alarma.UI.Hud;
using Alarma.UI.Store;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Economía de la banda en la ciudad (entrega 1 de atracos por etapas): la cuenta y su guardado, la tienda en el
    // tablero «EL GOLPE» de la guarida, la zona de la casa que guarda al entrar y donde el reducidor cobra el botín
    // (atraco exitoso) y la fianza.
    // Los assets de ajustes y catálogo se crean la primera vez; después se editan a mano en Party/Data/Economy.
    internal static class City25Economy
    {
        private const string Folder = "Assets/Party/Data/Economy", Items = "Assets/Party/Data/Items";

        // Precios de partida (plan de la entrega 1). Munición: suma balas a la reserva de la pistola.
        // Una banda nueva empieza con $1.000 y sin equipo: bolsa ($150) y pistola ($500) son la primera compra.
        private static readonly (string id, int count, int price, bool ammo)[] Prices =
        {
            ("bolsa_botin", 1, 150, false), ("pistola", 1, 500, false),
            ("palanca", 1, 300, false), ("ganzua", 1, 250, false), ("bridas", 5, 150, false), ("pistola", 10, 100, true),
            ("escopeta", 1, 2500, false), ("taser", 1, 1200, false), ("taladro", 1, 1800, false), ("cortavidrios", 1, 900, false),
            ("hackeo", 1, 2000, false), ("humo", 1, 400, false),
            ("rifle", 1, 6000, false), ("termita", 1, 3500, false), ("gancho", 1, 2500, false), ("aturdidora", 1, 800, false), ("emp", 1, 3000, false),
        };

        public static void Place(GameObject hideout, ReviewPlayerRig.Parts rig, ReviewInterface ui)
        {
            System.IO.Directory.CreateDirectory(Folder);
            var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { Items })
                .Select(guid => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid))).Where(i => i != null).ToArray();
            var settings = LoadOrCreate<EconomySettings>(Folder + "/Economia.asset", _ => { });
            StoreEntry[] Entries() => Prices.Select(p =>
            {
                var item = items.FirstOrDefault(i => i.Id == p.id) ?? throw new InvalidOperationException($"Falta el objeto «{p.id}» en {Items}.");
                return new StoreEntry { Item = item, Count = p.count, Price = p.price, Tier = item.Tier, Ammo = p.ammo };
            }).ToArray();
            var catalog = LoadOrCreate<StoreCatalog>(Folder + "/CatalogoTienda.asset", created => created.Configure(Entries()));
            // Catálogo de antes de empezar sin equipo: le faltan la bolsa y la pistola; se rehace con los precios de aquí.
            if (!catalog.Entries.Any(e => e.Item != null && e.Item.Id == "bolsa_botin"))
            {
                catalog.Configure(Entries());
                EditorUtility.SetDirty(catalog);
            }
            var guide = LoadOrCreate<HeistGuide>(Folder + "/GuiaDeAtracos.asset", created => created.Configure(City25HeistGuide.Stages, City25HeistGuide.Footer));

            var band = new GameObject("Economía de la banda").AddComponent<BandEconomy>();
            band.Configure(rig.Inventory, items);
            band.UseNotoriety(EventAssets.Notoriety());
            band.UseStartingMoney(settings.StartingMoney);

            // Tienda: E sobre el tablero del golpe.
            // La tecla va en una caja propia (trigger) delante del corcho: la malla del tablero no es convexa.
            var board = City25Kit.Part(hideout, "Board");
            var bounds = board.GetComponent<Renderer>().bounds;
            var spot = new GameObject("Tienda (tablero)");
            spot.transform.SetParent(hideout.transform, false);
            spot.transform.position = bounds.center;
            var reach = spot.AddComponent<BoxCollider>();
            reach.isTrigger = true;
            reach.size = hideout.transform.InverseTransformVector(bounds.size + new Vector3(.3f, 0f, .3f));
            reach.size = new Vector3(Mathf.Abs(reach.size.x), Mathf.Abs(reach.size.y), Mathf.Abs(reach.size.z));
            var terminal = spot.AddComponent<StoreTerminal>();
            // Cuaderno de atracos sobre la mesa de planificación: E abre la guía (cómo se roba cada local).
            var notebook = Notebook(hideout);
            var store = new GameObject("Tienda de la banda").AddComponent<StoreScreen>();
            store.Configure(catalog, band, rig.Inventory, rig.Items, new[] { terminal, notebook });
            store.UseGuide(guide);

            // Guardar al entrar a la casa y cobrar ahí el botín (atraco exitoso).
            SaveZone(hideout, band, settings);

            // Dinero de la banda en pantalla, Esc cierra la tienda y «Nueva partida» borra el guardado.
            var money = new GameObject("Dinero de la banda").AddComponent<BandMoneyView>();
            money.Configure(band, EventAssets.Notoriety());
            ui.ConfigureEconomy(store, money, band);
            // La misión «¡Golpe cobrado!» se entera de la venta por la cuenta de la banda.
            if (ui.TryGetComponent<ReviewHeistObjectives>(out var objectives)) { objectives.UseBand(band); objectives.UseNotoriety(EventAssets.Notoriety()); }

            // Fianza del arresto desde la cuenta de la banda.
            rig.Life.UseBand(band, LootAssets.Settings().Bail);

            // Máscaras: se compran en esta tienda y se ponen con Q.
            City25Masks.Place(rig, band, store);

        }

        // El cuaderno del modelo de la guarida (build_hideout.py) con una caja de interacción propia, un poco más grande.
        private static StoreTerminal Notebook(GameObject hideout)
        {
            var book = City25Kit.Part(hideout, "Notebook");
            var bounds = book.GetComponent<Renderer>().bounds;
            var spot = new GameObject("Cuaderno de atracos");
            spot.transform.SetParent(hideout.transform, false);
            spot.transform.position = bounds.center;
            var reach = spot.AddComponent<BoxCollider>();
            reach.isTrigger = true;
            reach.size = Vector3.Max(bounds.size + new Vector3(.25f, .3f, .25f), Vector3.one * .5f);
            var terminal = spot.AddComponent<StoreTerminal>();
            terminal.Configure(true, "Cuaderno de atracos");
            return terminal;
        }

        // Volumen del interior de la casa, en el espacio de la guarida (sigue su giro), un poco más chico que el edificio.
        private static void SaveZone(GameObject hideout, BandEconomy band, EconomySettings settings)
        {
            var building = City25Kit.Part(hideout, "Edificio");
            var root = hideout.transform;
            Bounds local = default;
            bool any = false;
            foreach (var renderer in building.GetComponentsInChildren<Renderer>(true))
            {
                var b = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = root.InverseTransformPoint(new Vector3(
                        (corner & 1) == 0 ? b.min.x : b.max.x, (corner & 2) == 0 ? b.min.y : b.max.y, (corner & 4) == 0 ? b.min.z : b.max.z));
                    if (!any) { local = new Bounds(point, Vector3.zero); any = true; }
                    else local.Encapsulate(point);
                }
            }
            if (!any) throw new InvalidOperationException("La guarida no tiene malla en «Edificio» para la zona de guardado.");
            var zone = new GameObject("Zona de guardado");
            zone.transform.SetParent(root, false);
            zone.transform.localPosition = local.center;
            zone.AddComponent<BoxCollider>();
            zone.AddComponent<HideoutSaveZone>().Configure(band, Vector3.Max(local.size - new Vector3(1f, 0f, 1f), Vector3.one));
            zone.AddComponent<HideoutSoundproof>(); // los disparos de adentro no alertan a nadie
            var fence = zone.AddComponent<Fence>();
            fence.Configure(band, settings, EventAssets.Wanted(), EventAssets.HeistCompleted());
            fence.UseDifficulty(EventAssets.Difficulty());
            fence.UseNotoriety(EventAssets.Notoriety());
        }

        private static T LoadOrCreate<T>(string path, Action<T> setup) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            setup(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
