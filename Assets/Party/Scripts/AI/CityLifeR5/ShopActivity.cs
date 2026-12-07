using System;
using UnityEngine;
namespace Alarma.AI.CityLife
{
    [Serializable]
    public sealed class ShopDiningSeat
    {
        [SerializeField] private Transform approach, seat, meal, serviceStand, cleanerAccess, cleanerStand;
        [SerializeField] private int table;

        public ShopDiningSeat(Transform approach, Transform seat, Transform meal, int table, Transform serviceStand = null,
            Transform cleanerAccess = null, Transform cleanerStand = null)
        {
            this.approach = approach;
            this.seat = seat;
            this.meal = meal;
            this.table = table;
            this.serviceStand = serviceStand;
            this.cleanerAccess = cleanerAccess;
            this.cleanerStand = cleanerStand;
        }

        public Transform Approach => approach;
        public Transform Seat => seat;
        public Transform Meal => meal;
        public int Table => table;
        public Transform ServiceStand => serviceStand;
        public Transform CleanerAccess => cleanerAccess;
        public Transform CleanerStand => cleanerStand;
        internal int Furniture => Table == 3 ? 2 : Table; // Las plazas numeradas 2 y 3 usan la misma mesa larga.
    }

    // Puntos de una caja: su fila, dónde se para el cliente, el escáner, la boleta, la caja registradora y la mano del cajero.
    [Serializable]
    public sealed class CheckoutStation
    {
        public Transform[] queue = Array.Empty<Transform>();
        public Transform counter, scan, receipt, till, cashierGrip, workspace;
        public Transform Till => till != null ? till : scan;
    }

    [Serializable]
    public sealed class ShopFittingRoom
    {
        [SerializeField] private Transform stand, entrance, curtain;
        [SerializeField] private BoxCollider barrier;
        [SerializeField] private Vector3 closedScale;
        private bool closed;
        private float open = 1f;

        public ShopFittingRoom(Transform stand, Transform entrance, Transform curtain, BoxCollider barrier)
        {
            this.stand = stand;
            this.entrance = entrance;
            this.curtain = curtain;
            this.barrier = barrier;
            closedScale = curtain.localScale;
            Tick(0f);
        }

        internal Transform Stand => stand;
        internal Transform Entrance => entrance;
        internal void Close(bool value) => closed = value;

        internal void Tick(float dt)
        {
            bool clear = barrier.enabled || !closed || !Physics.CheckBox(barrier.transform.position,
                barrier.size * .5f, barrier.transform.rotation, (1 << 29) | (1 << 30), QueryTriggerInteraction.Ignore);
            open = Mathf.MoveTowards(open, closed && clear ? 0f : 1f, dt * 3.2f);
            curtain.localScale = new Vector3(closedScale.x * Mathf.Lerp(1f, .12f, open), closedScale.y, closedScale.z);
            barrier.enabled = closed && clear && open < .05f;
        }
    }

    public sealed class ShopActivity : MonoBehaviour
    {
        [SerializeField] private Transform[] walkRoute=Array.Empty<Transform>(),entryRoute=Array.Empty<Transform>(),browsePoints=Array.Empty<Transform>(),queuePoints=Array.Empty<Transform>(),exitRoute=Array.Empty<Transform>(),productPoints=Array.Empty<Transform>();
        [SerializeField] private int reservedVariant=9;
        [SerializeField, Min(0)] private int upperStations;
        [SerializeField] private int firstUpperCheckout;
        [SerializeField] private ShopDoor door;
        [SerializeField] private ShopTaskSettings tasks;
        [SerializeField] private Transform counterPoint,scanPoint,cashierGrip,receiptPoint,tillPoint;
        [SerializeField] private int purchaseCount, withdrawalCount, serviceCount, stock,tillCents;
        [SerializeField] private string lastReceipt;
        [SerializeField] private CityTrafficController traffic;
        [SerializeField, Tooltip("Cajas además de la principal (supermercado, banco): cada una con su fila y su cajero.")]
        private CheckoutStation[] extraCheckouts = Array.Empty<CheckoutStation>();
        [SerializeField] private Transform mainWorkspace;
        [SerializeField] private Renderer[] serviceDisplays = Array.Empty<Renderer>();
        [SerializeField] private TextMesh[] serviceLabels = Array.Empty<TextMesh>();
        [SerializeField] private StaffWork[] serviceStaff = Array.Empty<StaffWork>();
        [SerializeField] private BarterExchange[] barterCounters = Array.Empty<BarterExchange>();
        [SerializeField] private ShopFittingRoom[] fittingRooms = Array.Empty<ShopFittingRoom>();
        [SerializeField] private Material[] garmentMaterials = Array.Empty<Material>();
        [SerializeField] private string[] stationProducts = Array.Empty<string>();
        [SerializeField] private bool[] protectedPickups = Array.Empty<bool>();
        [SerializeField] private string[] garmentSlots = Array.Empty<string>();
        private FittingRoomReservations fittingReservations;
        [SerializeField] private ShopDiningSeat[] diningSeats = Array.Empty<ShopDiningSeat>();
        [SerializeField] private int[] tableServiceSeats = Array.Empty<int>();
        [SerializeField] private RestaurantTableCleaner cleaner;
        [SerializeField] private Transform[] diningCounterExits = Array.Empty<Transform>();
        private DiningReservations diningReservations;
        [SerializeField] private RestaurantToolWork barista, dispatch, cook, secondCook;
        [SerializeField] private Transform coffeeStand, coffeeCounter;
        [SerializeField] private Transform foodStand, foodCounter;
        [SerializeField] private Transform[] mealWaiting = Array.Empty<Transform>();
        [SerializeField] private AnimationCurve sitCurve;
        private sealed class MealTicket
        {
            public bool Ready, Failed;
            public int Seat = -1;
            public bool Seated, Assigned, Delivered;
            public GameObject Item;
            public DiningOrderBody Body;
        }
        private readonly System.Collections.Generic.Dictionary<int, MealTicket> meals = new();
        private bool nextCook;

        public void ConfigureFoodPost(string role, RestaurantToolWork staff)
        {
            if (role == "barista") barista = staff;
            else if (role == "despacho") dispatch = staff;
            else if (role == "cocinero") cook = staff;
            else if (role == "cocinera") secondCook = staff;
        }

        public void ConfigureRestaurant(Transform stand, Transform counter, AnimationCurve sitting)
        {
            coffeeStand = stand;
            coffeeCounter = counter;
            sitCurve = sitting;
        }

        public void ConfigureFoodPickup(Transform stand, Transform counter, Transform[] waiting)
        {
            foodStand = stand;
            foodCounter = counter;
            mealWaiting = waiting;
        }

        internal Transform MealCounter(PedestrianRoutine visit) => visit.CoffeeOrder ? coffeeCounter : foodCounter;
        internal float SitAmount(float progress) => sitCurve != null && sitCurve.length > 0 ? sitCurve.Evaluate(progress) : CounterChoreography.Blend(progress);

        internal void PrepareDish(int customer, int menuItem)
        {
            if (meals.ContainsKey(customer) || Service.Find(customer)?.Stage != ShoppingStage.Paid) return;
            var ticket = new MealTicket();
            meals.Add(customer, ticket);
            var dish = tasks.Products[menuItem];
            bool coffee = dish.Id == "CafeTapa";
            var pickup = coffee ? coffeeCounter : foodCounter;
#if UNITY_EDITOR
            LogVisit(customer, $"pagó y espera el pedido ({dish.Id})");
#endif
            bool current() => meals.TryGetValue(customer, out var active) && ReferenceEquals(active, ticket);
            void Ready(bool success, GameObject item, DiningOrderBody body)
            {
                if (!current()) { if (item != null) Destroy(item); return; }
                success = success && (pickup == null || item != null && body?.SettledOnTable == true);
                ticket.Item = item;
                ticket.Body = body;
                ticket.Ready = success;
                ticket.Failed = !success;
#if UNITY_EDITOR
                LogVisit(customer, success ? $"pedido listo en Retiro ({dish.Id})" : $"falló la preparación ({dish.Id})");
#endif
            }
            if (coffee)
            {
                if (barista == null || !barista.Schedule(current, Ready)) Ready(false, null, null);
                return;
            }
            void SendToPickup(bool prepared, GameObject _, DiningOrderBody __)
            {
                if (!current()) return;
                if (!prepared || dispatch == null || !dispatch.Schedule(current, Ready, dish)) Ready(false, null, null);
            }
            var kitchen = nextCook ? secondCook : cook;
            nextCook = !nextCook;
            if (tasks.ShopId.StartsWith("Donas El Patrullero", StringComparison.Ordinal))
            {
                if (cook == null || !cook.Schedule(current, (fried, _, _) =>
                    {
                        if (!current()) return;
                        if (!fried || secondCook == null || !secondCook.Schedule(current, SendToPickup)) Ready(false, null, null);
                    })) Ready(false, null, null);
                return;
            }
            if (kitchen == null || !kitchen.Schedule(current, SendToPickup)) Ready(false, null, null);
        }

        internal void ReadMeal(int customer, PedestrianRoutine visit)
        {
            if (!meals.TryGetValue(customer, out var ticket)) return;
            if (visit.TableService)
            {
                ticket.Seat = visit.DiningSeat;
                ticket.Seated = visit.State == PedestrianState.WaitingAtTable;
            }
            bool missing = ticket.Ready && (visit.TableService || visit.HasMealPickup)
                && (ticket.Item == null || !ticket.Item.activeInHierarchy);
            visit.MealReady = !missing && (visit.TableService ? ticket.Delivered : ticket.Ready);
            visit.MealFailed = ticket.Failed || missing;
        }

        internal (GameObject, DiningOrderBody) ClaimMeal(int customer, bool atTable = false)
        {
            if (!meals.TryGetValue(customer, out var ticket) || !ticket.Ready) return (null, null);
            if (ticket.Item != null && ticket.Body?.SettledOnTable != true) return (null, null);
            if (atTable ? !ticket.Delivered || Service.Find(customer)?.Stage != ShoppingStage.Collected
                : ticket.Assigned || Service.Find(customer)?.Stage != ShoppingStage.Paid) return (null, null);
            meals.Remove(customer);
            return (ticket.Item, ticket.Body);
        }

        internal bool TryAssignDelivery(out TableDelivery delivery)
        {
            foreach (var (customer, ticket) in meals)
            {
                if (ticket.Seat < 0 || !ticket.Seated || !ticket.Ready || ticket.Assigned || ticket.Item == null
                    || ticket.Body?.SettledOnTable != true || !NeedsDelivery(customer)) continue;
                ticket.Assigned = true;
                delivery = new TableDelivery(customer, ticket.Item, ticket.Body, coffeeStand, coffeeCounter, diningSeats[ticket.Seat]);
                return true;
            }
            delivery = default;
            return false;
        }

        internal bool HasTableOrders()
        {
            foreach (var (customer, ticket) in meals)
                if (ticket.Seat >= 0 && !ticket.Failed && !ticket.Assigned && NeedsDelivery(customer)) return true;
            return false;
        }

        internal bool NeedsDelivery(int customer) => Service.Find(customer)?.Stage == ShoppingStage.Paid && meals.ContainsKey(customer);

        internal void FinishDelivery(TableDelivery delivery, bool served)
        {
            if (!meals.TryGetValue(delivery.Customer, out var ticket) || ticket.Item != delivery.Item) return;
            ticket.Delivered = served;
            ticket.Failed = !served;
#if UNITY_EDITOR
            LogVisit(delivery.Customer, served ? $"recibió el café del encargado en la mesa {delivery.Seat.Table}" : "se interrumpió la entrega a mesa");
#endif
        }

        internal void CancelMeal(int customer)
        {
            if (!meals.TryGetValue(customer, out var ticket)) return;
            meals.Remove(customer);
            if (ticket.Item != null) Destroy(ticket.Item);
        }
        private MaterialPropertyBlock serviceDisplayState;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private CheckoutLanes lanes;private ShopService service;private CounterExchange[] exchanges;private CheckoutStation main;
        public int ReservedVariant=>reservedVariant;
        public int CheckoutCount=>barterCounters.Length > 0 ? barterCounters.Length : 1+extraCheckouts.Length;
        // Caja 0 = la principal (campos de siempre); las demás, en el orden de extraCheckouts.
        public CheckoutStation Checkout(int lane)
        {
            if(lane>0 && lane<CheckoutCount)return extraCheckouts[lane-1];
            return main??(main=new CheckoutStation{queue=queuePoints,counter=counterPoint,scan=scanPoint,receipt=receiptPoint,till=tillPoint,cashierGrip=cashierGrip,workspace=mainWorkspace});
        }
        // Filas de todas las cajas, con lugar para la fila más corta.
        public CheckoutLanes Lanes
        {
            get
            {
                if(lanes!=null)return lanes;
                int capacity=queuePoints.Length;
                foreach(var extra in extraCheckouts)capacity=Mathf.Min(capacity,extra.queue.Length);
                return lanes=new CheckoutLanes(CheckoutCount,Mathf.Max(1,capacity));
            }
        }
        public ShopService Service
        {
            get
            {
                if(service==null){service=new ShopService(tasks.ShopId,Lanes,browsePoints.Length,tasks.InitialStock,tasks.PriceCents,tasks.IsWithdrawal);service.Changed+=OnTransaction;}
                return service;
            }
        }
        // Mostrador de cada caja, donde cliente y cajero se pasan producto, dinero y vuelto (fuera de rango: la principal).
        public CounterExchange ExchangeFor(int lane)
        {
            if(exchanges==null || exchanges.Length!=CheckoutCount)
            {
                exchanges=new CounterExchange[CheckoutCount];
                var existing=GetComponents<CounterExchange>();
                for(int i=0;i<exchanges.Length;i++)
                {
                    exchanges[i]=i<existing.Length?existing[i]:gameObject.AddComponent<CounterExchange>();
                    exchanges[i].Configure(this,Checkout(i));
                }
            }
            return exchanges[lane>=0 && lane<exchanges.Length?lane:0];
        }
        public CityTrafficController Traffic=>traffic;
        public void ConfigureTraffic(CityTrafficController controller){traffic=controller;}
        public ShopTaskSettings Tasks=>tasks;
        public bool IsService => tasks != null && tasks.ServiceSeconds.x > 0f;
        public int StationCount=>productPoints.Length;
        public int FittingRoomCount => fittingRooms.Length;
        public int DiningSeatCount => diningSeats.Length;
        internal ShopDiningSeat DiningSeatAt(int index) => diningSeats[index];

        public void ConfigureDining(ShopDiningSeat[] seats, Transform[] counterExits)
        {
            diningSeats = seats;
            diningCounterExits = counterExits;
            var service = new System.Collections.Generic.List<int>();
            for (int i = 0; i < seats.Length; i++)
                if (seats[i].ServiceStand != null) service.Add(i);
            tableServiceSeats = service.ToArray();
            diningReservations = null;
        }

        private DiningReservations Dining => DiningSeatCount == 0 ? null : diningReservations ??=
            new DiningReservations(Points(Array.ConvertAll(diningSeats, seat => seat.Approach)), Points(diningCounterExits),
                Array.ConvertAll(diningSeats, seat => seat.Furniture));

        public void ConfigureCleaning(RestaurantTableCleaner worker) => cleaner = worker;

        private bool HasCleaner => cleaner != null && cleaner.isActiveAndEnabled && cleaner.Registered;

        internal void OpenDiningRoom()
        {
            if (HasCleaner) cleaner.RequestOpening();
        }

        internal void ClearVacatedSeat(int seatIndex, ShoppingPresentation presentation)
        {
            if (!HasCleaner) return;
            var seat = diningSeats[seatIndex];
            if (seat.CleanerStand == null) return;
            if (!presentation.LeaveDishes(seat, out var work)) work = new TableCleanup(seat);
            Dining.MarkDirty(seat.Furniture);
            cleaner.Enqueue(work);
        }

        internal bool CanClean(int furniture) => Dining?.CanClean(furniture) == true;
        internal void FinishCleaning(int furniture) => Dining?.MarkClean(furniture);
        public GameObject ClaimProduct(ShoppingSession session){var display=GetComponent<ShopStockDisplay>();if(display==null){display=gameObject.AddComponent<ShopStockDisplay>();display.Configure(this);}return display.Claim(session);}
        public bool IsConfigured=>tasks!=null && browsePoints.Length>0 && productPoints.Length==browsePoints.Length
            && (IsService ? walkRoute.Length > 0 && entryRoute.Length > 0 && exitRoute.Length > 0 : counterPoint!=null && scanPoint!=null);
        public Transform[] WalkRoute=>walkRoute;
        // De adentro de la puerta a la acera: también es por donde escapan los civiles asustados.
        public Transform[] ExitRoute=>exitRoute;
        public Transform Scan=>scanPoint;
        private readonly System.Collections.Generic.HashSet<PedestrianActor> customers = new();

        internal void EnterCustomer(PedestrianActor person) => customers.Add(person);
        internal void LeaveCustomer(PedestrianActor person) => customers.Remove(person);

        internal Transform CustomerNear(Transform post, float range)
        {
            Transform nearest = null;
            float limit = range * range;
            foreach (var customer in customers)
            {
                if (customer == null || !customer.isActiveAndEnabled || customer.CurrentState is PedestrianState.Inactive
                    or PedestrianState.Completed or PedestrianState.Failed or PedestrianState.Leaving) continue;
                Vector3 offset = customer.transform.position - post.position;
                if (Mathf.Abs(offset.y) > 1.25f || Vector3.Dot(post.forward, offset) < -.25f || offset.sqrMagnitude >= limit) continue;
                nearest = customer.transform;
                limit = offset.sqrMagnitude;
            }
            return nearest;
        }
        public int PurchaseCount=>service?.PurchaseCount??0;
        public event Action<int> PurchaseCompleted;
        public event Action<ShoppingSession,ShopAction> Transaction;
        public void Configure(Transform[] walk,Transform[] entry,Transform[] browse,Transform[] positions,Transform[] exit,Transform[] products,Transform counter,Transform scan,Transform receiptAnchor,Transform till,ShopTaskSettings settings)
        {walkRoute=walk;entryRoute=entry;browsePoints=browse;queuePoints=positions;exitRoute=exit;productPoints=products;counterPoint=counter;scanPoint=scan;receiptPoint=receiptAnchor;tillPoint=till;tasks=settings;}
        public void ConfigureService(Transform[] walk, Transform[] entry, Transform[] exit,
            Transform[] stands, Transform[] contacts, Renderer[] displays, StaffWork[] staff, ShopDoor entrance, ShopTaskSettings settings,
            TextMesh[] labels = null)
        {
            Configure(walk, entry, stands, Array.Empty<Transform>(), exit, contacts, null, null, null, null, settings);
            door = entrance;
            serviceDisplays = displays;
            serviceLabels = labels ?? Array.Empty<TextMesh>();
            serviceStaff = staff;
        }
        internal void AttendService(int station)
        {
            if (serviceStaff.Length == 0) return;
            var worker = serviceStaff[station % serviceStaff.Length];
            if (worker != null && worker.isActiveAndEnabled) worker.Attend();
        }
        internal void AuthorizeService(int station)
        {
            SetServiceDisplay(station, "AUTORIZANDO", new Color(.48f, .70f, 1f));
            AttendService(station);
        }
        public void ConfigureBarter(BarterExchange[] counters) => barterCounters = counters;
        internal BarterExchange BarterAt(int lane) => barterCounters[lane];
        public void ConfigureStaff(int variant,ShopDoor entrance,Transform grip){reservedVariant=variant;door=entrance;cashierGrip=grip;main=null;}
        public void ConfigureCheckouts(CheckoutStation[] extra){extraCheckouts=extra??Array.Empty<CheckoutStation>();lanes=null;exchanges=null;}
        public void ConfigureWorkspace(int lane, Transform workspace)
        {
            if(lane == 0) mainWorkspace = workspace;
            Checkout(lane).workspace = workspace;
        }
        // Quien llega a la puerta la empuja; devuelve true si estaba cerrada (el NPC hace el gesto de abrir).
        public bool PushDoor(Vector3 p){if(door==null || !door.InReach(p))return false;bool closed=!door.IsOpen;door.PushFrom(p);return closed;}
        public ShopDoor Entrance => door;
        public Transform DoorHandle=>door!=null?door.Handle:null;
        public Transform ProductPoint(int station)=>productPoints[station];
        public Transform BrowsePoint(int station)=>browsePoints[station];
        public void ConfigureUpperStations(int count) => upperStations = count;
        public void ConfigureUpperCheckouts(int first) => firstUpperCheckout = first;
        internal Material GarmentMaterial(int station) => station >= 0 && station < garmentMaterials.Length ? garmentMaterials[station] : null;
        internal string ProductIdAt(int station) => station >= 0 && station < stationProducts.Length ? stationProducts[station] : null;
        public void ConfigureStationProducts(string[] options) => stationProducts = options;
        public void ConfigureProtectedPickups(bool[] stations) => protectedPickups = stations;
        internal bool HasProtectedPickup(int station) => station >= 0 && station < protectedPickups.Length && protectedPickups[station];
        internal string[] GarmentSlots => garmentSlots;
        internal Vector3 FittingMirrorFace(int room)
        {
            Transform stand = fittingRooms[room].Stand;
            return stand.position * 2f - fittingRooms[room].Entrance.position;
        }

        public void ConfigureFittingRooms(ShopFittingRoom[] rooms, Material[] materials, string[] slots, string[] products)
        {
            fittingRooms = rooms;
            garmentMaterials = materials;
            garmentSlots = slots;
            stationProducts = products;
            fittingReservations = null;
        }

        private FittingRoomReservations FittingReservations => fittingRooms.Length == 0 ? null : fittingReservations ??=
            new FittingRoomReservations(Points(Array.ConvertAll(fittingRooms, room => room.Stand)),
                Points(Array.ConvertAll(fittingRooms, room => room.Entrance)), (room, closed) => fittingRooms[room].Close(closed));

        // Cada cliente mira algunos puestos ajenos y decide si compra; la semilla hace repetible su visita.
        public PedestrianPlan CreatePlan(PedestrianSettings settings,bool visits,int start,bool oneVisit=false,int? wallet=null,int seed=0,
            bool? wantsToBuy=null, bool alreadyInside=false)
        {
            var walk = Points(walkRoute,start);
            var exit = Points(exitRoute);
            // Al cruzar el umbral exterior, SidewalkWalker toma el movimiento hasta la acera.
            if (oneVisit) Array.Resize(ref walk, 1);
            var random=new System.Random(seed);
            int spendingMoney = wallet ?? tasks.CustomerWalletCents;
            if (IsService)
            {
                if (oneVisit && walk.Length > 0)
                {
                    Array.Resize(ref exit, exit.Length + 1);
                    exit[exit.Length - 1] = walk[0];
                }
                float duration = Mathf.Lerp(tasks.ServiceSeconds.x, tasks.ServiceSeconds.y, (float)random.NextDouble());
                if (alreadyInside && !tasks.RequiresServiceContact) duration *= Mathf.Lerp(.24f, 1f, (seed & 7) / 7f);
                return new PedestrianPlan
                {
                    Walk = walk, Entry = Points(entryRoute), Exit = exit, BrowseStations = Points(browsePoints),
                    ServiceSeconds = barterCounters.Length > 0 ? Mathf.Min(duration, 14f + (seed & 7)) : duration,
                    Barter = barterCounters.Length > 0,
                    RequiresServiceContact = tasks.RequiresServiceContact,
                    Counters = Points(Array.ConvertAll(barterCounters, counter => counter.CustomerStand)),
                    TravelTimeout = settings.TravelTimeout, QueueTimeout = settings.QueueTimeout, WalletCents = spendingMoney,
                    Buys = false, VisitsShop = visits, OneVisit = oneVisit
                };
            }
            bool buys = tasks.IsWithdrawal ? wantsToBuy ?? true
                : spendingMoney >= tasks.PriceCents && (wantsToBuy ?? (random.NextDouble() < settings.BuyChance));
            if (FittingRoomCount > 0) return ClothingPlan(settings, visits, oneVisit, walk, exit, random, buys, spendingMoney, alreadyInside);
            if (DiningSeatCount > 0)
            {
                int dish = random.Next(tasks.Products.Length);
                bool coffee = tasks.Products[dish].Id == "CafeTapa";
                return new PedestrianPlan
                {
                    Walk = walk, Entry = Points(entryRoute), Exit = exit, BrowseStations = Points(browsePoints),
                    Queues = QueuePoints(), Counters = CounterPoints(), Dining = Dining,
                    MenuItem = dish, KitchenRequired = barista != null && cook != null,
                    CoffeePickup = coffee ? Point(coffeeStand) : null,
                    FoodPickup = coffee ? null : Point(foodStand),
                    TableServiceSeats = coffee ? tableServiceSeats : Array.Empty<int>(),
                    MealWaiting = Points(mealWaiting),
                    MealSeconds = buys && random.NextDouble() < .90 ? 48f + (float)random.NextDouble() * 24f : 0f,
                    BrowseSeconds = .9f + (float)random.NextDouble() * 1.6f,
                    TravelTimeout = settings.TravelTimeout, QueueTimeout = QueuePatience(settings, random, oneVisit),
                    Timing = tasks.Animation != null ? tasks.Animation.Timing : CounterTiming.Standard,
                    Buys = buys, VisitsShop = visits, OneVisit = oneVisit, WalletCents = spendingMoney
                };
            }
            int maxLooks = Mathf.Min(settings.MaxLooks, browsePoints.Length - 1);
            if (tasks.IsWithdrawal) maxLooks = 0;
            int minLooks = !buys && oneVisit && maxLooks > 0 ? 1 : 0;
            var chosen = new int[random.Next(minLooks, Math.Max(0, maxLooks) + 1)];
            var remaining = new System.Collections.Generic.List<int>();
            for (int i = 0; i < browsePoints.Length; i++) remaining.Add(i);
            for (int i = 0; i < chosen.Length; i++)
            {
                int index = random.Next(remaining.Count);
                chosen[i] = remaining[index];
                remaining.RemoveAt(index);
            }
            int preferredStation = upperStations > 0 && random.Next(10) < (tasks.IsWithdrawal ? 5 : 4)
                ? browsePoints.Length - upperStations + random.Next(upperStations) : -1;
            if (buys && tasks.VaryPurchaseStation) preferredStation = random.Next(browsePoints.Length);
            return new PedestrianPlan{Walk=walk,Entry=Points(entryRoute),BrowseStations=Points(browsePoints),Queues=QueuePoints(),Counters=CounterPoints(),Exit=exit,
                BrowseSeconds=settings.BrowseSeconds * Mathf.Lerp(.68f, 1.28f, (float)random.NextDouble()),
                TravelTimeout=settings.TravelTimeout,QueueTimeout=QueuePatience(settings, random, oneVisit),
                Timing=tasks.Animation != null ? tasks.Animation.Timing : CounterTiming.Standard,
                FirstUpperStation=upperStations > 0 ? browsePoints.Length - upperStations : -1,
                FirstUpperCheckout=firstUpperCheckout,PreferredStation=preferredStation,Looks=chosen,Buys=buys,
                VisitsShop=visits,OneVisit=oneVisit,WalletCents=spendingMoney};
        }

        private PedestrianPlan ClothingPlan(PedestrianSettings settings, bool visits, bool oneVisit, CityPoint[] walk, CityPoint[] exit,
            System.Random random, bool buys, int wallet, bool alreadyInside)
        {
            bool fitting = buys && garmentMaterials.Length > 0 && random.NextDouble() < .46;
            bool compare = fitting || !buys || random.NextDouble() < .45;
            int preferred = random.Next(fitting ? garmentMaterials.Length : StationCount);
            int count = compare ? Math.Min(Math.Min(2, settings.MaxLooks), StationCount - 1) : 0;
            if (count == 2 && random.Next(2) == 0) count = 1;
            var looks = new int[count];
            var candidates = new System.Collections.Generic.List<(int station, float score)>();
            for (int i = 0; i < browsePoints.Length; i++)
            {
                if (i == preferred) continue;
                float distance = Vector3.Distance(browsePoints[i].position, browsePoints[preferred].position);
                candidates.Add((i, distance + (float)random.NextDouble() * 1.6f));
            }
            candidates.Sort((a, b) => a.score.CompareTo(b.score));
            for (int i = 0; i < count; i++) looks[i] = candidates[count - 1 - i].station;

            float browse = settings.BrowseSeconds * Mathf.Lerp(compare ? .78f : .48f, compare ? 1.38f : .84f, (float)random.NextDouble());
            if (alreadyInside) browse *= Mathf.Lerp(.45f, 1.28f, (float)random.NextDouble());
            return new PedestrianPlan
            {
                Walk = walk, Entry = Points(entryRoute), Exit = exit, BrowseStations = Points(browsePoints),
                Queues = QueuePoints(), Counters = CounterPoints(), Timing = tasks.Animation != null ? tasks.Animation.Timing : CounterTiming.Standard,
                BrowseSeconds = browse, TravelTimeout = settings.TravelTimeout, QueueTimeout = QueuePatience(settings, random, oneVisit),
                FittingRooms = FittingReservations, GarmentStations = garmentMaterials.Length, TryGarment = fitting,
                InspectSeconds = Mathf.Lerp(compare ? 1.3f : .6f, compare ? 2.4f : 1.25f, (float)random.NextDouble()),
                FittingSeconds = Mathf.Lerp(4.2f, 7.6f, (float)random.NextDouble()),
                PreferredStation = preferred, Looks = looks, Buys = buys, VisitsShop = visits, OneVisit = oneVisit, WalletCents = wallet
            };
        }

        private static float QueuePatience(PedestrianSettings settings, System.Random random, bool oneVisit)
            => oneVisit ? Mathf.Min(settings.QueueTimeout, Mathf.Lerp(24f, 42f, (float)random.NextDouble())) : settings.QueueTimeout;
#if UNITY_EDITOR
        public void LogVisit(int customer, string milestone)
        {
            Vector3 location = transform.position;
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, this,
                "[Visitas] {0:F1}s | {1} ({2:F0}, {3:F0}) | NPC {4} | {5}",
                Time.time, tasks.ShopId, location.x, location.z, customer, milestone);
        }
#endif

        private void OnTransaction(ShoppingSession session,ShopAction action)
        {
            purchaseCount=service.PurchaseCount;withdrawalCount=service.WithdrawalCount;serviceCount=service.ServiceCount;stock=service.Stock;tillCents=service.TillCents;lastReceipt=session.ReceiptId??lastReceipt;
#if UNITY_EDITOR
            if (action == ShopAction.Collected || action == ShopAction.ServiceCompleted)
            {
                string milestone = action == ShopAction.ServiceCompleted ? "completó el servicio"
                    : tasks.IsWithdrawal ? "recogió el retiro" : "pagó y recogió la compra";
                LogVisit(session.Customer, milestone);
            }
#endif
            if(action==ShopAction.Paid && !tasks.IsWithdrawal)PurchaseCompleted?.Invoke(PurchaseCount);
            if (IsService) RefreshServiceDisplay(session.Station, action);
            if (action == ShopAction.ServiceCompleted) AttendService(session.Station);
            Transaction?.Invoke(session,action);
        }
        private void RefreshServiceDisplay(int station, ShopAction action)
        {
            switch (action)
            {
                case ShopAction.Reserved:
                    SetServiceDisplay(station, "CONFIRMAR", new Color(.98f, .68f, .23f));
                    break;
                case ShopAction.ServiceCompleted:
                    SetServiceDisplay(station, "APROBADO", new Color(.28f, .82f, .46f));
                    break;
                case ShopAction.Cancelled:
                    SetServiceDisplay(station, "DISPONIBLE", new Color(.59f, .75f, .64f));
                    break;
            }
        }

        private void SetServiceDisplay(int station, string label, Color color)
        {
            if (station < 0 || station >= serviceDisplays.Length || serviceDisplays[station] == null) return;
            var screen = serviceDisplays[station];
            serviceDisplayState ??= new MaterialPropertyBlock();
            screen.GetPropertyBlock(serviceDisplayState);
            serviceDisplayState.SetColor(BaseColor, color);
            screen.SetPropertyBlock(serviceDisplayState);
            if (station < serviceLabels.Length && serviceLabels[station] != null) serviceLabels[station].text = label;
        }
        private CityPoint[][] QueuePoints(){var result=new CityPoint[CheckoutCount][];for(int i=0;i<result.Length;i++)result[i]=Points(Checkout(i).queue);return result;}
        private CityPoint[] CounterPoints(){var result=new CityPoint[CheckoutCount];for(int i=0;i<result.Length;i++){var p=Checkout(i).counter.position;result[i]=new CityPoint(p.x,p.y,p.z);}return result;}
        private static CityPoint? Point(Transform marker)
        {
            if (marker == null) return null;
            var p = marker.position;
            return new CityPoint(p.x, p.y, p.z);
        }

        private static CityPoint[] Points(Transform[] source,int start=0)
        {var result=new CityPoint[source.Length];for(int i=0;i<source.Length;i++){Vector3 p=source[(i+start)%source.Length].position;result[i]=new CityPoint(p.x,p.y,p.z);}return result;}
        private void Update()
        {
            foreach (var room in fittingRooms) room.Tick(Time.deltaTime);
        }

        private void OnDisable()
        {
            service?.Clear();
            foreach (var room in fittingRooms) { room.Close(false); room.Tick(1f); }
        }
    }
}
