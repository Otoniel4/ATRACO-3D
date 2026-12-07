using UnityEngine;

namespace Alarma.AI.CityLife
{
    internal readonly struct TableDelivery
    {
        internal readonly int Customer;
        internal readonly GameObject Item;
        internal readonly DiningOrderBody Body;
        internal readonly Transform PickupStand, Pass;
        internal readonly ShopDiningSeat Seat;

        internal TableDelivery(int customer, GameObject item, DiningOrderBody body, Transform stand, Transform pass, ShopDiningSeat seat)
        {
            Customer = customer;
            Item = item;
            Body = body;
            PickupStand = stand;
            Pass = pass;
            Seat = seat;
        }
    }

    [DefaultExecutionOrder(140)]
    public sealed class RestaurantWaiter : MonoBehaviour, IShopWorker
    {
        private enum Phase { Home, StandBy, ToPass, Grip, Lift, ToTable, SetDown, Release, Return }
        private const float WristClearance = .048f, GripHeight = .062f;
        private static readonly Vector3 CarryPalm = new(.20f, 1.23f, .26f);
        [SerializeField] private ShopActivity shop;
        [SerializeField] private RestaurantToolWork dispatch;
        [SerializeField] private Transform home, staging;
        [SerializeField] private float[] fingerAngles;
        private readonly float[] angles = new float[15];
        private readonly CommerceHandMotion motion = new();
        private PedestrianMovement movement;
        private PedestrianPresentation presentation;
        private PedestrianReach hand;
        private TableDelivery delivery;
        private Bounds[] surfaces;
        private Phase phase;
        private Quaternion cupRotation;
        private Vector3 goal, from, offset;
        private float since, progress, closure;
        private bool palmReached, clearFingers, blockedPropMovement;

        public void Configure(ShopActivity activity, RestaurantToolWork work, Transform stand, Transform standBy, float[] grip)
        {
            shop = activity;
            dispatch = work;
            home = stand;
            staging = standBy;
            fingerAngles = grip;
        }

        private void Awake()
        {
            movement = GetComponent<PedestrianMovement>();
            presentation = GetComponent<PedestrianPresentation>();
            hand = GetComponent<PedestrianReach>();
        }

        private void OnEnable()
        {
            // Se reserva un ID por grafo para el encargado, fuera de la secuencia de clientes.
            if (!movement.Place(int.MaxValue, home.position, shop.Traffic)) { enabled = false; return; }
            movement.Pin(true);
            Change(Phase.Home);
        }

        private void Update()
        {
            if (phase == Phase.Return)
            {
                if (!movement.HasArrived && Time.time - since > 20f) Go(home, Phase.Return);
                if (movement.HasArrived)
                {
                    movement.Pin(true);
                    movement.Face(transform.position + home.forward);
                    if (Vector3.Dot(transform.forward, home.forward) > .997f)
                    {
                        dispatch.FinishTableService();
                        Change(Phase.Home);
                    }
                }
                presentation.WalkOnly(movement.Speed, movement.HasArrived
                    && Vector3.Dot(transform.forward, home.forward) <= .997f);
                return;
            }
            if (phase == Phase.Home)
            {
                if (!shop.HasTableOrders() || !dispatch.TryStartTableService()) return;
                if (!Go(staging, Phase.StandBy)) { Finish(false); return; }
            }
            if (phase == Phase.StandBy)
            {
                if (shop.TryAssignDelivery(out delivery))
                {
                    if (!Go(delivery.PickupStand, Phase.ToPass)) { Finish(false); return; }
                }
                else
                {
                    if (!shop.HasTableOrders() || Time.time - since > 23f) Finish(false);
                    else if (movement.HasArrived) movement.Pin(true);
                    presentation.WalkOnly(movement.Speed);
                    return;
                }
            }
            if (delivery.Item == null || !shop.NeedsDelivery(delivery.Customer)) { Finish(false); return; }
            if (Time.time - since > (phase is Phase.ToPass or Phase.ToTable ? 23f : 5f)) { Finish(false); return; }

            if (phase == Phase.ToPass && movement.HasArrived)
            {
                movement.Pin(true);
                surfaces = DiningOrderBody.VisiblePartBounds(delivery.Item.transform);
                cupRotation = delivery.Item.transform.rotation;
                Change(Phase.Grip);
            }
            if (phase == Phase.Grip)
            {
                movement.Face(delivery.Pass.position);
                movement.ApproachDoor(delivery.Pass.position + delivery.Pass.forward * .46f);
            }
            if (phase is Phase.ToTable or Phase.SetDown && movement.HasArrived)
            {
                movement.Pin(true);
                Transform stand = delivery.Seat.ServiceStand;
                Vector3 feet = stand.position + stand.forward * .14f;
                movement.ApproachDoor(feet);
                movement.Face(delivery.Seat.Meal.position);
                Vector3 toward = Vector3.ProjectOnPlane(delivery.Seat.Meal.position - transform.position, Vector3.up);
                if (phase == Phase.ToTable && Vector3.Dot(transform.forward, toward.normalized) > .98f
                    && toward.sqrMagnitude < .41f * .41f)
                    Change(Phase.SetDown);
            }
            presentation.WalkOnly(movement.Speed);
            if (phase == Phase.ToPass) return;

            var cup = delivery.Item.transform;
            offset = transform.right * WristClearance + Vector3.up * GripHeight;
            float easing = CounterChoreography.Blend(progress);
            var carried = transform.TransformPoint(CarryPalm) - offset;
            goal = phase switch
            {
                Phase.Lift => Vector3.Lerp(from, carried, easing),
                Phase.ToTable => carried,
                Phase.SetDown => PlaceCup(),
                _ => cup.position
            };
            bool close = phase != Phase.Release && (phase != Phase.Grip || palmReached);
            closure = Mathf.MoveTowards(closure, close ? 1f : 0f, Time.deltaTime * 6f);
            for (int i = 0; i < angles.Length; i++) angles[i] = fingerAngles[i] * closure;
            hand.SetObjectPose(transform.forward, -transform.right, closure, angles);
            hand.SetPackageFrame(cup.position, cupRotation, delivery.Body.SettledOnTable ? null : -offset, productParts: surfaces);
            if (phase is Phase.Lift or Phase.ToTable) hand.UseKitchenReach();
            Vector3 handGoal = (blockedPropMovement ? Vector3.MoveTowards(cup.position, goal, .050f) : goal) + offset;
            motion.Follow(hand, handGoal, 1.65f, .05f);
        }

        private void LateUpdate()
        {
            if (phase is Phase.Home or Phase.StandBy or Phase.ToPass or Phase.Return || delivery.Item == null) return;
            if (phase == Phase.Release)
            {
                if (closure <= .02f) Finish(true);
                return;
            }
            Transform cup = delivery.Item.transform;
            Vector3 resolved = hand.PurchaseGrip.position - offset;
            float error = Vector3.Distance(resolved, goal);
            clearFingers = hand.ClearsKitchenTool(phase == Phase.Grip ? cup.position : resolved, cupRotation, surfaces);
            if (phase == Phase.Grip)
            {
                palmReached = hand.HasContact && error < (palmReached ? .031f : .022f);
                if (!palmReached || closure < .91f || !clearFingers || error > .02f) return;
                delivery.Body.AssignCarrier(transform);
                delivery.Body.LiftFromTable();
                Change(Phase.Lift);
                return;
            }
            bool moved = clearFingers && delivery.Body.Move(resolved, cupRotation, null);
            blockedPropMovement = !moved;
            if (phase == Phase.ToTable)
            {
                // La mano alcanza su objetivo aunque el vaso choque. La marcha depende del vaso real.
                if (!movement.HasArrived) movement.Pin(!moved || (cup.position - goal).sqrMagnitude > .11f * .11f);
                return;
            }
            if (!moved || !hand.HasContact || error > .026f) return;
            progress = Mathf.Min(1f, progress + Time.deltaTime / (phase == Phase.SetDown ? 1.05f : .9f));
            if (progress < 1f) return;
            if (phase == Phase.Lift)
            {
                if (!Go(delivery.Seat.ServiceStand, Phase.ToTable)) Finish(false);
            }
            else if ((cup.position - delivery.Seat.Meal.position).sqrMagnitude < .017f * .017f
                && delivery.Body.TrySupportOnTable(.030f, stayFixed: true))
            {
                cup.SetParent(delivery.Seat.Meal, true);
                Change(Phase.Release);
            }
        }

        private Vector3 PlaceCup()
        {
            Vector3 landing = delivery.Seat.Meal.position;
            Vector3 above = landing + Vector3.up * .062f;
            return progress < .60f
                ? Vector3.Lerp(from, above, CounterChoreography.Blend(progress / .60f))
                : Vector3.Lerp(above, landing, CounterChoreography.Blend((progress - .60f) / .40f));
        }

        private bool Go(Transform stand, Phase next)
        {
            var p = stand.position;
            movement.Pin(false);
            if (!movement.MoveTo(new CityPoint(p.x, p.y, p.z))) return false;
            Change(next);
            return true;
        }

        private void Change(Phase next)
        {
            phase = next;
            since = Time.time;
            progress = 0f;
            if (delivery.Item != null) from = delivery.Item.transform.position;
            if (next == Phase.Grip) { closure = 0f; palmReached = false; blockedPropMovement = false; }
        }

        private void Finish(bool served)
        {
            motion.Release();
            if (delivery.Item != null)
            {
                if (!served)
                {
                    string cause = delivery.Body.Obstacle ?? $"palma a {Vector3.Distance(hand.PurchaseGrip.position, goal + offset) * 100f:F1} cm, dedos libres {clearFingers}, avance {progress:P0}";
                    Debug.LogWarning($"[Retiro] {shop.Tasks.ShopId} | NPC {delivery.Customer} | {phase}: {cause}", this);
                }
                shop.FinishDelivery(delivery, served);
                if (!served) Destroy(delivery.Item);
            }
            delivery = default;
            if (Go(home, Phase.Return)) return;
            dispatch.FinishTableService();
            Change(Phase.Home);
        }

        private void OnDisable()
        {
            motion.Release();
            movement?.Suspend();
            if (delivery.Item != null)
            {
                shop.FinishDelivery(delivery, false);
                Destroy(delivery.Item);
            }
            delivery = default;
            dispatch?.FinishTableService();
        }
    }
}
