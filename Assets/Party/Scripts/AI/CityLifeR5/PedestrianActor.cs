using System;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    [RequireComponent(typeof(PedestrianMovement), typeof(PedestrianPresentation))]
    public sealed class PedestrianActor : MonoBehaviour
    {
        private PedestrianMovement movement;
        private PedestrianPresentation presentation;
        private PedestrianRoutine routine;
        private ShopActivity shop;
        public bool Failed => routine != null && routine.State == PedestrianState.Failed;
        public PedestrianState CurrentState => routine?.State ?? PedestrianState.Inactive;
        private void Awake() { movement = GetComponent<PedestrianMovement>(); presentation = GetComponent<PedestrianPresentation>(); }
        private ShoppingPresentation shopping;
        [SerializeField] private Transform grip;
        private PedestrianReach reach;
        private PedestrianDiningPose diningPose;
        private int customerId;
        private bool recordedMealContact;
        private readonly CommerceHandMotion purchaseHand = new CommerceHandMotion();
        private Transform doorTouch, pocket, streetReturn;
        private Transform serviceTouch;
        private BarterExchange activeBarter;
        private Vector3 doorFacing, doorStand;
        private float doorWait, blockedEntry;
        private float contactWait;
        private float cashPhaseWait;
        private PedestrianState cashPhase;
        private const float PalmOnPlate = .03f;
        private readonly DoorCrossing crossing = new DoorCrossing();
        private bool doorReported;
        private CommerceSupportHand doorLeft;
        private bool UsesCatalog => shop != null && shop.Tasks.Products != null && shop.Tasks.Products.Length > 0 && !shop.Tasks.IsWithdrawal;
        [SerializeField] private PedestrianState visibleState;
        [SerializeField] private int walletCents;
        public void ConfigureGrip(Transform hand){grip=hand;}
        public Transform Grip=>grip;

        public PedestrianReach ConfigureReach()
        {
            if (grip == null) throw new InvalidOperationException($"{name}: falta el punto de agarre de la mano.");
            var hand = GetComponent<PedestrianReach>() ?? gameObject.AddComponent<PedestrianReach>();
            hand.Configure(grip);
            return hand;
        }

        public int WalletCents => routine?.WalletCents ?? 0;
        public bool ServiceFinishing => routine != null && shop.IsService && routine.ServiceFinishing;
        public bool HasClearedExit => streetReturn != null && shop.Entrance != null
            && shop.Entrance.HasClearedThreshold(transform.position, streetReturn.position)
            && (!shop.IsService || (transform.position - streetReturn.position).sqrMagnitude <= 9f);
        public void TryLeaveVisit()
        {
            doorWait = 0f;
            routine?.TryLeaveVisit();
        }
        public bool Begin(int id, Vector3 position, ShopActivity targetShop, PedestrianSettings settings, bool shopper, int routeStart,CityTrafficController traffic,
            bool oneVisit = false, int? wallet = null, bool? wantsToBuy = null)
        {
            if(targetShop==null || !targetShop.IsConfigured || traffic==null)return false;
            if (movement == null) Awake();
            if (!movement.Place(id, position, traffic)) return false;
            Prepare(targetShop, routeStart);
            customerId = id;
            routine = new PedestrianRoutine(id, movement, shop.Lanes,
                shop.CreatePlan(settings, shopper, routeStart, oneVisit, wallet, id, wantsToBuy), shop.Service);
            routine.Start(); return !Failed;
        }

        // Cliente que el jugador encuentra ya dentro: aparece en su puesto mirando productos y sigue su visita.
        public bool BeginInside(int id, ShopActivity targetShop, PedestrianSettings settings, int routeStart, CityTrafficController traffic,
            int wallet, bool? wantsToBuy = null, Func<Vector3, bool> canSeed = null)
        {
            if (targetShop == null || !targetShop.IsConfigured || traffic == null) return false;
            if (movement == null) Awake();
            Prepare(targetShop, routeStart);
            customerId = id;
            routine = new PedestrianRoutine(id, movement, shop.Lanes,
                shop.CreatePlan(settings, true, routeStart, true, wallet, id, wantsToBuy, alreadyInside: true), shop.Service);
            int station = routine.BeginInside();
            if (station < 0 || !PlaceInside(id, shop.BrowsePoint(station).position, traffic, canSeed))
            {
                routine.Reset(); routine = null;
                return false;
            }
            routine.ResumeInside();
            if (!Failed) shop.OpenDiningRoom();
            return !Failed;
        }

        private bool PlaceInside(int id, Vector3 stand, CityTrafficController traffic, Func<Vector3, bool> canSeed)
        {
            if (canSeed != null && !canSeed(stand) || !movement.Place(id, stand, traffic)) return false;
            if (canSeed == null || canSeed(transform.position)) return true;
            movement.Suspend();
            return false;
        }

        private void Prepare(ShopActivity targetShop, int routeStart)
        {
            shop?.LeaveCustomer(this);
            shop = targetShop;
            shop.EnterCustomer(this);
            presentation.ResetView();
            recordedMealContact = false;
            streetReturn = shop.WalkRoute.Length > 0 ? shop.WalkRoute[routeStart % shop.WalkRoute.Length] : null;
            reach = ConfigureReach();
            if (shop.DiningSeatCount > 0 && diningPose == null)
                diningPose = GetComponent<PedestrianDiningPose>() ?? gameObject.AddComponent<PedestrianDiningPose>();
            if (shop.IsService) return;
            shopping=GetComponent<ShoppingPresentation>();if(shopping==null)shopping=gameObject.AddComponent<ShoppingPresentation>();shopping.Configure(shop,reach.PurchaseGrip);
        }
        private void Update()
        {
            if (routine == null) return;
            CheckEntryProgress();
            if (WaitAtDoor())
            {
                doorWait += Time.deltaTime;
                if (doorWait < 5f) return;
            }
            else doorWait = 0f;
            if (shop.IsService)
            {
                UpdateServiceVisit();
                return;
            }
            var exchange = shop.ExchangeFor(routine.Lane);
            bool waitingAtReader = exchange.WaitingAtReader(routine, shopping.CashierProductSupport);
            bool collecting = routine.State == PedestrianState.Collecting;
            bool waitingForCollection = collecting && routine.StateSeconds >= routine.Timing.Bag * .9f && !shopping.CollectionReady;
            bool carryingBlocked = routine.Carrying && shopping.CarriesPhysicalProduct && shopping.WaitingForContact;
            bool waitingForContact = carryingBlocked || routine.Interaction && (shopping.WaitingForContact || waitingAtReader || waitingForCollection);
            // El reloj de la compra se pausa con el contacto. El plazo de caja sigue aunque el contacto oscile.
            if (cashPhase != routine.State) { cashPhase = routine.State; cashPhaseWait = 0f; }
            if (cashPhase == PedestrianState.Paying || cashPhase == PedestrianState.ReceivingReceipt || cashPhase == PedestrianState.Scanning)
                cashPhaseWait += Time.deltaTime;
            contactWait = waitingForContact ? contactWait + Time.deltaTime : 0f;
            float phaseLimit = cashPhase == PedestrianState.Scanning ? routine.Timing.Scan + 7f : 8f;
            string purchaseIssue = routine.Interaction ? shopping.PurchaseIssue : null;
            if (purchaseIssue != null || contactWait > 10f || cashPhaseWait > phaseLimit)
            {
                string detail = purchaseIssue ?? (waitingAtReader ? exchange.ReaderContactDescription : waitingForCollection
                    ? "el comprador aún no aseguró el producto de la bandeja" : shopping.ContactDescription);
                Debug.LogWarning($"Contacto bloqueado en {shop.Tasks.ShopId}, caja {routine.Lane}, estado {routine.State}: {detail}. Se cancela la visita sin dejar la fila bloqueada.", this);
                routine.CancelInteraction();
                if (routine.OrdersFood) shop.CancelMeal(customerId);
                shopping.ResetView();
                contactWait = 0f;
                cashPhaseWait = 0f;
                waitingForContact = false;
                carryingBlocked = false;
            }
            float step = waitingForContact ? 0f : Time.deltaTime;
            if (collecting && !shopping.CollectionReady)
                step = Mathf.Min(step, Mathf.Max(0f, routine.Timing.Bag * .9f - routine.StateSeconds));
            if (routine.State == PedestrianState.ServingMeal && shopping.MealIsOnTable)
                routine.MealServed = true;
            routine.MealUseActive = shopping.MealUseActive;
            if (routine.TableService || routine.State == PedestrianState.WaitingForMeal) shop.ReadMeal(customerId, routine);
            var previous = routine.State;
            int departingSeat = previous == PedestrianState.StandingUp ? routine.DiningSeat : -1;
            routine.Tick(step);
#if UNITY_EDITOR
            if (!routine.OrdersFood && !shop.Tasks.IsWithdrawal && shopping.PresentedProduct is string item)
            {
                if (previous == PedestrianState.PickingUp && routine.State != previous && shopping.HasPickedUp)
                    shop.LogVisit(customerId, "tomó " + item);
                if (previous == PedestrianState.Scanning && routine.State == PedestrianState.Paying)
                    shop.LogVisit(customerId, $"escaneó {item} en caja {routine.Lane + 1}");
            }
#endif
            if (departingSeat >= 0 && routine.DiningSeat < 0)
                shop.ClearVacatedSeat(departingSeat, shopping);
            if (previous == PedestrianState.Entering && routine.State == PedestrianState.Browsing)
                shop.OpenDiningRoom();
            if (routine.OrdersFood && previous == PedestrianState.Placing && routine.State == PedestrianState.Scanning)
            {
#if UNITY_EDITOR
                shop.LogVisit(customerId, "confirmó el pedido en caja");
#endif
            }
            if (routine.OrdersFood && previous == PedestrianState.Paying && routine.State != PedestrianState.Paying
                && routine.Session?.Stage == ShoppingStage.Paid)
                shop.PrepareDish(customerId, routine.MenuItem);
            if (routine.OrdersFood && previous != routine.State && routine.State is PedestrianState.Leaving or PedestrianState.Failed)
                shop.CancelMeal(customerId);
            UpdateDiningPose(previous);
            bool inspecting = routine.State == PedestrianState.InspectingGarment || routine.State == PedestrianState.TryingOn;
            movement.Pin(routine.Interaction || inspecting || routine.AtTable || carryingBlocked);
            visibleState=routine.State;walletCents=routine.Session?.WalletCents??0;
            exchange = shop.ExchangeFor(routine.Lane);
            var frame = exchange.Frame(routine);
            shopping.Refresh(routine, frame);
            if ((routine.Interaction || routine.Carrying) && shopping.MissingProp(frame, routine) is string missing)
            {
                purchaseHand.Release();
                shopping.ResetView();
                routine.AbandonUnavailablePurchase();
                if (routine.OrdersFood) shop.CancelMeal(customerId);
#if UNITY_EDITOR
                shop.LogVisit(customerId, $"dejó la compra y se dirige a la salida ({missing})");
#endif
                presentation.Refresh(routine, movement.Speed, false);
                return;
            }
            LookAtTask(exchange);
            // En el mostrador da medio paso adelante para alcanzar sin estirarse de más.
            var pickup = shop.MealCounter(routine);
            if (routine.HasMealPickup && routine.State == PedestrianState.Collecting && pickup != null)
            {
                Vector3 stand = pickup.position + pickup.forward * .48f;
                stand.y = transform.position.y;
                movement.ApproachDoor(stand);
            }
            else if (frame.CustomerApproach)
            {
                bool cash = !shop.Tasks.IsWithdrawal && (routine.State == PedestrianState.Paying
                    || routine.State == PedestrianState.ReceivingReceipt);
                movement.ApproachDoor(exchange.LeanPoint(reach, shopping.ProductGripOffset, shopping.TwoHands,
                    routine.State == PedestrianState.Collecting, cash ? shopping.CustomerContact : null));
            }
            else if (routine.State == PedestrianState.PickingUp && routine.Session != null && !shopping.HasPickedUp)
            {
                Vector3 product = shopping.PickupContact ?? shop.ProductPoint(routine.Session.Station).position;
                Vector3 shelf = shop.ProductPoint(routine.Session.Station).position;
                Transform protectedProduct = shopping.ProtectedProduct;
                if (protectedProduct != null) reach.ProtectShelfReach(protectedProduct);
                Vector3 toward = protectedProduct != null ? -shop.ProductPoint(routine.Session.Station).forward
                    : Vector3.ProjectOnPlane(shelf - shop.BrowsePoint(routine.Session.Station).position, Vector3.up).normalized;
                if (toward.sqrMagnitude < .001f) toward = transform.forward;
                float distance = protectedProduct == null ? .29f : product.y - transform.position.y > 1.15f ? .43f : .38f;
                Vector3 stand = product - toward * distance;
                stand.y = transform.position.y;
                movement.ApproachDoor(shopping.TwoHands ? stand : reach.AlignSurfaceStand(product, stand, toward));
            }
            if (routine.Interaction) exchange.Drive(routine, frame, reach, Pocket, purchaseHand, shopping.CustomerContact, shopping.CashierContact, shopping.ProductGripHeight, shopping.ProductGripOffset, shopping.CashierGripOffset, shopping.TwoHands);
            else if (routine.AtTable) AnimateDiningHand();
            else if (routine.OrdersFood && routine.HoldingBag && shopping.HasProduct) CarryOrder();
            else if (routine.Carrying && shopping.CarriesClothingProduct)
            {
                if (routine.State == PedestrianState.TryingOn) movement.Face(shop.FittingMirrorFace(routine.FittingRoom));
                float lift = inspecting ? Mathf.Sin(Mathf.PI * routine.GarmentGestureProgress) : 0f;
                float side = shopping.TwoHands ? shopping.GarmentPalmSide : reach.GarmentNaturalSide;
                purchaseHand.Follow(reach, shopping.CustomerContact ?? reach.GarmentPalm(side, lift), 1.35f, .13f);
            }
            else if (routine.Carrying && shopping.CarriesPalmSupportedProduct)
                purchaseHand.Follow(reach, transform.TransformPoint(new Vector3(.20f, 1.16f, .28f)), 1.2f, .12f);
            else if (routine.Carrying && UsesCatalog && shopping.HasProduct && !shopping.TwoHands)
            {
                // Caminando con el producto en una mano: el brazo sigue el clip de caminar y la mano solo lo sujeta.
                purchaseHand.Release();
                reach.CarryRelaxed();
            }
            else if (routine.Carrying && (shop.Tasks.IsWithdrawal || shopping.HasProduct) && (!routine.HoldingBag || UsesCatalog))
                purchaseHand.Follow(reach, transform.TransformPoint(new Vector3(.24f, 1.22f, .28f)), 1.2f, .12f, !shop.Tasks.IsWithdrawal);
            else purchaseHand.Release();
            presentation.Refresh(routine, movement.Speed, !UsesCatalog, shop.FittingRoomCount > 0 || routine.OrdersFood);
        }

        private void CarryOrder()
        {
            float stride = Mathf.Min(movement.Speed, 1.6f);
            float pulse = Mathf.Sin(Time.time * 7.8f + (customerId & 7)) * .008f * stride;
            Vector3 hold = shopping.OrderPalm(transform.position, shopping.TwoHands ? .39f : .29f, 1.17f + pulse);
            purchaseHand.Follow(reach, shopping.CustomerContact ?? hold, 1.65f, .11f);
        }

        private void UpdateDiningPose(PedestrianState previous)
        {
            if (diningPose == null) return;
            if (!routine.AtTable)
            {
                diningPose.Blend(null, 0f);
                return;
            }
            var seat = shop.DiningSeatAt(routine.DiningSeat);
            movement.Face(transform.position + seat.Seat.forward);
            diningPose.Blend(seat, shop.SitAmount(routine.SeatProgress));
#if UNITY_EDITOR
            if (previous == PedestrianState.SittingDown && routine.State == PedestrianState.WaitingAtTable)
                shop.LogVisit(customerId, $"se sentó a esperar al encargado en la mesa {seat.Table}");
            if (previous == PedestrianState.ServingMeal && routine.State == PedestrianState.SittingDown)
                shop.LogVisit(customerId, $"apoyó el pedido antes de sentarse en la mesa {seat.Table}");
            if (!recordedMealContact && shopping.MealTasted)
            {
                recordedMealContact = true;
                shop.LogVisit(customerId, $"consumió del pedido tras alcanzar la boca en la mesa {seat.Table}");
            }
            if (previous == PedestrianState.ServingMeal && routine.State == PedestrianState.Leaving)
                shop.LogVisit(customerId, $"no pudo apoyar el pedido en la mesa {seat.Table} y se lo lleva ({shopping.ContactDescription})");
#endif
        }

        private void AnimateDiningHand()
        {
            if (routine.State == PedestrianState.ServingMeal)
            {
                purchaseHand.Follow(reach, shopping.CustomerContact, 1.4f, .10f, true);
                return;
            }
            if (routine.State == PedestrianState.Eating)
            {
                var seat = shop.DiningSeatAt(routine.DiningSeat);
                shopping.UseMeal(reach, purchaseHand, seat.Seat, diningPose.Mouth(seat.Seat), routine.FinishingMeal);
                return;
            }
            if (routine.State == PedestrianState.SittingDown && !routine.MealServed && !routine.TableService)
            {
                var seat = shop.DiningSeatAt(routine.DiningSeat).Seat;
                var approach = shop.DiningSeatAt(routine.DiningSeat).Approach;
                Vector3 body = Vector3.Lerp(transform.position, new Vector3(seat.position.x, approach.position.y, seat.position.z),
                    routine.SeatProgress);
                float height = Mathf.Lerp(1.17f, seat.position.y - body.y + .45f, routine.SeatProgress);
                purchaseHand.Follow(reach, shopping.OrderPalm(body, .30f, height), 1.35f, .11f);
            }
            else if (routine.State == PedestrianState.StandingUp && !routine.MealServed) CarryOrder();
            else purchaseHand.Release();
        }

        private void UpdateServiceVisit()
        {
            bool wasWorking = routine.State == PedestrianState.UsingService;
            routine.Tick(Time.deltaTime);
            bool working = routine.State == PedestrianState.UsingService;
            bool bartering = routine.State == PedestrianState.Bartering;
            movement.Pin(working || bartering);
            if (routine.State == PedestrianState.ClearingCounter && movement.Speed > .08f)
                routine.ClearBarterCounter();
            if (!bartering) ReleaseBarter();
            else
            {
                activeBarter = shop.BarterAt(routine.Lane);
                movement.Face(activeBarter.Desk);
                movement.ApproachDoor(reach.AlignSurfaceStand(activeBarter.Desk, activeBarter.CustomerStand.position, transform.forward));
                var result = activeBarter.Tick(reach, Time.deltaTime);
                if (result == BarterExchange.Result.CashPickedUp)
                {
                    if (!routine.AcceptBarterCash())
                    {
                        routine.CancelBarter();
                        ReleaseBarter();
                    }
                }
                else if (result == BarterExchange.Result.Finished)
                {
                    if (!routine.FinishBarter()) routine.CancelBarter();
                    movement.Pin(false);
                    ReleaseBarter();
                }
                else if (result == BarterExchange.Result.Cancelled)
                {
                    routine.CancelBarter();
                    movement.Pin(false);
                    ReleaseBarter();
                }
            }
            if (working)
            {
                int station = routine.Session.Station;
                if (!wasWorking && !shop.Tasks.RequiresServiceContact) shop.AttendService(station);
                Transform contact = shop.ProductPoint(station);
                movement.Face(contact.position);
                bool pressesTerminal = routine.WaitingForServiceContact;
                if (pressesTerminal || !shop.Tasks.RequiresServiceContact && (routine.StateSeconds < 2.2f || routine.StateSeconds % 9f < 1.25f))
                {
                    serviceTouch = contact;
                    Vector3 stand = shop.BrowsePoint(station).position;
                    movement.ApproachDoor(reach.AlignSurfaceStand(contact.position, stand, transform.forward));
                    if (pressesTerminal)
                    {
                        reach.ReachObject(contact, true);
                        reach.SetObjectPose(transform.forward, Vector3.down, 0f);
                        if (reach.HasContact && routine.ConfirmServiceContact()) shop.AuthorizeService(station);
                    }
                    else reach.ReachSurface(contact);
                }
                else ReleaseServiceContact();
            }
            else ReleaseServiceContact();
            visibleState = routine.State;
            walletCents = routine.WalletCents;
            presentation.Refresh(routine, movement.Speed, false);
        }

        private void ReleaseServiceContact()
        {
            if (serviceTouch == null) return;
            reach.Release(serviceTouch);
            serviceTouch = null;
        }

        private void ReleaseBarter()
        {
            if (activeBarter == null) return;
            activeBarter.Release(reach);
            activeBarter = null;
        }

        private void CheckEntryProgress()
        {
            var door = shop.Entrance;
            if (streetReturn == null || door == null || !door.InReach(transform.position) || routine.State != PedestrianState.Entering
                || movement.Speed > .08f
                || !door.OnSameSide(transform.position, streetReturn.position))
            {
                blockedEntry = 0f;
                return;
            }
            blockedEntry += Time.deltaTime;
            if (blockedEntry >= 8f) routine.ReturnFromEntrance();
        }

        // Mira el producto que está viendo o tomando, y en el mostrador mira la caja.
        private void LookAtTask(CounterExchange exchange)
        {
            var pickup = shop.MealCounter(routine);
            if (routine.HasMealPickup && routine.State == PedestrianState.Collecting && pickup != null)
                movement.Face(pickup.position);
            else if (routine.State == PedestrianState.WaitingForMeal && movement.HasArrived && pickup != null)
                movement.Face(pickup.position);
            else if (routine.State == PedestrianState.Browsing && movement.HasArrived && routine.BrowsingStation >= 0)
                movement.Face(shop.ProductPoint(routine.BrowsingStation).position);
            else if (routine.State == PedestrianState.Queueing && movement.HasArrived)
                movement.Face(shop.Checkout(routine.Lane).counter.position);
            else if (routine.State == PedestrianState.PickingUp && routine.Session != null)
                movement.Face(shop.ProductPoint(routine.Session.Station).position);
            else if (routine.Interaction || routine.State == PedestrianState.WaitingForMeal && movement.HasArrived)
                movement.Face(transform.position + exchange.CustomerForward);
        }

        // Lado derecho de la cadera: de ahí sale y ahí vuelve el dinero.
        private Transform Pocket
        {
            get
            {
                if (pocket == null)
                {
                    pocket = new GameObject("Bolsillo").transform;
                    pocket.SetParent(transform, false);
                }
                // Donde la mano de este personaje llega sin doblar el cuerpo.
                pocket.position = reach.PocketPoint;
                return pocket;
            }
        }

        // La reserva sigue en su celda hasta que el paso esté libre. El cajero conserva su propia rutina.
        // Frente a la puerta cerrada, DoorCrossing decide cada cuadro: girar, acercarse a la placa, extender la mano y
        // empujar (con tiempo límite en cada fase, así nunca se traba); este método solo ejecuta lo que pide.
        private bool WaitAtDoor()
        {
            var door = shop.Entrance;
            if (door != null && CrossingDoor)
                door.HoldForCrossing(transform.position);
            bool atDoor = AtDoorFront(door);
            if (atDoor && doorTouch == null) AcquireContact(door);
            float facing = doorTouch != null ? Vector3.Dot(transform.forward, doorFacing) : 0f;
            Vector3 stand = doorTouch != null ? reach.AlignSurfaceStand(doorTouch.position, doorStand, doorFacing) : transform.position;
            Vector3 toStand = stand - transform.position;
            toStand.y = 0f;
            var action = crossing.Tick(Time.deltaTime, atDoor && doorTouch != null, OpenEnough(door), facing,
                toStand.sqrMagnitude < .05f * .05f, Touching());
            if (crossing.Phase == DoorPhase.Idle)
            {
                ReleaseDoor();
                return false;
            }
            movement.Pin(true);
            if (action.Face) movement.Face(transform.position + doorFacing);
            bool stepping = action.Step && facing >= .9f && movement.ApproachDoor(stand);
            if (routine.Carrying && UsesCatalog)
            {
                if (routine.OrdersFood) CarryOrder();
                else purchaseHand.Follow(reach, transform.TransformPoint(new Vector3(.24f, 1.22f, .28f)), 1.2f, .12f);
                if (doorLeft == null) doorLeft = GetComponent<CommerceSupportHand>() ?? gameObject.AddComponent<CommerceSupportHand>();
                if (action.Reach) doorLeft.ReachSurface(doorTouch);
                shopping.Refresh(routine, shop.ExchangeFor(routine.Lane).Frame(routine));
            }
            else if (action.Reach) reach.ReachSurface(doorTouch);
            if (action.Push) shop.PushDoor(transform.position);
            ReportBlockedDoor(door);
            presentation.Refresh(routine, stepping ? movement.Speed : 0f, !UsesCatalog);
            return true;
        }

        // Le toca empujar: cruzando, con la puerta cerrada a su alcance, todavía de su lado, ya detenido (o trabado a
        // mitad de paso) y sin otro cliente entre él y la puerta (ese empuja primero).
        private bool AtDoorFront(ShopDoor door)
        {
            if (!CrossingDoor || door == null || !door.InReach(transform.position) || OpenEnough(door)) return false;
            if (streetReturn != null && door.OnSameSide(transform.position, streetReturn.position) != (routine.State == PedestrianState.Entering)) return false;
            if (!movement.AtStepEnd && movement.Speed > .05f) return false;
            Vector3 toDoor = door.Gateway.position - transform.position;
            toDoor.y = 0f;
            return toDoor.sqrMagnitude < .0001f
                || !Physics.Raycast(transform.position + Vector3.up, toDoor.normalized, toDoor.magnitude, 1 << 29, QueryTriggerInteraction.Ignore);
        }

        private bool CrossingDoor => routine.State == PedestrianState.Entering
            || routine.State == PedestrianState.ClearingCounter || routine.State == PedestrianState.Leaving;

        // Al abrirse lo suficiente, el grafo verifica el cuerpo contra la hoja en cada paso.
        private static bool OpenEnough(ShopDoor door) => door != null && door.CanPass;

        // Placa de empuje de su hoja; si la puerta no la ofrece, empuja en el centro mirando hacia la puerta.
        private void AcquireContact(ShopDoor door)
        {
            if (door.TryGetPushContact(transform.position, .24f, out doorTouch, out doorStand, out doorFacing)) return;
            doorTouch = door.Handle != null ? door.Handle : door.Gateway;
            doorStand = transform.position;
            doorFacing = door.Gateway.position - transform.position;
            doorFacing.y = 0f;
            doorFacing = doorFacing.sqrMagnitude > .0001f ? doorFacing.normalized : transform.forward;
        }

        // Tres empujes seguidos sin que la puerta abra: algo bloquea la hoja (se avisa una vez).
        private void ReportBlockedDoor(ShopDoor door)
        {
            if (crossing.Pushes == 0) doorReported = false;
            if (crossing.Pushes < 3 || doorReported) return;
            doorReported = true;
            Debug.LogWarning($"La puerta de {shop.transform.parent?.name ?? shop.name} no abre tras 3 empujes de {name}: la bloquea «{door.BlockingObstacle}».", this);
        }

        // La palma está sobre la placa: la exigencia del brazo para superficies (8 mm) casi nunca se cumple y el empuje no
        // salía; a menos de PalmOnPlate la diferencia no se ve y la puerta se empuja.
        private bool Touching() => routine.Carrying && UsesCatalog
            ? doorLeft != null && doorTouch != null && doorLeft.Touches(doorTouch.position)
            : reach.HasContact
            || (doorTouch != null && (reach.PalmPosition - doorTouch.position).sqrMagnitude < PalmOnPlate * PalmOnPlate);

        private void ReleaseDoor()
        {
            if (reach != null && doorTouch != null) reach.Release(doorTouch);
            doorTouch = null;
        }

        public void Suspend()
        {
            purchaseHand.Release();
            diningPose?.Blend(null, 0f);
            ReleaseDoor();
            ReleaseServiceContact();
            ReleaseBarter();
            doorWait = 0f;
            blockedEntry = 0f;
            contactWait = 0f;
            cashPhaseWait = 0f;
            streetReturn = null;
            if (routine != null) { shop?.CancelMeal(customerId); routine.Reset(); routine = null; }
            if(shopping!=null)shopping.ResetView();
            if (movement != null) movement.Suspend(); if (presentation != null) presentation.ResetView();
            shop?.LeaveCustomer(this);
            shop = null;
        }
        private void OnDisable() => Suspend();
    }
}
