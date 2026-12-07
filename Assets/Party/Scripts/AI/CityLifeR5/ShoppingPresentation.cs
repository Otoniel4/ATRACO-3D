using UnityEngine;
namespace Alarma.AI.CityLife
{
    // Objetos que el cliente maneja en su visita: el producto del estante, los billetes, el vuelto y el número del banco.
    // Cada uno va donde dice el guion del mostrador: estante, mano del cliente, mostrador o mano del cajero.
    [DefaultExecutionOrder(150)]
    public sealed class ShoppingPresentation : MonoBehaviour
    {
        private const float AuthoredCloseSeconds = .24f, AuthoredSettleSeconds = .06f, AuthoredOpenSeconds = .18f;
        private const float AuthoredGripDistance = .012f, AuthoredGripAngle = 9f;
        private const float BeltGripDistance = .006f, BeltGripAngle = 7f, BeltPreclose = .99f;
        private const float MoneyScale = .6f, ChangeScale = .4f;
        private const float PizzaContactDistance = .012f;
        private const float RingContactDistance = .009f;
        private const float ProductLift = .045f;
        private GameObject product, money, change, ticket;
        private DiningOrderBody orderBody;
        private DiningOrderBody pickupBody;
        private DiningOrderBody carryBody;
        private bool extractingPickup;
        private Transform preparedPass;
        private DiningMealUse mealUse;
        private ShoppingSession current;
        private int station = -1, lane;
        private Transform grip;
        private Transform tableMeal;
        private ShopActivity shop;
        private ExchangeFrame frame;
        private bool orientCarriedProduct;
        private float inspectionLift;
        private bool hasMoneyModel, hasTicketModel;
        private PropPose contactPose;
        public bool WaitingForContact { get; private set; }
        public string PurchaseIssue { get; private set; }
        public Vector3? CustomerContact { get; private set; }
        public Vector3? CashierContact { get; private set; }
        public float ProductGripHeight => ProductGripOffset.y;
        public Vector3 ProductGripOffset => productPose.Item == null ? Vector3.zero :
            productPose.Facing * (Reference(product, productPose, ItemPlace.CustomerHand) - productPose.Base);
        public Vector3 CashierGripOffset => productPose.Item == null ? Vector3.zero :
            productPose.Facing * (Reference(product, productPose, ItemPlace.CashierHand) - productPose.Base);
        public Vector3? CashierProductSupport => productPose.Visible && productPose.Place == ItemPlace.CashierHand
            && Time.time >= productPose.Began + productPose.Duration
            ? productPose.Item.transform.position + productPose.Item.transform.rotation * Quaternion.Inverse(productPose.Basis) * productPose.Base
            : (Vector3?)null;
        public bool TwoHands => productPose.Definition != null && productPose.Definition.TwoHands;
        public bool HasPickedUp => product != null && productPose.Place == ItemPlace.CustomerHand
            && !productPose.LiftPending && !extractingPickup;
        internal Transform ProtectedProduct => pickupBody != null && product != null && !HasPickedUp ? product.transform : null;
#if UNITY_EDITOR
        internal string PresentedProduct => product != null ? product.name : null;
#endif
        internal bool HasProduct => productPose.HasEnabledRenderer || foldedRenderers.Count > 0;
        internal bool CarriesClothingProduct => HasPickedUp && productPose.Definition?.Business == "ropa";
        internal bool CarriesPhysicalProduct => HasPickedUp && carryBody != null;
        internal bool CarriesPalmSupportedProduct => HasPickedUp && productPose.Definition?.Hand?.PalmSupport == true;
        internal float GarmentPalmSide => Mathf.Abs(productPose.Definition.RightGrip.x - productPose.Definition.LeftGrip.x) * .5f;
        public bool CollectionReady => shop.Tasks.IsWithdrawal
            || (productPose.Visible && HasPickedUp && Time.time >= productPose.Began + productPose.Duration && (orderBody?.AtTarget ?? true));
        internal bool MealIsOnTable => productPose.Visible && productPose.Place == ItemPlace.DiningTable
            && Time.time >= productPose.Began + productPose.Duration && (orderBody?.SettledOnTable ?? true);

        internal Vector3 OrderPalm(Vector3 origin, float distance, float height)
        {
            var data = productPose.Definition;
            float width = data != null ? Mathf.Abs(data.RightGrip.x - data.LeftGrip.x) * .5f : .15f;
            float side = data != null && !data.TwoHands ? width + .13f : width;
            return origin + transform.right * side + transform.forward * distance + Vector3.up * height;
        }

        internal bool MealUseActive => mealUse?.Busy == true;
        internal bool MealTasted => mealUse?.Tasted == true;

        internal bool LeaveDishes(ShopDiningSeat seat, out TableCleanup cleanup)
        {
            cleanup = default;
            if (!MealIsOnTable || product == null || orderBody == null || mealUse?.OwnsCup == true
                || (product.transform.position - seat.Meal.position).sqrMagnitude > .18f * .18f
                || !orderBody.TrySupportOnTable(.055f, stayFixed: true)) return false;

            mealUse?.Clear();
            mealUse = null;
            product.transform.SetParent(seat.Meal, true);
            cleanup = new TableCleanup(seat, product, orderBody, productPose.Definition);
            product = null;
            orderBody = null;
            productPose.SetItem(null);
            return true;
        }

        internal void UseMeal(PedestrianReach hand, CommerceHandMotion motion, Transform seat, Vector3 mouth, bool finishing)
        {
            if (mealUse == null && MealIsOnTable && orderBody != null)
            {
                Vector3 cupGrip = Quaternion.Inverse(productPose.Basis) * Reference(product, productPose, ItemPlace.CustomerHand);
                mealUse = new DiningMealUse(product.transform, orderBody, productPose.Definition, cupGrip);
            }
            if (mealUse == null) motion.Release();
            else mealUse.Aim(hand, motion, seat, mouth, finishing);
        }
        public Vector3? PickupContact => productPose.Item == null ? (Vector3?)null :
            shop.ProductPoint(station).position + productPose.Facing * ((TwoHands
                ? (productPose.Definition.RightGrip + productPose.Definition.LeftGrip) * .5f
                : Reference(product, productPose, ItemPlace.CustomerHand)) - productPose.Base);
        public string ContactDescription { get; private set; }
        private readonly PropPose productPose = new PropPose(), moneyPose = new PropPose(),
            changePose = new PropPose(), ticketPose = new PropPose();

        private sealed class PropPose
        {
            public GameObject Item;
            public Transform Anchor;
            public Vector3 Start, Base, Top;
            public Quaternion Rotation, Basis, Facing;
            public float Began, Duration, HalfWidth;
            public float? PinchSince;
            public bool LiftPending;
            public ItemPlace ApproachFor;
            public ItemPlace Place;
            public ShopProductDefinition Definition;
            public Bounds[] GripParts;
            private Renderer[] renderers;
            public bool HasEnabledRenderer
            {
                get
                {
                    if (Item == null || renderers == null) return false;
                    foreach (var renderer in renderers)
                        if (renderer != null && renderer.enabled && (renderer.gameObject == Item || renderer.gameObject.activeSelf)) return true;
                    return false;
                }
            }
            public bool Visible
            {
                get
                {
                    if (Item == null || renderers == null) return false;
                    foreach (var renderer in renderers)
                        if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy) return true;
                    return false;
                }
            }
            public bool CustomerGripChosen, CashierGripChosen, CustomerReversed, CashierReversed, CashierSidePrepared, CustomerSidePrepared;
            public float FingerDirection;

            public void SetItem(GameObject item)
            {
                Item = item;
                Anchor = null;
                Duration = 0f;
                PinchSince = null;
                LiftPending = false;
                ApproachFor = ItemPlace.Hidden;
                Place = ItemPlace.Hidden;
                CustomerGripChosen = CashierGripChosen = false;
                CashierSidePrepared = CustomerSidePrepared = false;
                FingerDirection = 0f;
                Definition = item != null ? item.GetComponent<ShopProductInstance>()?.Definition : null;
                GripParts = null;
                renderers = null;
                if (item == null) return;
                var root = item.transform;
                Basis = Definition?.UsesAuthoredGrip == true ? Definition.Model.transform.localRotation : root.localRotation;
                Facing = root.rotation * Quaternion.Inverse(Basis);
                Bounds bounds = default;
                bool found = false;
                var parts = Definition != null ? new System.Collections.Generic.List<Bounds>() : null;
                renderers = item.GetComponentsInChildren<Renderer>(true);
                foreach (var renderer in renderers)
                {
                    if (renderer.gameObject != item && !renderer.gameObject.activeSelf) continue;
                    var box = renderer.localBounds;
                    Bounds part = default;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        var local = new Vector3((corner & 1) == 0 ? box.min.x : box.max.x,
                            (corner & 2) == 0 ? box.min.y : box.max.y, (corner & 4) == 0 ? box.min.z : box.max.z);
                        // Medir en los ejes verticales del juego, conservando la conversión del FBX.
                        var point = Basis * Vector3.Scale(root.InverseTransformPoint(renderer.transform.TransformPoint(local)), root.lossyScale);
                        if (corner == 0) part = new Bounds(point, Vector3.zero);
                        else part.Encapsulate(point);
                        if (found) bounds.Encapsulate(point);
                        else { bounds = new Bounds(point, Vector3.zero); found = true; }
                    }
                    if (Definition?.Id != "Anillo" || !renderer.gameObject.name.StartsWith("Aro", System.StringComparison.Ordinal))
                        parts?.Add(part);
                }
                Base = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                Top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                HalfWidth = bounds.size.x * .5f;
                if (Definition != null)
                {
                    Base = Definition.Support;
                    GripParts = parts.ToArray();
                    for (int i = 0; i < GripParts.Length; i++) GripParts[i].center -= Base;
                }
            }
        }

        public void Configure(ShopActivity target, Transform hand)
        {
            ResetView();
            shop = target;
            grip = hand;
            hasMoneyModel = HasModel(shop.Tasks.MoneyPrefab);
            hasTicketModel = HasModel(shop.Tasks.ReceiptPrefab);
        }

        private static bool HasModel(GameObject prefab)
            => prefab != null && System.Array.Exists(prefab.GetComponentsInChildren<Renderer>(), renderer => renderer.enabled);

        internal string MissingProp(ExchangeFrame display, PedestrianRoutine routine)
        {
            if (display.Product != ItemPlace.Hidden && !HasProduct) return "falta el modelo visible del producto";
            if (display.Ticket != ItemPlace.Hidden && !hasTicketModel) return "falta el comprobante";
            if ((display.Money != ItemPlace.Hidden || display.Change != ItemPlace.Hidden
                 || routine.State == PedestrianState.Paying) && !hasMoneyModel) return "falta el billete";
            return null;
        }

        public void Refresh(PedestrianRoutine routine, ExchangeFrame frame)
        {
            this.frame = frame;
            tableMeal = routine.DiningSeat >= 0 ? shop.DiningSeatAt(routine.DiningSeat).Meal : null;
            inspectionLift = routine.State is PedestrianState.InspectingGarment or PedestrianState.TryingOn
                ? Mathf.Sin(Mathf.PI * routine.GarmentGestureProgress) : 0f;
            orientCarriedProduct = routine.State == PedestrianState.Queueing || routine.State == PedestrianState.WaitingForSpace
                || routine.State == PedestrianState.ApproachingCounter || routine.State == PedestrianState.Placing;
            if (routine.AtTable && (routine.State == PedestrianState.ServingMeal || routine.MealServed))
                this.frame = new ExchangeFrame(HandGoal.None, HandGoal.None, ItemPlace.DiningTable, ItemPlace.Hidden, ItemPlace.Hidden, ItemPlace.Hidden, false);
            else if ((routine.State == PedestrianState.Leaving || routine.State == PedestrianState.ClearingCounter
                || routine.State == PedestrianState.Failed || routine.State == PedestrianState.WalkingToTable || routine.AtTable)
                && routine.HoldingBag && shop.Tasks.Products != null && shop.Tasks.Products.Length > 0)
                this.frame = new ExchangeFrame(HandGoal.Carry, frame.Cashier, ItemPlace.CustomerHand, frame.Money, frame.Change, frame.Ticket, frame.CustomerApproach);
            // La caja se elige en la fila, después de empezar la visita: se sigue en cada cuadro para que producto, dinero y
            // boleta aparezcan en el mostrador de su caja (antes quedaban en la caja 1).
            lane = routine.Lane;
            var session = routine.Session;
            if (current != session)
            {
                PreviewFitting(null);
                ReleaseProduct();
                current = session;
                station = session?.Station ?? -1;
                if (current != null && !current.BrowsingOnly && !shop.Tasks.IsWithdrawal && !routine.OrdersFood)
                {
                    product = shop.ClaimProduct(current);
                    productPose.SetItem(product);
                    var stock = product != null ? product.GetComponent<ShopProductInstance>() : null;
                    pickupBody = stock?.PickupBody;
                    pickupBody?.AssignCarrier(transform);
                    if (stock != null && HasPhysicalGrip(productPose.Definition))
                    {
                        stock.CarryBody ??= pickupBody ?? new DiningOrderBody(product, transform);
                        carryBody = stock.CarryBody;
                        carryBody.AssignCarrier(transform);
                    }
                }
            }
            if (routine.OrdersFood && product == null && current != null && !current.BrowsingOnly && routine.State == PedestrianState.Collecting)
            {
                var (prepared, preparedBody) = shop.ClaimMeal(current.Customer);
                var definition = shop.Tasks.Products[routine.MenuItem];
                if (routine.HasMealPickup && prepared == null) return;
                preparedPass = prepared != null ? shop.MealCounter(routine) : null;
                var drop = preparedPass != null ? preparedPass : shop.ExchangeFor(lane).Anchor(ItemPlace.Bag);
                if (prepared == null && definition.Model == null) return;
                product = prepared != null ? prepared : Instantiate(definition.Model, drop, false);
                product.AddComponent<ShopProductInstance>().Definition = definition;
                productPose.SetItem(product);
                if (prepared != null)
                {
                    productPose.Anchor = drop;
                    productPose.Place = ItemPlace.Bag;
                    orderBody = preparedBody;
                    orderBody.AssignCarrier(transform);
                }
                else
                {
                    product.transform.position = drop.position - productPose.Facing * productPose.Base;
                    orderBody = new DiningOrderBody(product, transform);
                }
            }
            if (routine.TableService && routine.MealServed && product == null && current != null)
            {
                var (served, servedBody) = shop.ClaimMeal(current.Customer, atTable: true);
                if (served != null)
                {
                    product = served;
                    orderBody = servedBody;
                    orderBody.AssignCarrier(transform);
                    product.AddComponent<ShopProductInstance>().Definition = shop.Tasks.Products[routine.MenuItem];
                    productPose.SetItem(product);
                    productPose.Anchor = tableMeal;
                    productPose.Place = ItemPlace.DiningTable;
                }
            }
            bool tryingOn = routine.State == PedestrianState.TryingOn && routine.GarmentGestureProgress is >= .22f and < .78f;
            PreviewFitting(tryingOn && product != null ? shop.GarmentMaterial(station) : null);
        }

        private Material fittingMaterial;
        private readonly System.Collections.Generic.List<(Renderer renderer, Material[] original)> originalClothes = new();
        private readonly System.Collections.Generic.List<Renderer> foldedRenderers = new();

        private void PreviewFitting(Material material)
        {
            if (fittingMaterial == material) return;
            foreach (var (renderer, original) in originalClothes)
                if (renderer != null) renderer.sharedMaterials = original;
            originalClothes.Clear();
            foreach (var renderer in foldedRenderers)
                if (renderer != null) renderer.enabled = true;
            foldedRenderers.Clear();
            fittingMaterial = material;
            if (material == null || product == null) return;

            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (renderer.transform.IsChildOf(product.transform)) continue;
                Material[] originals = renderer.sharedMaterials;
                Material[] preview = null;
                for (int i = 0; i < originals.Length; i++)
                {
                    if (originals[i] == null || System.Array.IndexOf(shop.GarmentSlots, originals[i].name) < 0) continue;
                    preview ??= (Material[])originals.Clone();
                    preview[i] = material;
                }
                if (preview == null) continue;
                originalClothes.Add((renderer, originals));
                renderer.sharedMaterials = preview;
            }
            if (originalClothes.Count == 0) return;
            foreach (var renderer in product.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                foldedRenderers.Add(renderer);
                renderer.enabled = false;
            }
        }

        private void LateUpdate()
        {
            WaitingForContact = false;
            PurchaseIssue = null;
            CustomerContact = CashierContact = null;
            if (current == null || current.BrowsingOnly) { HideItems(); return; }
            if (mealUse?.OwnsCup != true) Place(product, frame.Product, productPose);
            mealUse?.LateTick();
            if (foldedRenderers.Count == 0 && !shop.Tasks.IsWithdrawal && frame.Product != ItemPlace.Hidden && !productPose.Visible)
            {
                PurchaseIssue = "no hay producto visible para esta compra";
                return;
            }
            Place(Item(ref money, shop.Tasks.MoneyPrefab, shop.Tasks.IsWithdrawal ? MoneyScale : 1f, frame.Money,
                shop.Tasks.IsWithdrawal ? shop.ExchangeFor(lane).TillPosition : Pocket), frame.Money, moneyPose);
            Place(Item(ref change, shop.Tasks.MoneyPrefab, shop.Tasks.IsWithdrawal ? ChangeScale : 1f, frame.Change, shop.ExchangeFor(lane).CashDepositPoint), frame.Change, changePose);
            if (!shop.Tasks.IsWithdrawal && ((frame.Money != ItemPlace.Hidden && !moneyPose.HasEnabledRenderer)
                || (frame.Change != ItemPlace.Hidden && !changePose.HasEnabledRenderer)))
                PurchaseIssue = "falta el billete de la compra";
            Place(Item(ref ticket, shop.Tasks.ReceiptPrefab, 1f, frame.Ticket,
                station >= 0 ? shop.ProductPoint(station).position : Pocket), frame.Ticket, ticketPose);
        }

        private void Place(GameObject item, ItemPlace place, PropPose pose)
        {
            if (item == null) return;
            if (pose.Item != item)
            {
                pose.SetItem(item);
                if (IsPurchaseCash(item))
                {
                    pose.Facing = shop.ExchangeFor(lane).Anchor(ItemPlace.Handoff).rotation;
                    if (!item.activeSelf) item.transform.rotation = pose.Facing * pose.Basis;
                }
            }
            contactPose = pose;
            Transform anchor = Parent(place);
            var body = item.transform;
            var physical = item == product ? orderBody ?? carryBody : null;
            Transform cashier = physical != null ? shop.ExchangeFor(lane).CashierHand?.transform : null;
            // Billetes y comprobantes se guardan cuando la mano llega; una salida/cancelación limpia la visita.
            if (anchor == null)
            {
                if (item != product && IsHand(pose.Place) && current != null &&
                    frame.CustomerApproach && !Contact(pose.Place, pose.Anchor,
                        pose.Place == ItemPlace.CustomerHand ? Pocket : shop.ExchangeFor(lane).CashDepositPoint)) return;
                item.SetActive(false); pose.Anchor = null; pose.Place = ItemPlace.Hidden; return;
            }
            var profile = shop.Tasks.Animation;
            bool authored = pose.Definition?.UsesAuthoredGrip == true;
            bool settled = item == product && pose.Place == ItemPlace.CustomerHand && place == ItemPlace.CustomerHand
                && Time.time >= pose.Began + pose.Duration;
            // Caminando con el producto en la mano relajada, el objeto viaja con la mano (gira con ella).
            if (settled && orderBody != null && !frame.CustomerApproach)
            {
                Vector3 held = Reference(item, pose, ItemPlace.CustomerHand);
                Quaternion facing = transform.rotation * Quaternion.AngleAxis(held.x < pose.Base.x ? 180f : 0f, Vector3.up);
                pose.Facing = Quaternion.RotateTowards(pose.Facing, facing, 200f * Time.deltaTime);
            }
            else if (settled && CarriesClothingProduct && !frame.CustomerApproach)
            {
                Quaternion facing = ClothingFacing(pose.Definition, transform.rotation, ReverseHands(place, pose));
                pose.Facing = Quaternion.RotateTowards(pose.Facing, facing, 360f * Time.deltaTime);
            }
            else if (settled && RidesHand(pose, out Quaternion riding))
                pose.Facing = Quaternion.RotateTowards(pose.Facing, riding, 540f * Time.deltaTime);
            else if (settled && (orientCarriedProduct || CarriesPalmSupportedProduct))
            {
                // El producto acompaña el giro del cliente alrededor del punto que ya sostiene la palma.
                // Llegar con el giro del estante dejaba la muñeca de lado, fuera de alcance del mostrador.
                Vector3 held = Reference(item, pose, ItemPlace.CustomerHand);
                Quaternion facing = transform.rotation * Quaternion.AngleAxis(held.x < pose.Base.x - .001f ? 180f : 0f, Vector3.up);
                pose.Facing = Quaternion.RotateTowards(pose.Facing, facing, 120f * Time.deltaTime);
            }
            Quaternion orientation = pose.Facing;
            // Al mirar la prenda, el objeto y ambas palmas se inclinan juntos alrededor del agarre.
            if (settled && CarriesClothingProduct && inspectionLift > 0f)
                orientation = Quaternion.AngleAxis(-20f * inspectionLift, transform.right) * orientation;
            if (item == product && place == ItemPlace.CashierHand && pose.Definition?.Hand?.PalmSupport != true)
                orientation = shop.ExchangeFor(lane).ProductTilt * orientation;
            if (item == product && shop.DiningSeatCount > 0 && !IsHand(place) && IsHand(pose.Place)
                && pose.Anchor != null && Time.time >= pose.Began + pose.Duration)
            {
                Vector3 held = Reference(item, pose, pose.Place);
                if (physical != null) physical.Move(pose.Anchor.position - pose.Facing * held, pose.Facing * pose.Basis, cashier);
                else body.SetPositionAndRotation(pose.Anchor.position - pose.Facing * held, pose.Facing * pose.Basis);
            }
            if (place == ItemPlace.DiningTable)
            {
                Vector3 forward = Vector3.ProjectOnPlane(pose.Facing * Vector3.forward, Vector3.up);
                orientation = forward.sqrMagnitude > .001f ? Quaternion.LookRotation(forward) : anchor.rotation;
            }
            Quaternion rotation = orientation * pose.Basis;
            Vector3 gripPoint = Reference(item, pose, place);
            if (IsHand(pose.Place) && pose.Anchor != null)
                ObjectHand(pose.Place, pose.Anchor.position, pose, instructionFrame: authored ? orientation : (Quaternion?)null);
            if (pose.Anchor != anchor)
            {
                Vector3 support = body.position + body.rotation * Quaternion.Inverse(pose.Basis) * gripPoint;
                // El objeto sigue en su apoyo/dueño hasta que la palma realmente llega al punto de traspaso.
                if (IsHand(place))
                {
                    bool purchaseHandoff = IsHand(pose.Place) && IsPurchaseCash(item);
                    if (IsHand(pose.Place))
                    {
                        if (purchaseHandoff)
                        {
                            Vector3 meeting = shop.ExchangeFor(lane).Anchor(ItemPlace.Handoff).position;
                            Vector3 separation = orientation * (gripPoint - Reference(item, pose, pose.Place));
                            // La rutina puede pausar antes de que el donante llegue. Dale un destino fijo y deja
                            // que el receptor espere en el extremo opuesto mientras se acerca el billete.
                            Vector3 donorTarget = meeting - separation * .5f;
                            Hold(pose.Place, donorTarget);
                            if (pose.Anchor != null)
                                body.SetPositionAndRotation(pose.Anchor.position - orientation * Reference(item, pose, pose.Place), rotation);
                            if (pose.Anchor == null || Vector3.Distance(pose.Anchor.position, donorTarget) > .035f)
                            {
                                pose.PinchSince = null;
                                Vector3 receiverTarget = meeting + separation * .5f;
                                Hold(place, receiverTarget);
                                ObjectHand(place, receiverTarget, pose);
                                WaitingForContact = true;
                                return;
                            }
                            support = body.position + orientation * gripPoint;
                        }
                        else Hold(pose.Place, pose.Anchor.position);
                    }
                    if (purchaseHandoff)
                    {
                        if (!PinchCashCorner(place, anchor, support, orientation, pose)) return;
                    }
                    else if (!Contact(place, anchor, support))
                    {
                        pose.PinchSince = null;
                        return;
                    }
                    else if (pose.Definition != null)
                    {
                        pose.PinchSince ??= Time.time;
                        if (Time.time - pose.PinchSince.Value < (authored ? AuthoredCloseSeconds + Time.deltaTime : .10f))
                        {
                            WaitingForContact = true;
                            return;
                        }
                    }
                }
                else if (IsHand(pose.Place))
                {
                    Vector3 grasp = Reference(item, pose, pose.Place);
                    Vector3 landing = anchor.position + orientation * (grasp - pose.Base);
                    if (physical != null && place == ItemPlace.DiningTable)
                        landing += Vector3.up * .018f;
                    if (!Contact(pose.Place, pose.Anchor, landing, authored ? orientation : (Quaternion?)null))
                    {
                        if (authored) pose.PinchSince = null;
                        return;
                    }
                    if (authored)
                    {
                        if (!pose.PinchSince.HasValue)
                        {
                            pose.PinchSince = Time.time;
                            pose.Start = body.position;
                            pose.Rotation = body.rotation;
                        }
                        float elapsed = Time.time - pose.PinchSince.Value;
                        float settle = CounterChoreography.Blend(elapsed / AuthoredSettleSeconds);
                        float release = Mathf.Clamp01((elapsed - AuthoredSettleSeconds) / AuthoredOpenSeconds);
                        ObjectHand(pose.Place, landing, pose, instructionFrame: orientation, closureOverride: 1f - release);
                        Vector3 position = Vector3.Lerp(pose.Start, anchor.position - orientation * pose.Base, settle);
                        Quaternion facing = Quaternion.Slerp(pose.Rotation, rotation, settle);
                        if (physical == null) body.SetPositionAndRotation(position, facing);
                        else if (!physical.Move(position, facing, cashier))
                        {
                            pose.PinchSince = Time.time - Mathf.Min(elapsed, AuthoredSettleSeconds);
                            WaitingForContact = true;
                            return;
                        }
                        support = anchor.position;
                        if (release < 1f)
                        {
                            WaitingForContact = true;
                            return;
                        }
                    }
                }
                if ((place == ItemPlace.Drop || place == ItemPlace.Bag) && pose.Definition?.Business == "ropa")
                {
                    var receiver = ActorHand(place == ItemPlace.Bag ? ItemPlace.CustomerHand : ItemPlace.CashierHand);
                    if (receiver != null)
                    {
                        pose.Facing = ClothingFacing(pose.Definition, receiver.transform.rotation, false);
                        pose.CustomerGripChosen = pose.CashierGripChosen = false;
                        rotation = pose.Facing * pose.Basis;
                    }
                }
                else if ((place == ItemPlace.Drop || place == ItemPlace.Bag) && HasOpposedSideGrips(pose.Definition))
                {
                    bool forCustomer = place == ItemPlace.Bag;
                    var receiver = ActorHand(forCustomer ? ItemPlace.CustomerHand : ItemPlace.CashierHand);
                    if (receiver != null)
                    {
                        // En la bandeja prepara el lateral para quien recoge desde el lado opuesto.
                        pose.Facing = Quaternion.LookRotation(-receiver.transform.right, Vector3.up)
                            * Quaternion.Inverse(Quaternion.LookRotation(SidePalmNormal(pose), Vector3.up));
                        pose.CashierSidePrepared = !forCustomer;
                        pose.CustomerSidePrepared = forCustomer;
                        rotation = pose.Facing * pose.Basis;
                    }
                }
                pose.Anchor = anchor;
                pose.LiftPending = pose.Definition?.Hand?.VerifyGrip == true && IsHand(place)
                    && pose.Place is ItemPlace.Shelf or ItemPlace.Drop or ItemPlace.Bag;
                if (physical == carryBody && carryBody != null && pose.Place == ItemPlace.Shelf && IsHand(place))
                    body.SetParent(shop.transform, true);
                if (physical != null && IsHand(place)) physical.LiftFromTable();
                if (item == product)
                    extractingPickup = pickupBody != null && pose.Place == ItemPlace.Shelf && place == ItemPlace.CustomerHand;
                pose.Place = place;
                pose.ApproachFor = ItemPlace.Hidden;
                pose.PinchSince = null;
                pose.FingerDirection = 0f;
                if (IsHand(place) && pose.Definition != null) ReverseHands(place, pose);
                pose.Start = support;
                pose.Rotation = body.rotation;
                pose.Began = Time.time;
                pose.Duration = body.parent == anchor || place == ItemPlace.Shelf ? 0f
                    : Mathf.Clamp(profile != null ? profile.TransferSeconds : .25f, .1f, .35f);
                if (pose.Duration > 0f && physical == null) body.SetParent(transform, true);
            }
            if (pose.LiftPending)
            {
                LiftProduct(pose, gripPoint, physical ?? pickupBody, cashier);
                return;
            }
            if (pose == productPose && extractingPickup)
            {
                WithdrawFromShelf(pose, gripPoint);
                return;
            }
            float t = pose.Duration > 0f ? Mathf.Clamp01((Time.time - pose.Began) / pose.Duration) : 1f;
            float eased = CounterChoreography.Blend(t);
            var holder = authored && IsHand(place) ? ActorHand(place) : null;
            if (holder != null)
                rotation = holder.HandFrame * Quaternion.Inverse(AuthoredHandFrame(pose.Definition)) * pose.Basis;
            Quaternion interpolated = Quaternion.Slerp(pose.Rotation, rotation, eased);
            Vector3 contact = Vector3.Lerp(pose.Start, anchor.position, eased);
            if (physical != null && place == ItemPlace.DiningTable) contact += Vector3.up * (.018f * eased);
            // Girar alrededor del apoyo mantiene la base en la palma, incluso con la conversión de ejes del FBX.
            Vector3 target = contact - interpolated * Quaternion.Inverse(pose.Basis) * gripPoint;
            if (carryBody != null && pose.Definition?.Hand?.SurfaceGrip == true && IsHand(place) && t >= 1f
                && !ObjectHand(place, contact, pose))
            {
                Hold(place, body.position + body.rotation * Quaternion.Inverse(pose.Basis) * gripPoint);
                WaitingForContact = true;
                ContactDescription = "ajustando el apoyo de ambas manos";
                return;
            }
            if (physical != null && !physical.Move(target, interpolated, cashier))
            {
                WaitingForContact = true;
                ContactDescription = physical.Obstacle == null ? "ajustando el pedido" : "pedido bloqueado por " + physical.Obstacle;
                if (IsHand(place))
                {
                    Vector3 safeGrip = body.position + body.rotation * Quaternion.Inverse(pose.Basis) * gripPoint;
                    Hold(place, safeGrip);
                    ObjectHand(place, safeGrip, pose);
                }
                return;
            }
            if (physical == null) body.SetPositionAndRotation(target, interpolated);
            if (t < 1f)
            {
                WaitingForContact = true;
                if (IsHand(place)) Hold(place, pose.Start);
            }
            if (t >= 1f)
            {
                if (physical == null && body.parent != anchor) body.SetParent(anchor, true);
                if (physical != null && (place == ItemPlace.DiningTable || physical == carryBody && (place is ItemPlace.Drop or ItemPlace.Bag)))
                    physical.SupportOnTable();
            }
            if (IsHand(place)) ObjectHand(place, anchor.position, pose, attachedThisFrame: t >= 1f,
                instructionFrame: authored ? orientation : (Quaternion?)null);
            if (!item.activeSelf) item.SetActive(true);
        }

        private void LiftProduct(PropPose pose, Vector3 gripPoint, DiningOrderBody physical, Transform cashier)
        {
            Vector3 goal = pose.Start + Vector3.up * ProductLift;
            Hold(pose.Place, goal);

            // El producto sube según la altura alcanzada por el brazo antes de salir del apoyo.
            Vector3 palm = pose.Anchor.position;
            Vector3 lifted = pose.Start + Vector3.up * Mathf.Clamp(palm.y - pose.Start.y, 0f, ProductLift);
            Quaternion rotation = pose.Rotation;
            Vector3 position = lifted - rotation * Quaternion.Inverse(pose.Basis) * gripPoint;
            bool supported = ObjectHand(pose.Place, lifted, pose);
            bool moved = supported && Vector3.ProjectOnPlane(palm - goal, Vector3.up).sqrMagnitude < .020f * .020f;
            if (moved && physical != null) moved = physical.Move(position, rotation, cashier);
            else if (moved) pose.Item.transform.SetPositionAndRotation(position, rotation);
            if (!moved || Vector3.Distance(palm, goal) > .014f)
            {
                WaitingForContact = true;
                ContactDescription = "levantando " + pose.Definition.DisplayName;
                return;
            }

            pose.LiftPending = false;
            pose.Start = lifted;
            pose.Began = Time.time;
            WaitingForContact = extractingPickup;
        }

        private void WithdrawFromShelf(PropPose pose, Vector3 gripPoint)
        {
            float rise = pose.Definition?.Hand?.VerifyGrip == true ? 0f : .027f;
            Vector3 retreat = shop.ProductPoint(station).forward * .255f + Vector3.up * rise;
            float elapsed = Mathf.Clamp01((Time.time - pose.Began) / .34f);
            Vector3 goal = pose.Start + retreat * CounterChoreography.Blend(elapsed);
            var hand = ActorHand(ItemPlace.CustomerHand);
            Hold(ItemPlace.CustomerHand, goal);
            ObjectHand(ItemPlace.CustomerHand, goal, pose);
            float progress = Mathf.Clamp01(Vector3.Dot(hand.PurchaseGrip.position - pose.Start, retreat) / retreat.sqrMagnitude);
            Vector3 safeGrip = pose.Start + retreat * Mathf.Min(progress, CounterChoreography.Blend(elapsed));
            Vector3 target = safeGrip - pose.Rotation * Quaternion.Inverse(pose.Basis) * gripPoint;
            bool moved = pickupBody.Move(target, pose.Rotation, null);
            if (moved && elapsed >= 1f && (safeGrip - goal).sqrMagnitude < .016f * .016f
                && (hand.PurchaseGrip.position - safeGrip).sqrMagnitude < .027f * .027f)
            {
                if (pickupBody != carryBody) pose.Item.transform.SetParent(pose.Anchor, true);
                extractingPickup = false;
                return;
            }
            WaitingForContact = true;
            ContactDescription = pickupBody.Obstacle == null ? "retirando el producto de la repisa"
                : "la retirada del producto está bloqueada por " + pickupBody.Obstacle;
        }

        private static bool IsHand(ItemPlace place) => place == ItemPlace.CustomerHand || place == ItemPlace.CashierHand;

        private static bool HasPhysicalGrip(ShopProductDefinition data)
            => data != null && (data.Hand?.SurfaceGrip == true || data.Id == "Cinturon" && data.UsesAuthoredGrip);

        private static Quaternion AuthoredHandFrame(ShopProductDefinition data)
            => Quaternion.LookRotation(data.Fingers, data.PalmNormal);

        private static Quaternion ClothingFacing(ShopProductDefinition data, Quaternion actor, bool reversed)
        {
            if (!data.TwoHands) return data.FacingForGrip(actor);
            Vector3 forward = Vector3.Cross(reversed ? data.LeftGrip - data.RightGrip : data.RightGrip - data.LeftGrip, Vector3.up);
            return actor * Quaternion.Inverse(Quaternion.LookRotation(forward, Vector3.up));
        }

        private static bool HasOpposedSideGrips(ShopProductDefinition data)
            => data != null && !data.TwoHands && Mathf.Abs(data.PalmNormal.y) < .1f
                && Mathf.Abs(data.RightGrip.y - data.LeftGrip.y) < .005f
                && (data.RightGrip.x - data.Support.x) * (data.LeftGrip.x - data.Support.x) < 0f;

        private static bool HasPreparedSide(PropPose pose, ItemPlace who)
            => who == ItemPlace.CashierHand ? pose.CashierSidePrepared : pose.CustomerSidePrepared;

        private static Vector3 SidePalmNormal(PropPose pose)
        {
            Vector3 inward = pose.Base - pose.Definition.RightGrip;
            inward.y = 0f;
            Vector3 normal = pose.Definition.PalmNormal;
            normal.y = 0f;
            if (normal.sqrMagnitude < .0001f) return inward.normalized;
            return Vector3.Dot(normal, inward) < 0f ? -normal.normalized : normal.normalized;
        }

        // Orientación del producto para que su agarre coincida con la mano tal como la lleva la animación. De las dos
        // formas de empuñarlo (dedos hacia un extremo o el otro) elige una sola vez la que deja la parte de arriba
        // hacia adelante y arriba, y la conserva mientras lo lleva.
        private bool carriedChosen, carriedTurned;
        private bool RidesHand(PropPose pose, out Quaternion orientation)
        {
            orientation = pose.Facing;
            var actor = ActorHand(ItemPlace.CustomerHand);
            if (actor == null || pose.Definition == null || !actor.RelaxedCarry) { carriedChosen = false; return false; }
            var data = pose.Definition;
            bool reversed = ReverseHands(ItemPlace.CustomerHand, pose);
            Vector3 fingers = reversed ? data.LeftFingers : data.Fingers, normal = reversed ? data.LeftNormal : data.PalmNormal;
            if (data.Id == "Anillo")
            {
                orientation = actor.HandFrame * Quaternion.Inverse(
                    Quaternion.LookRotation(Vector3.forward * HeldFingerDirection(pose, ItemPlace.CustomerHand), Vector3.down));
                return true;
            }
            if (pose.CustomerSidePrepared)
            {
                normal = SidePalmNormal(pose);
                fingers = Vector3.Cross(Vector3.up, normal);
            }
            Quaternion hand = actor.HandFrame;
            Quaternion plain = hand * Quaternion.Inverse(Quaternion.LookRotation(fingers, normal));
            Quaternion turned = hand * Quaternion.Inverse(Quaternion.LookRotation(-fingers, normal));
            if (!carriedChosen)
            {
                Vector3 best = transform.forward + Vector3.up;
                carriedTurned = Vector3.Dot(turned * Vector3.up, best) > Vector3.Dot(plain * Vector3.up, best);
                carriedChosen = true;
            }
            orientation = carriedTurned ? turned : plain;
            return true;
        }

        private Vector3 Reference(GameObject item, PropPose pose, ItemPlace place)
        {
            if (!IsHand(place)) return pose.Base;
            if (HasPreparedSide(pose, place))
                return pose.Definition.RightGrip + SidePalmNormal(pose).normalized
                    * ((ActorHand(place)?.GripCalibration?.OffsetFor(pose.Definition.Id) ?? 0f) - .008f);
            if (pose.Definition != null)
            {
                var data = pose.Definition;
                bool reversed = ReverseHands(place, pose);
                if (data.Id == "Anillo")
                {
                    var handFrame = Quaternion.LookRotation(Vector3.forward * HeldFingerDirection(pose, place), Vector3.down);
                    // El centro de la pinza está por delante y al lado de la palma.
                    Vector3 band = pose.Base + new Vector3(0f, .004f, -.008f);
                    return band - handFrame * new Vector3(.040f, .012f, .017f);
                }
                if (data.Hand?.PalmSupport == true)
                    return data.RightGrip + data.Fingers * (.016f * HeldFingerDirection(pose, place));
                if (data.Id == "Cinturon" && data.UsesAuthoredGrip)
                    return ActorHand(place)?.GripCalibration?.BeltGrip?.BeltPalm ?? data.RightGrip;
                if (data.Id == "Pizza") return PizzaGrip(data, reversed);
                Vector3 gripPoint = reversed ? data.LeftGrip : data.RightGrip;
                Vector3 normal = reversed ? data.LeftNormal : data.PalmNormal;
                float skinOffset = ActorHand(place)?.GripCalibration?.OffsetFor(data.Id) ?? 0f;
                return gripPoint + normal.normalized * (skinOffset - (HasOpposedSideGrips(data) ? .008f : 0f));
            }
            if (item == product) return Vector3.Lerp(pose.Base, pose.Top, shop.Tasks.Animation != null ? shop.Tasks.Animation.GripHeight : 0f);
            // Billetes/papel: cada persona toma un extremo distinto y las palmas no buscan el mismo centro.
            bool purchaseCash = IsPurchaseCash(item);
            float end = place == ItemPlace.CustomerHand ? 1f : -1f;
            return pose.Base + (purchaseCash
                ? CashGripGeometry.PalmOffset(pose.HalfWidth, end, PresentsCash(item, place))
                : Vector3.right * (pose.HalfWidth * .8f * end));
        }

        private static Vector3 PizzaGrip(ShopProductDefinition data, bool left)
        {
            Vector3 point = left ? data.LeftGrip : data.RightGrip;
            Vector3 normal = left ? data.LeftNormal : data.PalmNormal;
            return point - normal.normalized * .010f;
        }

        private float HeldFingerDirection(PropPose pose, ItemPlace who)
        {
            if (pose.Place == who && pose.FingerDirection != 0f) return pose.FingerDirection;
            var actor = ActorHand(who);
            return actor != null && Vector3.Dot(pose.Facing * Vector3.forward, actor.transform.forward) < 0f ? -1f : 1f;
        }

        private bool IsPurchaseCash(GameObject item) => item != null && (item == money || item == change) && !shop.Tasks.IsWithdrawal;

        private bool PresentsCash(GameObject item, ItemPlace who)
            => who == (item == change ? ItemPlace.CashierHand : ItemPlace.CustomerHand);

        private void Hold(ItemPlace who, Vector3 point)
        {
            if (who == ItemPlace.CustomerHand) CustomerContact = point;
            else if (who == ItemPlace.CashierHand) CashierContact = point;
        }

        private bool Contact(ItemPlace who, Transform hand, Vector3 point, Quaternion? instructionFrame = null)
        {
            Hold(who, point);
            bool bills = IsPurchaseCash(contactPose?.Item);
            float distance = contactPose?.Definition?.Id == "Pizza" ? PizzaContactDistance
                : contactPose?.Definition?.Hand?.VerifyGrip == true ? .016f
                : contactPose?.Definition is { Business: "comida", TwoHands: true } ? .016f
                : contactPose?.Definition?.Id == "Anillo" ? RingContactDistance : bills ? .035f : .025f;
            bool touches = hand != null && Vector3.Distance(hand.position, point) <= distance;
            if (contactPose?.Definition?.UsesAuthoredGrip == true)
            {
                var actor = ActorHand(who);
                Quaternion productFrame = instructionFrame ?? contactPose.Item.transform.rotation * Quaternion.Inverse(contactPose.Basis);
                Quaternion target = productFrame * AuthoredHandFrame(contactPose.Definition);
                bool belt = contactPose.Definition.Id == "Cinturon";
                float gripDistance = belt ? BeltGripDistance : AuthoredGripDistance;
                float gripAngle = belt ? BeltGripAngle : AuthoredGripAngle;
                touches &= actor != null && hand != null && Vector3.Distance(hand.position, point) < gripDistance
                    && Quaternion.Angle(actor.HandFrame, target) < gripAngle;
            }
            touches &= ObjectHand(who, point, contactPose, instructionFrame: instructionFrame);
            if (!touches) ContactDescription = (contactPose?.Definition != null ? contactPose.Definition.Id : "dinero/documento")
                + ", mano " + who + ", distancia " + (hand != null ? Vector3.Distance(hand.position, point).ToString("F3") : "sin mano")
                + " m, altura " + point.y.ToString("F2") + " m, dos manos " + (contactPose?.Definition != null && contactPose.Definition.TwoHands)
                + Diagnosis(who);
            // El tiempo agotado nunca equivale a contacto físico: el objeto conserva su apoyo anterior.
            WaitingForContact |= !touches;
            return touches;
        }

        private bool PinchCashCorner(ItemPlace who, Transform hand, Vector3 target, Quaternion orientation, PropPose pose)
        {
            Hold(who, target);
            // Sólo se cierra en la esquina libre. La tolerancia vertical es menor que el hueco entre papel y palma.
            Vector3 error = hand != null ? Quaternion.Inverse(orientation) * (hand.position - target)
                : Vector3.zero;
            bool atCorner = hand != null && CashGripGeometry.AtCorner(error);
            ObjectHand(who, target, pose, atCorner);
            if (atCorner) pose.PinchSince ??= Time.time;
            else pose.PinchSince = null;
            if (pose.PinchSince.HasValue && Time.time - pose.PinchSince.Value >= .18f) return true;
            ContactDescription = hand != null ? $"billete, mano {who}, esquina a {error.magnitude:F3} m (x {error.x:F3}, y {error.y:F3}, z {error.z:F3})" + Diagnosis(who)
                : $"billete, mano {who} sin ancla";
            WaitingForContact = true;
            return false;
        }

        // Para los avisos: cuánto le falta al brazo para alcanzar y, si hay mano de apoyo, a qué distancia quedó.
        private string Diagnosis(ItemPlace who)
        {
            var actor = ActorHand(who);
            if (actor == null) return "";
            string text = ", brazo corto por " + actor.Shortfall.ToString("F3") + " m, inclinado " + actor.LeanNow.ToString("F0")
                + " de " + actor.LeanAllowed.ToString("F0") + " grados";
            var support = actor.GetComponent<CommerceSupportHand>();
            if (support != null) text += ", brazo de apoyo corto por " + support.Shortfall.ToString("F3") + " m (peso " + support.Weight.ToString("F2") + ")";
            return text;
        }

        private PedestrianReach ActorHand(ItemPlace who)
            => who == ItemPlace.CustomerHand ? GetComponent<PedestrianReach>() : shop.ExchangeFor(lane).CashierHand;

        private bool ReverseHands(ItemPlace who, PropPose pose)
        {
            if (HasPreparedSide(pose, who)) return false;
            if (who == ItemPlace.CustomerHand && pose.CustomerGripChosen) return pose.CustomerReversed;
            if (who == ItemPlace.CashierHand && pose.CashierGripChosen) return pose.CashierReversed;
            var actor = ActorHand(who);
            if (actor == null) return false;
            bool reversed = pose.Definition.TwoHands && Vector3.Dot(pose.Facing *
                (pose.Definition.RightGrip - pose.Definition.LeftGrip), actor.transform.right) < 0f;
            var data = pose.Definition;
            if (!data.TwoHands && Mathf.Abs(data.PalmNormal.y) < .1f && Mathf.Abs(data.RightGrip.y - data.LeftGrip.y) < .005f)
            {
                var body = pose.Item.transform;
                Quaternion orientation = body.rotation * Quaternion.Inverse(pose.Basis);
                Vector3 right = body.position + orientation * data.RightGrip;
                Vector3 left = body.position + orientation * data.LeftGrip;
                reversed = (left - actor.transform.position).sqrMagnitude < (right - actor.transform.position).sqrMagnitude;
            }
            // Girar el cuerpo no cambia de golpe el extremo que la mano ya está sujetando.
            // Antes del contacto se puede corregir la elección mientras termina de acercarse y girar.
            if (pose.Place == who)
            {
                if (who == ItemPlace.CustomerHand) { pose.CustomerGripChosen = true; pose.CustomerReversed = reversed; }
                else { pose.CashierGripChosen = true; pose.CashierReversed = reversed; }
            }
            return reversed;
        }

        private bool ObjectHand(ItemPlace who, Vector3 rightPoint, PropPose pose, bool pinching = false, bool attachedThisFrame = false,
            Quaternion? instructionFrame = null, float? closureOverride = null)
        {
            if (pose == null) return true;
            var actor = ActorHand(who);
            if (pose.Definition == null)
            {
                if (actor != null && (pose.Item == money || pose.Item == change))
                {
                    bool hasCash = pose.Place == who;
                    if (shop.Tasks.IsWithdrawal && Parent(who) is Transform cashPalm)
                        hasCash |= Vector3.Distance(cashPalm.position, rightPoint) <= .025f;
                    bool presenting = IsPurchaseCash(pose.Item) && PresentsCash(pose.Item, who);
                    bool paper = IsPurchaseCash(pose.Item);
                    Vector3 cashNormal = presenting ? Vector3.down : Vector3.up;
                    HandPose handPose = hasCash || pinching ? shop.Tasks.MoneyHand : !presenting ? shop.Tasks.MoneyReceiveHand : null;
                    if (paper)
                    {
                        Quaternion frame = pose.Item.transform.rotation * Quaternion.Inverse(pose.Basis);
                        Vector3 paperBase = pose.Item.transform.position + frame * pose.Base;
                        bool settled = IsHand(pose.Place) && Time.time >= pose.Began + pose.Duration;
                        Vector3? offset = settled ? frame * (pose.Base - Reference(pose.Item, pose, pose.Place)) : (Vector3?)null;
                        // Las dos manos comprueban la misma hoja. Durante el traspaso se usa su posición visible.
                        actor.SetPackageFrame(paperBase, frame, offset, settled && !hasCash ? pose.Anchor : null);
                    }
                    actor.SetObjectPose(actor.transform.forward, cashNormal, hasCash || pinching ? .45f : 0f,
                        handPose != null ? handPose.Angles : null, paper ? "Billete_Alarma" : null);
                }
                return true;
            }
            if (actor == null) return false;
            var data = pose.Definition;
            bool verify = data.Hand?.VerifyGrip == true;
            bool surfaceGrip = data.Hand?.SurfaceGrip == true;
            if (data.UsesAuthoredGrip)
            {
                Quaternion frame = instructionFrame ?? pose.Item.transform.rotation * Quaternion.Inverse(pose.Basis);
                float elapsed = pose.PinchSince.HasValue ? Time.time - pose.PinchSince.Value : 0f;
                float closure = closureOverride ?? (pose.Place == who ? 1f : Mathf.Clamp01(elapsed / AuthoredCloseSeconds));
                bool belt = data.Id == "Cinturon";
                bool reached = true;
                var handPose = data.Hand;
                float amount = CounterChoreography.Blend(closure);
                if (belt)
                {
                    handPose = actor.GripCalibration?.BeltGrip ?? handPose;
                    amount = Mathf.Lerp(BeltPreclose, 1f, amount);
                    reached = ApproachBelt(who, rightPoint, pose);
                }
                actor.SetObjectPose(frame * data.Fingers, frame * data.PalmNormal, 0f,
                    alignClothingElbow: true, gripProfile: handPose, closure: amount, verifyProductGrip: belt);
                return reached;
            }
            bool reversed = ReverseHands(who, pose);
            Quaternion orientation = pose.Item.transform.rotation * Quaternion.Inverse(pose.Basis);
            Vector3 packageSupport = pose.Item.transform.position + orientation * pose.Base;
            // Para un objeto en mano se usa el punto de contacto actual, incluso mientras gira el cuerpo.
            bool stoppedOrder = pose.Item == product && (extractingPickup || (orderBody ?? carryBody)?.AtTarget == false);
            Vector3? offsetFromPalm = !surfaceGrip && pose.Place == who && Time.time >= pose.Began + pose.Duration && !stoppedOrder
                ? orientation * (pose.Base - Reference(pose.Item, pose, who))
                : (Vector3?)null;
            actor.SetPackageFrame(packageSupport, orientation, offsetFromPalm, productParts: pose.GripParts);
            Vector3 normal = orientation * (reversed ? data.LeftNormal : data.PalmNormal);
            Vector3 fingers = orientation * (reversed ? data.LeftFingers : data.Fingers);
            bool held = pose.Place == who;
            Vector3 towardGrip = rightPoint - actor.transform.position;
            towardGrip.y = 0f;
            float direction = data.Id == "Anillo" || data.Hand?.PalmSupport == true ? HeldFingerDirection(pose, who)
                : Vector3.Dot(fingers, towardGrip) < 0f ? -1f : 1f;
            if (data.Id == "Anillo")
            {
                normal = orientation * Vector3.down;
                fingers = orientation * Vector3.forward;
            }
            if (held)
            {
                if (pose.FingerDirection == 0f) pose.FingerDirection = direction;
                direction = pose.FingerDirection;
            }
            fingers *= direction;
            if (HasPreparedSide(pose, who) && (who != ItemPlace.CustomerHand || !actor.RelaxedCarry))
            {
                normal = orientation * SidePalmNormal(pose);
                fingers = Vector3.Cross(orientation * Vector3.up, normal);
            }
            float[] grip = data.Hand != null ? data.Hand.Angles : null;
            // La mano llega abierta. Al tocar, la flexión existente cierra los dedos progresivamente.
            Transform palm = Parent(who);
            bool approaching = verify && !held && pose.ApproachFor != who;
            if (approaching)
            {
                Vector3 approach = rightPoint - actor.transform.forward * .065f;
                if (!data.TwoHands && data.Hand.PalmSupport == false)
                    approach -= Vector3.ProjectOnPlane(normal.normalized, Vector3.up) * .035f;
                if (palm != null && Vector3.Distance(palm.position, approach) <= .026f)
                {
                    approaching = false;
                    pose.ApproachFor = who;
                }
                else
                {
                    rightPoint = approach;
                    Hold(who, approach);
                }
            }
            float closeDistance = data.Id == "Pizza" ? PizzaContactDistance : data.Id == "Anillo" ? RingContactDistance
                : data.Business == "comida" && data.TwoHands ? .016f : .03f;
            bool closing = held || (!approaching && palm != null && Vector3.Distance(palm.position, rightPoint) <= closeDistance);
            actor.SetObjectPose(fingers, normal, closing ? data.FingerCurl : 0f,
                closing ? grip : null, data.Id, alignClothingElbow: data.Business == "ropa" || verify,
                verifyProductGrip: verify, fitToSurface: surfaceGrip, surfaceThumbSpread: data.Hand?.ThumbLift ?? 0f);
            bool rightReady = !verify || held || (!approaching && actor.MatchesProductGrip(fingers, normal, packageSupport,
                orientation, pose.GripParts, data.Id, requireSupport: surfaceGrip));
            if (!data.TwoHands) return rightReady;
            bool pizza = data.Id == "Pizza";
            bool foodTray = data.Business == "comida";
            Vector3 delta = pizza ? PizzaGrip(data, !reversed) - PizzaGrip(data, reversed)
                : reversed ? data.RightGrip - data.LeftGrip : data.LeftGrip - data.RightGrip;
            var support = actor.GetComponent<CommerceSupportHand>() ?? actor.gameObject.AddComponent<CommerceSupportHand>();
            Vector3 point = rightPoint + orientation * delta;
            Vector3 leftFingers = orientation * (reversed ? data.Fingers : data.LeftFingers);
            if (Vector3.Dot(leftFingers, actor.transform.forward) < 0f) leftFingers = -leftFingers;
            bool leftTouches = support.Touches(point, foodTray ? closeDistance : .025f);
            support.SetPackageFrame(data.Id, packageSupport, orientation, pose.GripParts, offsetFromPalm, pose.Anchor,
                verify, surfaceGrip, data.Hand?.ThumbLift ?? 0f);
            Vector3 leftNormal = orientation * (reversed ? data.PalmNormal : data.LeftNormal);
            bool leftReady = !verify || held || support.MatchesProductGrip(leftFingers, leftNormal, packageSupport,
                orientation, pose.GripParts, requireSupport: surfaceGrip);
            if (held && attachedThisFrame && (data.Business == "ropa" || foodTray))
            {
                support.FollowAttached(point, leftFingers, leftNormal, data.FingerCurl, grip);
                return support.Touches(point);
            }
            support.Follow(point, leftFingers, leftNormal,
                leftTouches && !approaching ? data.FingerCurl : 0f, leftTouches && !approaching ? grip : null,
                (foodTray || verify) && held && !stoppedOrder ? palm : null, orientation * delta);
            return rightReady && leftReady && leftTouches;
        }

        private bool ApproachBelt(ItemPlace who, Vector3 contact, PropPose pose)
        {
            if (pose.Place == who || pose.ApproachFor == who) return true;
            // Un dedo baja por dentro del rollo y el pulgar queda por fuera.
            Vector3 approach = contact + Vector3.up * .043f;
            Transform palm = Parent(who);
            if (palm != null && Vector3.Distance(palm.position, approach) < .019f)
            {
                pose.ApproachFor = who;
                return true;
            }
            Hold(who, approach);
            return false;
        }

        private Transform Parent(ItemPlace place)
        {
            switch (place)
            {
                case ItemPlace.Shelf: return station >= 0 ? shop.ProductPoint(station) : null;
                case ItemPlace.CustomerHand: return grip;
                case ItemPlace.DiningTable: return tableMeal;
                case ItemPlace.Bag when preparedPass != null: return preparedPass;
                case ItemPlace.Hidden: return null;
                default: return shop.ExchangeFor(lane).Anchor(place);
            }
        }

        // Los billetes, el vuelto y el número se crean al necesitarlos y se reutilizan en la visita.
        // El bolsillo queda donde la mano de esa persona llega (PedestrianReach.PocketPoint); sin brazo, junto a la cadera.
        private Vector3 Pocket
        {
            get
            {
                var hand = ActorHand(ItemPlace.CustomerHand);
                return hand != null ? hand.PocketPoint : transform.TransformPoint(new Vector3(.22f, .95f, .05f));
            }
        }

        private GameObject Item(ref GameObject item, GameObject prefab, float scale, ItemPlace place, Vector3 origin)
        {
            if (item != null || prefab == null || place == ItemPlace.Hidden) return item;
            item = Instantiate(prefab, transform);
            if (prefab == shop.Tasks.ReceiptPrefab && shop.Tasks.IsWithdrawal && shop.Tasks.Products != null)
            {
                foreach (var definition in shop.Tasks.Products)
                    if (definition.Model == prefab) { item.AddComponent<ShopProductInstance>().Definition = definition; break; }
            }
            item.transform.localScale *= scale;
            item.transform.position = origin;
            item.SetActive(false);
            return item;
        }

        // Si el cliente se va sin comprar, el producto queda en su estante; si lo compró, se lo llevó.
        private void ReleaseProduct()
        {
            mealUse?.Clear();
            mealUse = null;
            if (product != null && (station < 0 || product.transform.parent != shop.ProductPoint(station))) Destroy(product);
            product = null;
            productPose.SetItem(null);
            orderBody = null;
            pickupBody = null;
            carryBody = null;
            extractingPickup = false;
            preparedPass = null;
        }

        private void HideItems()
        {
            foreach (var item in new[] { money, change, ticket }) if (item != null) item.SetActive(false);
        }

        public void ResetView()
        {
            PreviewFitting(null);
            WaitingForContact = false;
            PurchaseIssue = null;
            CustomerContact = CashierContact = null;
            if (shop != null) ReleaseProduct();
            foreach (var item in new[] { money, change, ticket }) if (item != null) Destroy(item);
            money = change = ticket = null;
            foreach (var pose in new[] { productPose, moneyPose, changePose, ticketPose }) pose.SetItem(null);
            current = null;
            station = -1;
            tableMeal = null;
        }

        private void OnDisable() => ResetView();
    }
}
