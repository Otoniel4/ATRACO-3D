using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Alarma.AI.CityLife;
using Alarma.AI.Street;

namespace Alarma.City.Editor
{
    // Locales con interior: a cada local con modelo propio le arma la rutina de compra con el sistema de CityLifeR5
    // (puntos, cuadrícula interior, ajustes de tienda y cajero). El resto del personal lo pone City25Staff; los clientes, SidewalkPopulation.
    internal static class City25Shops
    {
        private const float Step = .5f, Clearance = .3f, BodyRadius = .23f;

        public static (ShopActivity[] shops, ShopDoor[] doors) Build(string folder, City25World.Result world, ShopLayouts layouts,
            PedestrianActor[] civilians, CityBusinessUniforms wardrobe)
        {
            var shops = new List<ShopActivity>(); var doors = new List<ShopDoor>();
            Physics.SyncTransforms();
            var staff = City25Staff.Load(layouts.shops, wardrobe);
            var (menus, dishes) = City25Products.LoadRestaurantMenus();
            var restaurantInteriors = City25RestaurantMenu.Prepare();
            var extensions = City25UpperShops.Load().ToDictionary(plan => plan.kind);
            var merchandise = City25RetailStock.Load().ToDictionary(plan => plan.kind);
            int index = 0, employees = 0;
            foreach (var (data, instance) in world.Places)
            {
                var layout = layouts.shops.FirstOrDefault(l => l.kind == data.place.kind);
                var door = instance.GetComponent<ShopDoor>();
                if (layout == null || door == null) continue;
                if (layout.kind == "comida") restaurantInteriors.Install(instance.transform, data.place.name);
                extensions.TryGetValue(layout.kind, out var upper);
                if (upper != null) City25UpperShops.Install(instance.transform, upper);
                merchandise.TryGetValue(layout.kind, out var stock);
                if (stock != null) City25RetailStock.Install(instance.transform, stock);
                var menu = menus.FirstOrDefault(item => item.name == data.place.name);
                var activity = Activity(folder, data, instance.transform, layout, door, civilians, index, staff, menu, dishes, upper, stock);
                employees += staff.Place(instance.transform, activity.transform, layout, civilians, index++);
                shops.Add(activity);
                doors.Add(door);
            }
            Debug.Log($"Personal de locales: {shops.Sum(s => s.CheckoutCount)} cajas atendidas y {employees} empleados más en sus puestos.");
            return (shops.ToArray(), doors.ToArray());
        }

        private static ShopActivity Activity(string folder, CityObject data, Transform shop, ShopLayout layout, ShopDoor door,
            PedestrianActor[] civilians, int index, City25Staff team, City25Products.RestaurantMenu menu, ShopProductDefinition[] dishes,
            City25UpperShops.LevelPlan upper, City25RetailStock.Plan stock)
        {
            string id = data.place.name;
            bool fitting = layout.fitting_rooms is { Length: > 0 };
            bool food = layout.kind == "comida";
            var root = new GameObject("Rutina de compra").transform; root.SetParent(shop, false);
            var graph = ScriptableObject.CreateInstance<TrafficGraph>();
            graph.Cells = Cells(shop, layout, upper?.footprint.Bounds);
            if (upper != null) City25UpperShops.Connect(shop, graph, upper);
            if (food)
            {
                ConnectWaiter(shop, graph);
                ConnectCleaner(shop, graph);
            }
            AssetDatabase.CreateAsset(graph, folder + "/Data/Traffic_" + index + ".asset");
            var traffic = root.gameObject.AddComponent<CityTrafficController>(); traffic.Configure(graph, .42f); // un paso de 0,5 m cada 0,42 s: unos 1,2 m/s, paso normal
            var activity = root.gameObject.AddComponent<ShopActivity>(); activity.ConfigureTraffic(traffic);
            Transform[] Snap(string name, float[] p) => Points(p, 2).Select((v, i) => Marker(root, shop, $"{name}_{i}", v, graph)).ToArray();
            Transform Free(string name, float[] p, int stride) => Marker(root, shop, name, Points(p, stride)[0], null);
            var walk = Snap("Walk", layout.sidewalk); var entry = Snap("Entry", layout.entry); var exit = Snap("Exit", layout.exit);
            var queue = Snap("Queue", layout.queue);
            var browse = Snap("Browse", food ? new[] { -3f, -3f, 0f, -3f, 2.5f, -3.5f } : layout.stations);
            var destinations = food ? new[] { new Vector3(-3f, 2.95f, -6.45f), new Vector3(0f, 2.95f, -6.45f),
                new Vector3(2.5f, 2.95f, -6.45f) } : Points(layout.products, 3);
            if (stock != null) City25RetailStock.PositionGroundSlots(stock, destinations);
            var products = destinations.Select((v, i) => Marker(root, shop, "Product_" + i, v, null)).ToArray();
            if (layout.kind == "supermercado")
                for (int i = 0; i < products.Length; i++)
                {
                    Vector3 local = shop.InverseTransformPoint(products[i].position);
                    if (local.y > .91f) continue;
                    var tray = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tray.name = "Expositor de recogida";
                    UnityEngine.Object.DestroyImmediate(tray.GetComponent<Collider>());
                    tray.transform.SetParent(products[i], false);
                    tray.transform.localPosition = Vector3.up * .075f;
                    tray.transform.localScale = new Vector3(.29f, .15f, .29f);
                    products[i].position += Vector3.up * .15f;
                    tray.transform.localPosition -= Vector3.up * .15f;
                }
            if (layout.kind == "joyeria")
                foreach (var product in products)
                {
                    Vector3 point = shop.InverseTransformPoint(product.position);
                    point.y = 1.344f; // La pieza manipulable está sobre el cristal, no dentro de la vitrina cerrada.
                    product.position = shop.TransformPoint(point);
                }
            if (upper != null)
            {
                browse = browse.Concat(upper.stations.Select((display, i) =>
                    Marker(root, shop, "Galeria_" + i, display.stand, graph))).ToArray();
                products = products.Concat(upper.stations.Select((display, i) =>
                    Marker(root, shop, "Producto_Galeria_" + i, display.item, null))).ToArray();
                activity.ConfigureUpperStations(upper.stations.Length);
            }
            var tasks = ScriptableObject.CreateInstance<ShopTaskSettings>();
            tasks.ShopId = id; tasks.ProductName = layout.product_name; tasks.PriceCents = layout.price_cents; tasks.CustomerWalletCents = Math.Max(200000, layout.price_cents * 3); tasks.InitialStock = 500;
            tasks.IsWithdrawal = layout.kind == "banco";
            tasks.VaryPurchaseStation = layout.kind == "minimarket";
            tasks.Animation = AssetDatabase.LoadAssetAtPath<ShopAnimationProfile>("Assets/Party/Data/ShopAnimations/" + layout.kind + ".asset")
                ?? throw new InvalidOperationException("Falta el perfil de atención de " + layout.kind);
            if (tasks.IsWithdrawal) tasks.ProductName = "Retiro de efectivo";
            tasks.ProductPrefab = Prop(layout.product); tasks.MoneyPrefab = Prop("CashStack"); tasks.ReceiptPrefab = Receipt(folder);
            if (food && menu == null) throw new InvalidOperationException($"Falta la carta de {id}.");
            tasks.Products = food ? menu.products.Select(product => dishes.Single(dish => dish.Id == product)).ToArray()
                : City25Products.Load(layout.kind);
            if (layout.kind == "minimarket")
                tasks.Products = tasks.Products.Append(dishes.Single(dish => dish.Id == "CafeTapa")).ToArray();
            if (!tasks.IsWithdrawal)
            {
                tasks.MoneyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Party/Art/Props/ShopObjects/Billete_Alarma.fbx")
                    ?? throw new InvalidOperationException("Falta el billete de las compras.");
                tasks.MoneyHand = AssetDatabase.LoadAssetAtPath<HandPose>("Assets/Party/Art/Props/ShopObjects/HandPoses/Mercado_Billetes.asset");
                tasks.MoneyReceiveHand = AssetDatabase.LoadAssetAtPath<HandPose>("Assets/Party/Art/Props/ShopObjects/HandPoses/Recibir_Billetes.asset");
            }
            if (tasks.Products.Length == 0) throw new InvalidOperationException("Negocio sin catálogo: " + layout.kind);
            if (layout.kind == "joyeria")
            {
                tasks.ProductContainer = JewelrySaleCase(folder);
                if (products.Length > 1) AddWindowDisplays(products[1], browse[1], tasks);
            }
            if (!tasks.IsWithdrawal) tasks.ProductPrefab = tasks.Products[0].Model;
            else
            {
                // Se conserva el retiro de efectivo; los documentos se entregan en el sobre propio.
                tasks.ReceiptPrefab = tasks.Products.First(p => p.Id == "Sobre").Model;
                City25Products.BankDisplay(shop, tasks.Products, tasks.Animation.CounterCenter);
            }
            AssetDatabase.CreateAsset(tasks, folder + "/Data/Shop_" + index + ".asset");
            activity.Configure(walk, entry, browse, queue, exit, products, Marker(root, shop, "Counter", Stand(tasks.Animation, true), graph), Free("Scan", layout.scan, 3), Free("Receipt", layout.receipt, 3), Free("Till", layout.till, 3), tasks);
            if (stock != null) City25RetailStock.ConfigureSlots(stock, activity, upper?.stations.Length ?? 0);
            if (fitting) ConfigureFitting(activity, root, shop, layout, graph, team.ShirtSlots());
            if (!tasks.IsWithdrawal && !food) root.gameObject.AddComponent<ShopStockDisplay>();
            // Cajero de la caja principal: un civil del elenco detrás del mostrador mirando hacia el escáner.
            int primaryPost = Array.FindIndex(layout.staff, post => post.role == City25Staff.CashierRole);
            int variant = City25Staff.CastIndex(civilians.Length, index, Mathf.Max(0, primaryPost));
            if (layout.kind == "ropa") variant = CivilianIndex(civilians, "NPC02_Denim", variant);
            var cashier = Cashier(root, shop, civilians[variant], shop.TransformPoint(Stand(tasks.Animation, false)), shop.TransformPoint(tasks.Animation.CounterCenter));
            activity.ConfigureStaff(variant, door, Grip(cashier));
            team.DressCashier(cashier.gameObject, civilians[variant].name, layout);
            if (tasks.IsWithdrawal) EquipBankTeller(shop, root, activity, cashier, 0, tasks.Animation.CounterCenter);
            // Cajas extra (supermercado, banco): una por cada puesto «cajero», con la caja principal trasladada hasta ese
            // puesto. Cada una tiene su fila, su mostrador y su cajero, y los clientes van a la que tiene menos gente.
            var extra = new List<CheckoutStation>();
            var extraCashiers = new List<PedestrianActor>();
            foreach (var (k, shift) in LaneOffsets(layout))
            {
                var post = layout.staff[k];
                int candidate = City25Staff.CastIndex(civilians.Length, index, k);
                if (layout.kind == "ropa") candidate = CivilianIndex(civilians, "NPC04_Lavender", candidate);
                var person = civilians[candidate];
                Vector3 offset = new Vector3(shift.x, 0f, shift.y);
                int lane = extra.Count + 1;
                CheckoutStation station;
                int before = root.childCount;
                try
                {
                    station = new CheckoutStation
                    {
                        queue = ExtraQueue(layout, shift).Select((v, i) => Marker(root, shop, $"Queue{lane}_{i}", v, graph)).ToArray(),
                        counter = Marker(root, shop, $"Counter{lane}", Stand(tasks.Animation, true) + offset, graph),
                        scan = Marker(root, shop, $"Scan{lane}", Points(layout.scan, 3)[0] + offset, null),
                        receipt = Marker(root, shop, $"Receipt{lane}", Points(layout.receipt, 3)[0] + offset, null),
                        till = Marker(root, shop, $"Till{lane}", Points(layout.till, 3)[0] + offset, null),
                    };
                }
                catch (InvalidOperationException problem)
                {
                    // Sin lugar para su fila: el cajero queda en su puesto, quieto, y el local atiende con las demás cajas.
                    Debug.LogWarning($"{shop.name}: la caja del puesto {k} no se habilitó ({problem.Message}).");
                    for (int c = root.childCount - 1; c >= before; c--) UnityEngine.Object.DestroyImmediate(root.GetChild(c).gameObject);
                    var idle = Cashier(root, shop, person, shop.TransformPoint(new Vector3(post.x, .1f, post.z)), shop.TransformPoint(Points(layout.scan, 3)[0] + offset));
                    idle.name = "Apoyo de atención · " + person.name;
                    team.DressPost(idle.gameObject, person.name, post, layout.kind);
                    City25Staff.AddWork(idle, activity);
                    continue;
                }
                var lanePerson = Cashier(root, shop, person, shop.TransformPoint(Stand(tasks.Animation, false) + offset), shop.TransformPoint(tasks.Animation.CounterCenter + offset));
                station.cashierGrip = Grip(lanePerson);
                team.DressPost(lanePerson.gameObject, person.name, post, layout.kind);
                if (tasks.IsWithdrawal) EquipBankTeller(shop, root, activity, lanePerson, lane, tasks.Animation.CounterCenter + offset);
                extra.Add(station);
                extraCashiers.Add(lanePerson);
            }
            if (upper != null && upper.checkouts.Length > 0)
            {
                activity.ConfigureUpperCheckouts(extra.Count + 1);
                Vector3 scanPoint = Points(layout.scan, 3)[0];
                foreach (var upstairs in upper.checkouts)
                {
                    int lane = extra.Count + 1;
                    Vector3 offset = upstairs.surface - tasks.Animation.CounterCenter;
                    var prefab = civilians[(variant + lane * 3) % civilians.Length];
                    var clerk = Cashier(root, shop, prefab, shop.TransformPoint(Stand(tasks.Animation, false) + offset),
                        shop.TransformPoint(upstairs.surface));
                    clerk.name = "Cajero planta alta";
                    team.DressCashier(clerk.gameObject, prefab.name, layout);
                    City25Office.Install(clerk.gameObject, root,
                        shop.TransformPoint(upstairs.surface + new Vector3(.05f, .001f, -.335f)), activity, lane);
                    var stops = upstairs.queue.Select((p, i) => Marker(root, shop, $"Queue{lane}_{i}", p, graph)).ToArray();
                    extra.Add(new CheckoutStation
                    {
                        queue = stops, counter = stops[0], cashierGrip = Grip(clerk),
                        scan = Marker(root, shop, $"Scan{lane}", scanPoint + offset, null),
                        receipt = Marker(root, shop, $"Receipt{lane}", Points(layout.receipt, 3)[0] + offset, null),
                        till = Marker(root, shop, $"Till{lane}", Points(layout.till, 3)[0] + offset, null),
                    });
                    extraCashiers.Add(clerk);
                }
            }
            activity.ConfigureCheckouts(extra.ToArray());
            for (int lane = 0; lane < activity.CheckoutCount; lane++)
            {
                var station = activity.Checkout(lane);
                Vector3 offset = shop.InverseTransformPoint(station.scan.position) - Points(layout.scan, 3)[0];
                var workspace = Marker(root, shop, "Contacto_Caja_" + lane, tasks.Animation.CounterCenter + offset, null);
                workspace.rotation = Quaternion.LookRotation(shop.TransformDirection(tasks.Animation.CounterNormal));
                activity.ConfigureWorkspace(lane, workspace);
                station.scan.position = layout.kind == "supermercado" ? ScannerSurface(shop, workspace)
                    : layout.kind == "joyeria" || fitting ? PlaceTableReader(workspace, fitting ? "Lector de etiquetas" : "Lector de joyería")
                    : workspace.position;
                if (layout.kind == "supermercado") City25MarketFinishes.MarkHandlingArea(workspace, folder);
                if (food) ConfigureRestaurantRegister(shop, station.scan, offset);
                station.Till.position = workspace.position - workspace.forward * .25f + workspace.right * .055f + Vector3.up * .10f;
                if (!tasks.IsWithdrawal) AddCashDrawer(station.Till, workspace, tasks.Animation.CounterWidth);
            }

            // Cada cajero se mueve solo mientras atiende a un cliente de su caja; sin cliente espera quieto.
            cashier.gameObject.AddComponent<CashierPresentation>().Configure(activity, 0);
            City25Staff.AddWork(cashier, activity);
            for (int lane = 0; lane < extraCashiers.Count; lane++)
            {
                extraCashiers[lane].gameObject.AddComponent<CashierPresentation>().Configure(activity, lane + 1);
                City25Staff.AddWork(extraCashiers[lane], activity);
            }
            if (upper != null)
                foreach (var desk in upper.work)
                {
                    var prefab = civilians[(variant + 7) % civilians.Length];
                    Vector3 feet = desk - Vector3.up * 1.035f - Vector3.forward * .69f;
                    var clerk = Cashier(root, shop, prefab, shop.TransformPoint(feet), shop.TransformPoint(desk));
                    clerk.name = "Empleado de tesorería";
                    team.DressCashier(clerk.gameObject, prefab.name, layout);
                    City25Office.Install(clerk.gameObject, root,
                        shop.TransformPoint(desk + new Vector3(.15f, .001f, -.245f)));
                }
            if (food) ConfigureDining(activity, root, shop, graph);
            return activity;
        }

        private static void EquipBankTeller(Transform shop, Transform root, ShopActivity activity, PedestrianActor teller,
            int lane, Vector3 counter)
        {
            var surface = new Vector3(counter.x + .05f, 1.101f, counter.z - .345f);
            City25Office.Install(teller.gameObject, root, shop.TransformPoint(surface), activity, lane);
        }

        private static void ConfigureRestaurantRegister(Transform shop, Transform contact, Vector3 offset)
        {
            var register = shop.GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(part => part.name.StartsWith("Register", StringComparison.Ordinal));
            if (register == null) return;
            if (offset.sqrMagnitude > .01f)
            {
                register = UnityEngine.Object.Instantiate(register, register.transform.parent);
                register.name = "Segunda caja del restaurante";
                register.transform.position += shop.TransformVector(offset + Vector3.back * .14f);
            }
            var bounds = register.bounds;
            contact.position = bounds.center - shop.forward * .11f;
            contact.position = new Vector3(contact.position.x, bounds.max.y + .015f, contact.position.z);
        }

        private static void ConfigureDining(ShopActivity activity, Transform root, Transform shop, TrafficGraph graph)
        {
            var seats = new List<ShopDiningSeat>();
            var usedApproaches = new HashSet<Vector3>();
            var cleaningApproaches = new Dictionary<Vector3, Transform>();
            void Add(int table, Vector3 approach, Vector3 cushion, Vector3 meal, Vector3 facing,
                Vector3 cleaningAccess, Vector3 cleaningStand, bool served = false)
            {
                string name = $"Mesa_{table}_Plaza_{seats.Count + 1}";
                var stand = Marker(root, shop, name + "_Acceso", approach, graph);
                if (!usedApproaches.Add(stand.position))
                    throw new InvalidOperationException($"{shop.name}: dos asientos comparten el acceso {stand.position}.");
                var seat = Marker(root, shop, name + "_Asiento", cushion, null);
                seat.rotation = Quaternion.LookRotation(shop.TransformDirection(facing));
                var plate = Marker(root, shop, name + "_Pedido", meal, null);
                plate.rotation = seat.rotation;
                var service = served ? Marker(root, shop, name + "_Entrega", new Vector3(meal.x - .16f, .1f, .51f), graph) : null;
                Transform access;
                if (served) access = service;
                else if (!cleaningApproaches.TryGetValue(cleaningAccess, out access))
                {
                    access = ConnectCleaningAccess(root, shop, graph, cleaningAccess, name + "_Limpieza");
                    cleaningApproaches.Add(cleaningAccess, access);
                }
                var work = Marker(root, shop, name + "_DePie", cleaningStand, null);
                seats.Add(new ShopDiningSeat(stand, seat, plate, table, service, access, work));
            }

            void Booth(int table, float z)
            {
                foreach (int side in new[] { -1, 1 })
                    Add(table, new Vector3(7.25f, .1f, z + side * .75f),
                        new Vector3(8.18f, .46f, z + side * .75f),
                        new Vector3(8.03f, .77f, z + side * .17f), Vector3.back * side,
                        new Vector3(7.40f, .10f, z), new Vector3(7.68f, .10f, z));
            }

            void Communal(int table, int stool, int side)
            {
                float z = 4.9f - stool * .75f;
                float mealX = -3.6f + .30f * side;
                float endX = side == 1 ? -3.5f : -4f;
                Add(table, new Vector3(-3.6f + 1.5f * side, .1f, z),
                    new Vector3(-3.6f + .80f * side, .65f, z),
                    new Vector3(mealX, 1.049f, stool == 5 ? .90f : z), Vector3.left * side,
                    stool == 5 ? new Vector3(endX, .10f, .51f)
                        : new Vector3(-3.6f + 1.22f * side, .10f, z + .375f),
                    stool == 5 ? new Vector3(endX, .10f, .65f)
                        : new Vector3(-3.6f + .76f * side, .10f, z + .375f),
                    served: stool == 5);
            }

            Booth(1, 6.6f);
            foreach (int stool in new[] { 0, 2 })
            {
                Communal(2, stool, -1);
                Communal(2, stool, 1);
            }
            Communal(3, 3, -1);
            Communal(3, 3, 1);
            Communal(3, 5, 1);
            Communal(3, 5, -1);
            Booth(4, 3.6f);
            Booth(5, .6f);

            var counterExits = new Transform[activity.CheckoutCount];
            for (int lane = 0; lane < counterExits.Length; lane++)
            {
                var checkout = activity.Checkout(lane);
                Vector3 stand = shop.InverseTransformPoint(checkout.counter.position);
                stand.x += lane == 0 ? -1f : 1f;
                stand.z += .55f;
                counterExits[lane] = Marker(root, shop, $"Salida_Caja_{lane + 1}", stand, graph);
            }
            activity.ConfigureDining(seats.ToArray(), counterExits);
            EditorUtility.SetDirty(graph);
            AssetDatabase.SaveAssetIfDirty(graph);
        }

        private static Transform ConnectCleaningAccess(Transform root, Transform shop, TrafficGraph graph, Vector3 local, string name)
        {
            Vector3 world = shop.TransformPoint(local);
            int approach = graph.Nearest(world, .81f);
            if (approach < 0) throw new InvalidOperationException($"{shop.name}: falta el paso hacia {name}.");
            if ((graph.Cells[approach].Position - world).sqrMagnitude > .025f * .025f)
            {
                graph.Cells[approach].Links = graph.Cells[approach].Links.Append(graph.Count).ToArray();
                graph.Cells = graph.Cells.Append(new TrafficCell { Position = world, Links = new[] { approach } }).ToArray();
            }
            return Marker(root, shop, name, local, graph);
        }

        private static void ConnectWaiter(Transform shop, TrafficGraph graph)
        {
            int aisle = graph.Nearest(shop.TransformPoint(new Vector3(-6.5f, .10f, -6f)), .12f);
            if (aisle < 0) throw new InvalidOperationException($"{shop.name}: falta el pasillo al lado de Retiro.");
            int corner = graph.Cells.Length;
            graph.Cells[aisle].Links = graph.Cells[aisle].Links.Append(corner).ToArray();
            graph.Cells = graph.Cells.Concat(new[]
            {
                new TrafficCell { Position = shop.TransformPoint(new Vector3(-6.29f, .10f, -6.51f)), Links = new[] { aisle, corner + 1 } },
                new TrafficCell { Position = shop.TransformPoint(City25RestaurantWork.DispatchPosition), Links = new[] { corner } }
            }).ToArray();
            foreach (float x in new[] { -4f, -3.5f })
            {
                int end = graph.Nearest(shop.TransformPoint(new Vector3(x, .10f, 0f)), .12f);
                if (end < 0) throw new InvalidOperationException($"{shop.name}: falta el acceso del encargado a la mesa.");
                graph.Cells[end].Links = graph.Cells[end].Links.Append(graph.Count).ToArray();
                graph.Cells = graph.Cells.Append(new TrafficCell
                {
                    Position = shop.TransformPoint(new Vector3(x, .10f, .51f)), Links = new[] { end }
                }).ToArray();
            }
        }

        private static void ConnectCleaner(Transform shop, TrafficGraph graph)
        {
            int aisle = graph.Nearest(shop.TransformPoint(new Vector3(-7.5f, .10f, -6f)), .12f);
            if (aisle < 0) throw new InvalidOperationException($"{shop.name}: falta el pasillo de acceso a Lavado.");
            Vector3[] route =
            {
                new(-7.50f, .10f, -6.45f), new(-7.55f, .10f, -6.91f), new(-7.55f, .10f, -7.37f),
                new(-7.55f, .10f, -7.82f), new(-7.93f, .10f, -7.82f), City25RestaurantWork.CleanerPosition
            };
            int first = graph.Count;
            graph.Cells[aisle].Links = graph.Cells[aisle].Links.Append(first).ToArray();
            graph.Cells = graph.Cells.Concat(route.Select((point, i) =>
            {
                int previous = i == 0 ? aisle : first + i - 1;
                return new TrafficCell
                {
                    Position = shop.TransformPoint(point),
                    Links = i + 1 == route.Length ? new[] { previous } : new[] { previous, first + i + 1 }
                };
            })).ToArray();
        }

        private static int CivilianIndex(PedestrianActor[] civilians, string model, int fallback)
        {
            int index = Array.FindIndex(civilians, person => person.name == model);
            return index >= 0 ? index : fallback;
        }

        private static void ConfigureFitting(ShopActivity activity, Transform root, Transform shop, ShopLayout layout,
            TrafficGraph graph, string[] shirtSlots)
        {
            var parts = shop.GetComponentsInChildren<Transform>(true);
            var catalog = activity.Tasks.Products.ToDictionary(product => product.Id);
            var displays = layout.station_products.Select(items => items.Split('|')).ToArray();
            if (displays.Length != activity.StationCount || displays.SelectMany(items => items).Any(id => !catalog.ContainsKey(id)))
                throw new InvalidOperationException($"{shop.name}: el catálogo y los expositores de ropa no coinciden.");
            int wearables = displays.TakeWhile(items => items.All(id => catalog[id].CanTryOn)).Count();
            var palette = new[] { "Arcilla", "Ciruela", "Denim", "Arena", "Bosque", "Oliva", "Crema", "Pizarra" }
                .Take(wearables)
                .Select(color => AssetDatabase.LoadAssetAtPath<Material>($"{City25Paths.Kit}/Materials/Alarma_Moda_Tela_{color}.mat")
                    ?? throw new InvalidOperationException("Falta el material de ropa Moda_Tela_" + color)).ToArray();
            var rooms = layout.fitting_rooms.Select((room, i) =>
            {
                var curtain = parts.FirstOrDefault(piece => piece.name == room.curtain)
                    ?? throw new InvalidOperationException($"{shop.name}: falta la cortina de probador {room.curtain}.");
                var stand = Marker(root, shop, $"Probador_{i + 1}_Interior", Local(room.stand, .1f), graph);
                var entrance = Marker(root, shop, $"Probador_{i + 1}_Acceso", Local(room.entrance, .1f), graph);
                var barrier = Marker(root, shop, $"Probador_{i + 1}_Cortina", Local(room.barrier, 1.25f), null);
                barrier.rotation = shop.rotation;
                var box = barrier.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(1.98f, 2.25f, .075f);
                return new ShopFittingRoom(stand, entrance, curtain, box);
            }).ToArray();
            activity.ConfigureFittingRooms(rooms, palette, shirtSlots, layout.station_products);
            foreach (float z in new[] { -6.3f, -.2f, 6f })
            {
                var lamp = Marker(root, shop, "Luz de sala", new Vector3(0f, 3.9f, z), null).gameObject.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.color = new Color(1f, .91f, .80f);
                lamp.intensity = 1.35f;
                lamp.range = 10f;
                lamp.shadows = LightShadows.None;
            }
        }

        private static void AddWindowDisplays(Transform product, Transform visitor, ShopTaskSettings tasks)
        {
            Vector3 facing = Vector3.ProjectOnPlane(visitor.position - product.position, Vector3.up).normalized;
            if (facing.sqrMagnitude < .001f) facing = product.forward;
            Vector3 along = Vector3.Cross(Vector3.up, facing);
            Quaternion rotation = Quaternion.LookRotation(facing);
            var selected = tasks.Products.Where(item => item.Id is "PendientesLuna" or "BrocheAurora").ToArray();
            for (int i = 0; i < selected.Length; i++)
            {
                var display = new GameObject("Vitrina de muestra " + selected[i].Id).transform;
                display.SetParent(product, false);
                display.SetPositionAndRotation(product.position + along * (i == 0 ? -.27f : .27f), rotation);
                UnityEngine.Object.Instantiate(tasks.ProductContainer.Model, display, false);
                var jewel = UnityEngine.Object.Instantiate(selected[i].Model, display, false);
                jewel.transform.localPosition = Vector3.up * .020f - selected[i].Support;
            }
        }

        private static ShopProductDefinition JewelrySaleCase(string folder)
        {
            string path = folder + "/Data/EstucheVentaJoyeria.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ShopProductDefinition>(path);
            if (existing != null) return existing;

            var container = ScriptableObject.CreateInstance<ShopProductDefinition>();
            container.Id = "EstucheVentaJoyeria";
            container.Business = "joyeria";
            container.Model = JewelryCheckoutModel("EstucheVentaJoyeria");
            container.RightGrip = new Vector3(.116f, .016f, 0f);
            container.LeftGrip = new Vector3(-.116f, .016f, 0f);
            container.Fingers = container.LeftFingers = Vector3.forward;
            container.PalmNormal = Vector3.left;
            container.LeftNormal = Vector3.right;
            container.Hand = AssetDatabase.LoadAssetAtPath<HandPose>("Assets/Party/Art/Props/ShopObjects/HandPoses/Caja.asset");
            AssetDatabase.CreateAsset(container, path);
            return container;
        }

        private static Vector3 PlaceTableReader(Transform workspace, string label)
        {
            var reader = UnityEngine.Object.Instantiate(JewelryCheckoutModel("LectorJoyeria"), workspace);
            reader.name = label;
            reader.transform.localPosition = new Vector3(.30f, 0f, -.10f);
            return workspace.TransformPoint(new Vector3(.30f, .026f, -.10f));
        }

        private static GameObject JewelryCheckoutModel(string model)
            => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Party/Art/Props/ShopObjects/" + model + ".fbx")
                ?? throw new InvalidOperationException("Falta el modelo de joyería " + model);

        private static Vector3 ScannerSurface(Transform shop, Transform workspace)
        {
            var scanner = shop.GetComponentsInChildren<MeshRenderer>(true)
                .Where(renderer => renderer.name.StartsWith("LaneScanner", StringComparison.Ordinal))
                .OrderBy(renderer => (renderer.bounds.center - workspace.position).sqrMagnitude).FirstOrDefault();
            if (scanner == null || (scanner.bounds.center - workspace.position).sqrMagnitude > .25f) return workspace.position;
            var center = scanner.bounds.center;
            var towardCashier = Vector3.ProjectOnPlane(-workspace.forward, Vector3.up).normalized;
            // El vidrio mide 45 × 35 cm. Leer 10 cm antes del centro deja margen para el envase.
            return new Vector3(center.x, scanner.bounds.max.y, center.z) + towardCashier * .10f;
        }

        private static void AddCashDrawer(Transform cashPoint, Transform workspace, float counterWidth)
        {
            cashPoint.position = workspace.position - workspace.forward * Mathf.Min(.23f, counterWidth * .25f)
                - workspace.right * .22f + Vector3.up * .075f;
            var drawer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            drawer.name = "Cajón de efectivo";
            UnityEngine.Object.DestroyImmediate(drawer.GetComponent<Collider>());
            drawer.transform.SetParent(cashPoint, false);
            drawer.transform.rotation = workspace.rotation;
            drawer.transform.position = cashPoint.position - Vector3.up * .035f;
            drawer.transform.localScale = new Vector3(.24f, .07f, .19f);
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Party/Art/Props/ShopObjects/Materials/R44_dark.mat");
            if (material != null) drawer.GetComponent<Renderer>().sharedMaterial = material;
        }

        // Un civil del elenco como cajero, de pie en su puesto y mirando hacia el escáner.
        private static PedestrianActor Cashier(Transform root, Transform shop, PedestrianActor prefab, Vector3 spot, Vector3 scanner)
        {
            var person = UnityEngine.Object.Instantiate(prefab, root);
            person.name = "Cajero_" + prefab.name; person.enabled = false;
            person.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            foreach (var t in person.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("ShoppingBag_", StringComparison.Ordinal)) t.gameObject.SetActive(false);
            person.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(Vector3.ProjectOnPlane(scanner - spot, Vector3.up)));
            return person;
        }

        private static Vector3 Stand(ShopAnimationProfile profile, bool customer)
        {
            Vector3 normal = profile.CounterNormal.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, normal);
            Vector3 stand = profile.CounterCenter + (normal * (profile.CounterWidth * .5f + .255f) + side * .15f) * (customer ? 1f : -1f);
            stand.y = .1f;
            return stand;
        }

        private static Transform Grip(PedestrianActor person) => person.Grip;

        // Cuadrícula caminable: interior sin obstáculos, el paso de la puerta y una franja de acera enfrente.
        private static TrafficCell[] Cells(Transform shop, ShopLayout layout, float[] stairFootprint = null)
        {
            var points = new HashSet<Vector2Int>();
            float[] w = layout.walkable;
            var blocks = Enumerable.Range(0, layout.obstacles.Length / 4).Select(i => layout.obstacles.Skip(i * 4).Take(4).ToArray()).ToArray();
            if (stairFootprint != null) blocks = blocks.Append(stairFootprint).ToArray();
            void Area(float x0, float z0, float x1, float z1, bool interior)
            {
                for (float x = x0; x <= x1 + .01f; x += Step)
                    for (float z = z0; z <= z1 + .01f; z += Step)
                        if (!interior || !blocks.Any(b => x > b[0] - Clearance && x < b[2] + Clearance && z > b[1] - Clearance && z < b[3] + Clearance))
                            points.Add(new Vector2Int(Mathf.RoundToInt(x / Step), Mathf.RoundToInt(z / Step)));
            }
            Area(w[0], w[1], w[2], w[3], true);
            float side = layout.sidewalk[1];
            Area(-layout.door_width / 2 + .5f, w[3], layout.door_width / 2 - .5f, side, false);
            Area(Mathf.Min(layout.sidewalk[0], layout.sidewalk[2]), side - .5f, Mathf.Max(layout.sidewalk[0], layout.sidewalk[2]), side + .5f, false);
            // Pasillos de las cajas extra: entre cajas de cobro quedan pasillos de 0,9 m que la muestra cada 0,5 m no
            // alcanza. Se abren los casilleros de su fila y su mostrador si todos quedan a un radio de persona de los muebles.
            foreach (var (_, offset) in LaneOffsets(layout))
            {
                Vector3 counter = Points(layout.counter, 2)[0] + new Vector3(offset.x, 0f, offset.y);
                var path = ExtraQueue(layout, offset).Reverse().Append(counter).Select(v => new Vector2(v.x, v.z)).ToArray();
                var carved = new List<Vector2Int>();
                bool clear = true;
                for (int i = 0; i + 1 < path.Length && clear; i++)
                {
                    int samples = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(path[i], path[i + 1]) / (Step * .5f)));
                    for (int k = 0; k <= samples && clear; k++)
                    {
                        Vector2 p = Vector2.Lerp(path[i], path[i + 1], (float)k / samples);
                        var cell = new Vector2Int(Mathf.RoundToInt(p.x / Step), Mathf.RoundToInt(p.y / Step));
                        clear = Gap(cell.x * Step, cell.y * Step, blocks) >= BodyRadius;
                        carved.Add(cell);
                    }
                }
                if (clear) points.UnionWith(carved);
            }
            var list = points.ToList(); var lookup = list.Select((p, i) => (p, i)).ToDictionary(t => t.p, t => t.i);
            bool WalksBetween(Vector2Int from, Vector2Int to)
            {
                if (!lookup.ContainsKey(to)) return false;
                if (layout.fitting_rooms is not { Length: > 0 }) return true;
                float storefront = layout.depth * .5f - .125f;
                if (Mathf.Min(from.y, to.y) * Step < storefront && Mathf.Max(from.y, to.y) * Step >= storefront)
                    return from.x == 0 && to.x == 0;
                return from.x == to.x || from.y == to.y
                    || (lookup.ContainsKey(new Vector2Int(from.x, to.y)) && lookup.ContainsKey(new Vector2Int(to.x, from.y)));
            }
            return list.Select(p => new TrafficCell
            {
                Position = FloorPoint(shop, p, layout.depth * .5f),
                Links = Neighbours(p).Where(n => WalksBetween(p, n)).Select(n => lookup[n]).ToArray()
            }).ToArray();
        }

        // Puesto de cada cajero de caja extra («cajero») y cuánto se traslada la caja principal hasta él.
        private static IEnumerable<(int post, Vector2 offset)> LaneOffsets(ShopLayout layout)
        {
            for (int k = 0; k < layout.staff.Length; k++)
                if (layout.staff[k].role == City25Staff.LaneCashierRole)
                    yield return (k, new Vector2(layout.staff[k].x - layout.cashier[0], layout.staff[k].z - layout.cashier[1]));
        }

        private static IEnumerable<Vector3> ExtraQueue(ShopLayout layout, Vector2 offset)
        {
            if (layout.kind == "banco" && offset.x < 0f)
            {
                // Dos filas separadas en los pasillos que quedan libres entre los muebles del banco.
                float aisle = layout.cashier[0] + offset.x < -3.6f ? -5f : -1.5f;
                return Points(layout.queue, 2).Select(v => new Vector3(aisle, v.y, v.z + offset.y));
            }
            return Points(layout.queue, 2).Select(v => v + new Vector3(offset.x, 0f, offset.y));
        }

        // Distancia de un punto al mueble más cercano (cajas x0, z0, x1, z1).
        private static float Gap(float x, float z, float[][] blocks)
        {
            float best = float.PositiveInfinity;
            foreach (var b in blocks)
            {
                float dx = Mathf.Max(b[0] - x, 0f, x - b[2]), dz = Mathf.Max(b[1] - z, 0f, z - b[3]);
                best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
            }
            return best;
        }

        private static Vector3 FloorPoint(Transform shop, Vector2Int cell, float frontage)
        {
            Vector3 point = shop.TransformPoint(new Vector3(cell.x * Step, .1f, cell.y * Step));
            return cell.y * Step > frontage && SidewalkClearance.TryGround(point, out Vector3 floor) ? floor : point;
        }

        private static IEnumerable<Vector2Int> Neighbours(Vector2Int p)
        {
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) if (dx != 0 || dz != 0) yield return new Vector2Int(p.x + dx, p.y + dz);
        }

        private static Vector3[] Points(float[] p, int stride)
            => Enumerable.Range(0, p.Length / stride).Select(i => stride == 3 ? new Vector3(p[i * 3], p[i * 3 + 2], p[i * 3 + 1]) : new Vector3(p[i * 2], .1f, p[i * 2 + 1])).ToArray();

        private static Vector3 Local(float[] p, float height) => new Vector3(p[0], height, p[1]);

        private static Transform Marker(Transform parent, Transform shop, string name, Vector3 local, TrafficGraph graph)
        {
            var marker = new GameObject(name).transform; marker.SetParent(parent, false);
            marker.position = shop.TransformPoint(local);
            if (graph == null) return marker;
            int cell = graph.Nearest(marker.position, .65f);
            if (cell < 0) throw new InvalidOperationException($"{shop.name}: el punto {name} quedó fuera del suelo caminable.");
            marker.position = graph.Cells[cell].Position;
            return marker;
        }

        private static GameObject Prop(string name)
            => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Party/Art/Props/Prop_" + name + ".fbx") ?? throw new InvalidOperationException("Falta el prop " + name);

        // Boleta: un papel blanco pequeño que el cajero entrega.
        private static GameObject Receipt(string folder)
        {
            string path = folder + "/Prefabs/Boleta.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                UnityEngine.Object.DestroyImmediate(paper.GetComponent<Collider>());
                paper.transform.localScale = new Vector3(.08f, .003f, .15f);
                return PrefabUtility.SaveAsPrefabAsset(paper, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(paper); }
        }
    }
}
