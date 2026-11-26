using UnityEngine;

namespace Alarma.AI.CityLife
{
    // Calcula los apoyos y las trayectorias de las manos para una caja.
    [DefaultExecutionOrder(50)]
    public sealed class CounterExchange : MonoBehaviour
    {
        public const float SupermarketDepositDepth = .03f;
        private ShopActivity shop;
        private CheckoutStation station;
        private Transform drop, bag, handoff, cashier;
        private readonly CommerceHandMotion cashierMotion = new CommerceHandMotion();
        private PedestrianReach cashierHand;
        public PedestrianReach CashierHand => cashierHand;
        private Vector3 cashierHome;
        private float cashierActiveUntil;
        private HandGoal cashierGoal;
        private float scanProgress;
        private bool readerConfirmed;
        private ShoppingSession readerSession;
        private Light readerLight;
        private float readerFlashUntil;
        private float depositDepth;
        private ShopAnimationProfile Profile => shop.Tasks.Animation;
        public Quaternion ProductTilt => Quaternion.Euler(0f, 0f,
            Mathf.Sin(Mathf.Clamp01((scanProgress - CounterChoreography.ScanReaderRelease)
                / (CounterChoreography.ScanLanding - CounterChoreography.ScanReaderRelease)) * Mathf.PI)
            * (depositDepth > 0f || shop.DiningSeatCount > 0 ? 0f : Profile != null ? Profile.InspectionTilt : 10f));

        public bool CashierBusy => Time.time < cashierActiveUntil && cashierGoal != HandGoal.None;
        public Vector3 FacingPoint => station.scan.position;
        public Vector3 CustomerForward => -Toward();

        // Distancia del centro del cuerpo al borde del tablero. Con 25,5 cm (el radio completo de la cápsula) el brazo
        // quedaba 8 a 12 cm corto en los mostradores de 95 cm; una persona se arrima al tablero al entregar.
        public const float Standoff = .16f;

        public void Configure(ShopActivity activity, CheckoutStation checkout)
        {
            shop = activity;
            station = checkout;
            depositDepth = shop.Tasks.Products != null && System.Array.Exists(shop.Tasks.Products,
                product => product != null && product.Business == "supermercado") ? SupermarketDepositDepth : 0f;
        }

        public void BindCashier(Transform body, PedestrianReach hand)
        {
            cashier = body;
            cashierHand = hand;
            if (hand != null) station.cashierGrip = hand.PurchaseGrip;
            cashierHome = body.position;
            if (station.workspace != null && hand != null)
            {
                body.rotation = Quaternion.LookRotation(station.workspace.forward);
                Vector3 stand = station.workspace.position - station.workspace.forward * (Profile.CounterWidth * .5f + Standoff);
                stand.y = body.position.y;
                body.position = hand.AlignSurfaceStand(station.workspace.position, stand, station.workspace.forward);
                cashierHome = body.position;
            }
            PlaceAnchors();
        }

        public ExchangeFrame Frame(PedestrianRoutine routine)
            => routine.OrdersFood
                ? CounterChoreography.Order(routine.State, routine.StateSeconds, routine.Timing, routine.Session?.ChangeCents > 0)
                : CounterChoreography.Evaluate(routine.State, routine.StateSeconds, routine.Timing, shop.Tasks.IsWithdrawal,
                routine.Session != null && routine.Session.ChangeCents > 0);

        // Punto al que el cliente se acerca desde su lugar de la fila para alcanzar el mostrador.
        public Vector3 LeanPoint(PedestrianReach hand, Vector3 gripOffset = default, bool twoHands = false, bool collecting = false,
            Vector3? cashContact = null)
        {
            if (station.workspace == null) return station.counter.position;
            Vector3 stand = station.workspace.position + Toward() * (Profile.CounterWidth * .5f + Standoff);
            stand.y = station.counter.position.y;
            Vector3 productPoint = collecting && !shop.Tasks.IsWithdrawal ? Anchor(ItemPlace.Bag).position : station.workspace.position;
            return twoHands && !cashContact.HasValue ? stand
                : hand.AlignSurfaceStand(cashContact ?? productPoint + gripOffset, stand, -Toward());
        }

        public Transform Anchor(ItemPlace place)
        {
            PlaceAnchors();
            switch (place)
            {
                case ItemPlace.Drop: return drop;
                case ItemPlace.Bag: return bag;
                case ItemPlace.Handoff: return handoff;
                case ItemPlace.CashierHand: return station.cashierGrip;
                default: return null;
            }
        }

        public Vector3 TillPosition => station.Till.position;
        public Vector3 CashDepositPoint => shop.Tasks.IsWithdrawal ? TillPosition : TillPosition + Vector3.up * .07f;
        public string ReaderContactDescription { get; private set; }

        public bool WaitingAtReader(PedestrianRoutine routine, Vector3? productSupport)
        {
            if (shop.Tasks.IsWithdrawal || routine.OrdersFood || routine.State != PedestrianState.Scanning) return false;
            if (readerSession != routine.Session)
            {
                readerSession = routine.Session;
                readerConfirmed = false;
            }
            float progress = routine.StateSeconds / Mathf.Max(.1f, routine.Timing.Scan);
            if (progress < CounterChoreography.ScanReader || readerConfirmed) return false;
            if (productSupport.HasValue)
            {
                Vector3 error = productSupport.Value - ScanPath(CounterChoreography.ScanReader);
                float horizontal = Mathf.Sqrt(error.x * error.x + error.z * error.z);
                // El lector detecta el envase cuando pasa por encima de la ventana de escaneo.
                readerConfirmed = horizontal <= .045f && Mathf.Abs(error.y) <= .05f;
                if (!readerConfirmed)
                    ReaderContactDescription = $"el envase está a {horizontal:F3} m del objetivo del lector, desnivel {error.y:F3} m";
            }
            else ReaderContactDescription = "el cajero aún no sostiene el envase";
            if (readerConfirmed) FlashReader();
            return !readerConfirmed;
        }

        private void FlashReader()
        {
            if (readerLight == null)
            {
                var indicator = new GameObject("Confirmación de escaneo");
                indicator.transform.SetParent(station.scan, false);
                indicator.transform.localPosition = Vector3.up * .06f;
                readerLight = indicator.AddComponent<Light>();
                readerLight.type = LightType.Point;
                readerLight.color = new Color(.15f, 1f, .3f);
                readerLight.range = .42f;
                readerLight.intensity = 1.6f;
            }
            readerLight.enabled = true;
            readerFlashUntil = Time.time + .55f;
        }

        // Lo llama el cliente que está en el mostrador (o tomando su producto) en cada cuadro.
        public void Drive(PedestrianRoutine routine, ExchangeFrame frame, PedestrianReach customerHand, Transform pocket, CommerceHandMotion customerMotion,
            Vector3? customerContact = null, Vector3? cashierContact = null, float productHeight = 0f,
            Vector3? customerGrip = null, Vector3? cashierGrip = null, bool twoHands = false)
        {
            var customerTarget = frame.Customer == HandGoal.Bag && routine.HasMealPickup && routine.State == PedestrianState.Collecting
                ? shop.MealCounter(routine) : Target(frame.Customer, routine, pocket);
            float speed = Profile != null ? Profile.HandSpeed : 1.2f;
            float smoothing = Profile != null ? Profile.HandSmoothing : .12f;
            Vector3? customerPoint = frame.Customer == HandGoal.Carry
                ? customerHand.transform.TransformPoint(new Vector3(.24f, 1.22f, .28f))
                : customerTarget != null ? customerTarget.position : (Vector3?)null;
            bool productAction = !shop.Tasks.IsWithdrawal && (routine.State == PedestrianState.PickingUp
                || routine.State == PedestrianState.Placing || routine.State == PedestrianState.Scanning || routine.State == PedestrianState.Collecting);
            if (!shop.Tasks.IsWithdrawal && (routine.State == PedestrianState.Paying || routine.State == PedestrianState.ReceivingReceipt))
            {
                customerHand.UseUprightPayment();
                cashierHand?.UseUprightPayment();
            }
            if (customerPoint.HasValue && productAction && frame.Customer != HandGoal.Carry) customerPoint += customerGrip ?? Vector3.up * productHeight;
            customerMotion.Follow(customerHand, customerContact ?? customerPoint, speed, smoothing, productAction);
            if (routine.HasMealPickup && routine.State == PedestrianState.Collecting) return;
            if (routine.State < PedestrianState.Placing || routine.State > PedestrianState.Collecting) return;
            cashierGoal = cashierContact.HasValue ? HandGoal.Handoff : frame.Cashier;
            cashierActiveUntil = Time.time + .2f;
            var cashierTarget = Target(frame.Cashier, routine, pocket);
            Vector3? cashierPoint = cashierTarget != null ? cashierTarget.position : (Vector3?)null;
            if (frame.Cashier == HandGoal.Till && !shop.Tasks.IsWithdrawal) cashierPoint = CashDepositPoint;
            scanProgress = routine.State == PedestrianState.Scanning ? routine.StateSeconds / Mathf.Max(.1f, routine.Timing.Scan) : 0f;
            bool registeringOrder = routine.OrdersFood && routine.State == PedestrianState.Scanning;
            if (cashierPoint.HasValue && routine.State == PedestrianState.Scanning && !shop.Tasks.IsWithdrawal)
                cashierPoint = registeringOrder
                    ? station.scan.position + Vector3.up * (.022f * Mathf.Pow(Mathf.Cos(scanProgress * 3f * Mathf.PI), 2f))
                    : ScanPath(readerConfirmed ? scanProgress : Mathf.Min(scanProgress, CounterChoreography.ScanReader));
            // El banco cuenta sobre la caja antes de acercar el efectivo a la bandeja.
            if (cashierPoint.HasValue && shop.Tasks.IsWithdrawal && routine.State == PedestrianState.Paying && frame.Cashier == HandGoal.Till)
            {
                float count = Mathf.Clamp01(routine.StateSeconds / Mathf.Max(.1f, routine.Timing.Pay) / (.8f / 3f));
                cashierPoint += Vector3.up * (Mathf.Sin(count * Mathf.PI * 6f) * Mathf.Sin(count * Mathf.PI) * .025f);
            }
            if (cashierPoint.HasValue && productAction && !registeringOrder)
            {
                Vector3 offset = cashierGrip ?? Vector3.up * productHeight;
                cashierPoint += routine.State == PedestrianState.Scanning ? ProductTilt * offset : offset;
            }
            Vector3? goal = cashierContact ?? cashierPoint;
            if (cashier != null && cashierHand != null && station.workspace != null)
            {
                float clearance = depositDepth > 0f && routine.State == PedestrianState.Scanning ? Mathf.Min(.24f, Standoff) : Standoff;
                Vector3 stand = station.workspace.position - Toward() * (Profile.CounterWidth * .5f + clearance);
                stand.y = cashierHome.y;
                if (!twoHands && goal.HasValue) stand = cashierHand.AlignSurfaceStand(goal.Value, stand, Toward());
                cashier.position = Vector3.MoveTowards(cashier.position, stand, Time.deltaTime * .3f);
            }
            cashierMotion.Follow(cashierHand, goal, speed, smoothing, productAction);
        }

        private Vector3 ScanPath(float progress)
        {
            PlaceAnchors();
            float lift = Profile != null ? Profile.InspectionLift : .08f;
            float sweep = Profile != null ? Profile.InspectionSweep : .1f;
            Vector3 side = Vector3.Cross(Vector3.up, Toward());
            float readerClearance = shop.Tasks.ProductContainer != null ? .025f
                : depositDepth > 0f ? Mathf.Max(lift, .15f) : lift;
            Vector3 scanner = station.scan.position + Vector3.up * readerClearance;
            if (progress <= CounterChoreography.ScanReader)
            {
                float t = Mathf.InverseLerp(CounterChoreography.ScanPickup, CounterChoreography.ScanReader, progress);
                if (depositDepth > 0f) return LiftAcross(drop.position, scanner, t, lift);
                return Vector3.Lerp(drop.position, scanner, CounterChoreography.Blend(t))
                    + Vector3.up * Mathf.Sin(Mathf.PI * t) * lift;
            }
            if (progress < CounterChoreography.ScanReaderRelease) return scanner;
            float landing = Mathf.InverseLerp(CounterChoreography.ScanReaderRelease, CounterChoreography.ScanLanding, progress);
            if (depositDepth > 0f) return LiftAcross(scanner, bag.position, landing, lift);
            return Vector3.Lerp(scanner, bag.position, CounterChoreography.Blend(landing))
                + side * (Mathf.Sin(Mathf.PI * landing) * sweep * .3f);
        }

        private static Vector3 LiftAcross(Vector3 start, Vector3 end, float progress, float lift)
        {
            float top = Mathf.Max(start.y, end.y) + lift * .5f;
            var raisedStart = new Vector3(start.x, top, start.z);
            var raisedEnd = new Vector3(end.x, top, end.z);
            if (progress < .25f) return Vector3.Lerp(start, raisedStart, CounterChoreography.Blend(progress * 4f));
            if (progress > .75f) return Vector3.Lerp(raisedEnd, end, CounterChoreography.Blend((progress - .75f) * 4f));
            return Vector3.Lerp(raisedStart, raisedEnd, CounterChoreography.Blend((progress - .25f) * 2f));
        }

        private Transform Target(HandGoal goal, PedestrianRoutine routine, Transform pocket)
        {
            switch (goal)
            {
                case HandGoal.Shelf: return routine.Session != null ? shop.ProductPoint(routine.Session.Station) : null;
                case HandGoal.Drop: return Anchor(ItemPlace.Drop);
                case HandGoal.Bag: return Anchor(ItemPlace.Bag);
                case HandGoal.Handoff: return Anchor(ItemPlace.Handoff);
                case HandGoal.Scanner: return station.scan;
                case HandGoal.Till: return station.Till;
                case HandGoal.Pocket: return pocket;
                default: return null;
            }
        }

        // Los pies permanecen fuera del mueble; el alcance adapta solamente la postura.
        private void Update()
        {
            if (readerLight != null && readerLight.enabled && Time.time >= readerFlashUntil) readerLight.enabled = false;
            if (cashier == null) return;
            if (!CashierBusy) cashierMotion.Release();
        }

        private void OnDisable() { cashierMotion.Release(); cashierActiveUntil = 0f; }

        private Vector3 Toward()
        {
            if (station.workspace != null) return station.workspace.forward;
            Vector3 from = cashier != null ? cashierHome : station.scan.position;
            Vector3 toward = station.counter.position - from;
            toward.y = 0;
            return toward.sqrMagnitude > .0001f ? toward.normalized : transform.forward;
        }

        // Sobre el mostrador: a un lado se deja el producto, al otro queda la compra lista y al centro se pasan billetes.
        // En el banco todo pasa por la bandeja de la ventanilla.
        private void PlaceAnchors()
        {
            if (drop == null)
            {
                drop = new GameObject("Mostrador_Dejar").transform;
                bag = new GameObject("Mostrador_Compra").transform;
                handoff = new GameObject("Mostrador_Entrega").transform;
                foreach (var anchor in new[] { drop, bag, handoff }) anchor.SetParent(transform, true);
            }
            Vector3 scan = station.workspace != null ? station.workspace.position : station.scan.position;
            Vector3 toward = Toward(), side = Vector3.Cross(Vector3.up, toward).normalized;
            foreach (var anchor in new[] { drop, bag, handoff }) anchor.rotation = Quaternion.LookRotation(toward);
            if (shop.Tasks.IsWithdrawal)
            {
                drop.position = bag.position = scan;
                handoff.position = scan;
                return;
            }
            // En la cinta del supermercado el cliente deposita cerca de su borde.
            // El vendedor recoge desde ese mismo apoyo antes de llevarlo al lector.
            drop.position = scan + side * .055f + toward * depositDepth;
            bag.position = depositDepth > 0f
                ? scan - side * .14f + toward * .015f
                : scan - side * .055f;
            if (shop.DiningSeatCount > 0)
            {
                drop.position -= toward * .19f;
                bag.position += toward * .06f;
            }
            // Los billetes se encuentran por encima del mueble, a una altura cómoda para ambos brazos.
            handoff.position = scan;
            handoff.position += Vector3.up * Mathf.Max(.12f, station.counter.position.y + 1.18f - scan.y);
            // El eje X del fajo une al cajero y al comprador: cada palma toma el extremo de su lado.
            handoff.rotation = Quaternion.LookRotation(-side, Vector3.up);
        }
    }
}
