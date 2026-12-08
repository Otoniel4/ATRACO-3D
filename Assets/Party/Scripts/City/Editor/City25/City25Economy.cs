using System;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.City.Playtest;
using Alarma.City.Playtest.Editor;
using Alarma.Core.Editor;
using Alarma.Economy;
using Alarma.Player.Items;
using Alarma.UI.Hud;
using Alarma.UI.Map;
using Alarma.UI.Store;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Economía de la banda en la ciudad (entrega 1 de atracos por etapas): la cuenta y su guardado, la tienda en el
    // tablero «EL GOLPE» de la guarida, el reducidor en una acera cercana, la zona que guarda al entrar y la fianza.
    // Los assets de ajustes y catálogo se crean la primera vez; después se editan a mano en Party/Data/Economy.
    internal static class City25Economy
    {
        private const string Folder = "Assets/Party/Data/Economy", Items = "Assets/Party/Data/Items";
        private const float FenceMin = 40f, FenceMax = 80f, FenceIdeal = 55f;

        // Precios de partida (plan de la entrega 1). Munición: suma balas a la reserva de la pistola.
        private static readonly (string id, int count, int price, bool ammo)[] Prices =
        {
            ("palanca", 1, 300, false), ("ganzua", 1, 250, false), ("bridas", 5, 150, false), ("pistola", 10, 100, true),
            ("escopeta", 1, 2500, false), ("taser", 1, 1200, false), ("taladro", 1, 1800, false), ("cortavidrios", 1, 900, false),
            ("hackeo", 1, 2000, false), ("humo", 1, 400, false),
            ("rifle", 1, 6000, false), ("termita", 1, 3500, false), ("gancho", 1, 2500, false), ("aturdidora", 1, 800, false), ("emp", 1, 3000, false),
        };

        public static Vector3 Place(GameObject hideout, CityLife life, PedestrianActor[] civilians, ReviewPlayerRig.Parts rig, ReviewInterface ui, CityMapDefinition map)
        {
            System.IO.Directory.CreateDirectory(Folder);
            var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { Items })
                .Select(guid => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid))).Where(i => i != null).ToArray();
            var settings = LoadOrCreate<EconomySettings>(Folder + "/Economia.asset", _ => { });
            var catalog = LoadOrCreate<StoreCatalog>(Folder + "/CatalogoTienda.asset", created => created.Configure(Prices.Select(p =>
            {
                var item = items.FirstOrDefault(i => i.Id == p.id) ?? throw new InvalidOperationException($"Falta el objeto «{p.id}» en {Items}.");
                return new StoreEntry { Item = item, Count = p.count, Price = p.price, Tier = item.Tier, Ammo = p.ammo };
            })));

            var band = new GameObject("Economía de la banda").AddComponent<BandEconomy>();
            band.Configure(rig.Inventory, items);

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
            var store = new GameObject("Tienda de la banda").AddComponent<StoreScreen>();
            store.Configure(catalog, band, rig.Inventory, rig.Items, new[] { terminal });

            // Guardar al entrar a la casa.
            SaveZone(hideout, band);

            // Dinero de la banda en pantalla, Esc cierra la tienda y «Nueva partida» borra el guardado.
            var money = new GameObject("Dinero de la banda").AddComponent<BandMoneyView>();
            money.Configure(band);
            ui.ConfigureEconomy(store, money, band);

            // Fianza del arresto desde la cuenta de la banda.
            rig.Life.UseBand(band, LootAssets.Settings().Bail);

            var fence = Fence(hideout, life, civilians, band, settings);
            MarkOnMap(map, fence);
            return fence;
        }

        // Reducidor: un civil quieto en la acera a 40–80 m de la puerta de la guarida, mirando hacia ella.
        private static Vector3 Fence(GameObject hideout, CityLife life, PedestrianActor[] civilians, BandEconomy band, EconomySettings settings)
        {
            var gate = hideout.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Umbral_Porton") ?? City25Kit.Part(hideout, "DoorLeaf_L");
            Vector2 origin = new Vector2(gate.position.x, gate.position.z);
            var walkability = new City25Walkability();
            Physics.SyncTransforms();
            Vector3 best = default;
            float bestScore = float.MaxValue;
            for (int i = 0; i + 1 < life.nodes.Length; i += 2)
            {
                var node = new Vector2(life.nodes[i], life.nodes[i + 1]);
                float distance = Vector2.Distance(node, origin);
                if (distance < FenceMin || distance > FenceMax) continue;
                float score = Mathf.Abs(distance - FenceIdeal);
                if (score >= bestScore || !walkability.HasSidewalk(node, out float feet)) continue;
                bestScore = score;
                best = new Vector3(node.x, feet, node.y);
            }
            if (bestScore == float.MaxValue)
                throw new InvalidOperationException($"No hay acera libre a {FenceMin}–{FenceMax} m de la guarida para el reducidor.");
            if (civilians == null || civilians.Length == 0) throw new InvalidOperationException("No hay civiles para hacer de reducidor.");

            var person = UnityEngine.Object.Instantiate(civilians[civilians.Length / 2].gameObject);
            person.name = "Reducidor";
            foreach (var behavior in person.GetComponentsInChildren<Behaviour>(true))
                if (!(behavior is Animator)) behavior.enabled = false;
            foreach (var item in person.GetComponentsInChildren<Transform>(true))
                if (item.name.StartsWith("ShoppingBag_", StringComparison.Ordinal)) item.gameObject.SetActive(false);
            Vector3 facing = Vector3.ProjectOnPlane(gate.position - best, Vector3.up);
            person.transform.SetPositionAndRotation(best, facing.sqrMagnitude > .01f ? Quaternion.LookRotation(facing) : Quaternion.identity);
            var reach = person.AddComponent<CapsuleCollider>();
            reach.isTrigger = true;
            reach.center = new Vector3(0f, .9f, 0f);
            reach.radius = .45f;
            reach.height = 1.8f;
            person.AddComponent<Fence>().Configure(band, settings, EventAssets.Wanted());
            Debug.Log($"Alarma: reducidor a {Vector2.Distance(new Vector2(best.x, best.z), origin):0} m de la guarida, en {best}.");
            return best;
        }

        // Volumen del interior de la casa, en el espacio de la guarida (sigue su giro), un poco más chico que el edificio.
        private static void SaveZone(GameObject hideout, BandEconomy band)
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
        }

        // El reducidor en el mapa y el minimapa (se puede viajar a él). Usa el ícono de la guarida en verde dinero hasta
        // que exista uno propio.
        private static void MarkOnMap(CityMapDefinition map, Vector3 position)
        {
            var hideout = map.Category("escondite") ?? throw new InvalidOperationException("El mapa no tiene la categoría escondite.");
            map.Categories = map.Categories.Append(new MapCategory
            {
                Id = "reducidor", Label = "Reducidor", Group = hideout.Group, Icon = hideout.Icon, Color = new Color32(114, 214, 120, 255)
            }).ToArray();
            map.Places = map.Places.Append(new MapPlace { Category = "reducidor", Name = "Reducidor (vende el botín)", Position = position }).ToArray();
            EditorUtility.SetDirty(map);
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
