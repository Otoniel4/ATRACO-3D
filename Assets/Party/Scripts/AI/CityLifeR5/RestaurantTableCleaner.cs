using System.Collections.Generic;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    internal readonly struct TableCleanup
    {
        internal readonly ShopDiningSeat Seat;
        internal readonly GameObject Item;
        internal readonly DiningOrderBody Body;
        internal readonly ShopProductDefinition Definition;
        internal TableCleanup(ShopDiningSeat seat, GameObject item = null, DiningOrderBody body = null,
            ShopProductDefinition definition = null)
        {
            Seat = seat; Item = item; Body = body; Definition = definition;
        }
    }

    [DefaultExecutionOrder(141)]
    public sealed class RestaurantTableCleaner : MonoBehaviour, IShopWorker
    {
        private enum Phase { Home, ToSource, Reach, Lift, Carry, Lower, Open, Wipe, Return }
        private enum Task { Dish, ClothToTable, ClothToHome, Opening }

        [SerializeField] private ShopActivity shop;
        [SerializeField] private Transform home, homeStand, clothDock, dishDock;
        [SerializeField] private Transform openingStand, openingSurface;
        [SerializeField] private GameObject clothPrefab, cloth;
        [SerializeField] private float[] clothAngles, cupAngles, plateAngles;
        private readonly float[] fingers = new float[15];
        private readonly CommerceHandMotion motion = new();
        private readonly List<TableCleanup> dirty = new(), batch = new();
        private PedestrianMovement motor;
        private PedestrianPresentation view;
        private PedestrianReach hand;
        private CommerceSupportHand support;
        private PedestrianDiningPose posture;
        private DiningOrderBody clothBody, body;
        private ShopProductDefinition definition;
        private Transform item;
        private Bounds[] surfaces;
        private Quaternion facing, heldFacing, basis;
        private Transform access, stand;
        private Vector3 basePoint, goal, from, rightOffset, leftOffset;
        private float since, progress, close, crouch;
        private bool reached, reversed, registered, blockedPropMovement;
        private bool openingRequested, openingStarted;
        private Phase phase;
        private Task task;
        private int table = -1, index, deliveredDishes;

        public void Configure(ShopActivity activity, Transform rest, Transform restingStand, Transform clothPoint,
            Transform dishPoint, Transform prepStand, Transform prepSurface,
            GameObject ragSource, GameObject rag, float[] ragGrip, float[] cupGrip, float[] plateGrip)
        {
            shop = activity; home = rest; homeStand = restingStand; clothDock = clothPoint; dishDock = dishPoint;
            openingStand = prepStand; openingSurface = prepSurface;
            clothPrefab = ragSource; cloth = rag; clothAngles = ragGrip; cupAngles = cupGrip; plateAngles = plateGrip;
        }

        private void Awake()
        {
            motor = GetComponent<PedestrianMovement>();
            view = GetComponent<PedestrianPresentation>();
            hand = GetComponent<PedestrianReach>();
            support = GetComponent<CommerceSupportHand>() ?? gameObject.AddComponent<CommerceSupportHand>();
            posture = GetComponent<PedestrianDiningPose>() ?? gameObject.AddComponent<PedestrianDiningPose>();
            clothBody = new DiningOrderBody(cloth, transform);
            clothBody.HoldOnDock();
        }

        private void OnEnable()
        {
            registered = motor.Place(int.MaxValue - 1, home.position, shop.Traffic);
            if (!registered)
            {
                Debug.LogWarning($"[Limpieza] {shop.Tasks.ShopId}: el auxiliar no pudo reservar su puesto.", this);
                return;
            }
            motor.Pin(true);
            RestoreCloth();
        }

        internal bool Registered => registered;

        internal void Enqueue(TableCleanup work) => dirty.Add(work);
        internal void RequestOpening() => openingRequested = true;

        private bool TwoHands => definition != null && definition.TwoHands;

        private void Update()
        {
            if (!registered) return;
            if (phase == Phase.Return)
            {
                if (Time.time - since > 15f) ReturnHome();
                if (motor.HasArrived)
                {
                    motor.Pin(true);
                    motor.Face(transform.position + home.forward);
                    if (Vector3.Dot(transform.forward, home.forward) > .995f) Change(Phase.Home);
                }
                view.WalkOnly(motor.Speed);
                return;
            }
            if (phase == Phase.Home)
            {
                int next = dirty.FindIndex(dish => shop.CanClean(dish.Seat.Furniture));
                if (next >= 0)
                {
                    table = dirty[next].Seat.Furniture;
                    foreach (var work in dirty) if (work.Seat.Furniture == table) batch.Add(work);
                    dirty.RemoveAll(work => work.Seat.Furniture == table);
                    index = 0;
                    deliveredDishes = 0;
#if UNITY_EDITOR
                    Debug.Log($"[Limpieza] {shop.Tasks.ShopId}, mesa {table}: atiende la mesa desocupada.", this);
#endif
                    FetchDish();
                }
                else if (openingRequested && !openingStarted && openingStand != null && openingSurface != null)
                {
                    openingStarted = true;
                    task = Task.Opening;
#if UNITY_EDITOR
                    Debug.Log($"[Limpieza] {shop.Tasks.ShopId}: el auxiliar prepara el escurridor al abrir.", this);
#endif
                    Pick(cloth, clothBody, null, home, openingStand);
                }
                else return;
            }
            if (phase is Phase.Home or Phase.Return) return;
            if (item == null || Time.time - since > (phase is Phase.ToSource or Phase.Carry ? 30f : 6f))
            {
                CloseJob(false);
                return;
            }

            if (phase == Phase.ToSource && motor.HasArrived)
            {
                motor.Pin(true);
                Change(Phase.Reach);
            }
            if (phase == Phase.Carry && motor.HasArrived)
            {
                motor.Pin(true);
                Change(task is Task.ClothToTable or Task.Opening ? Phase.Wipe : Phase.Lower);
            }
            if (phase is Phase.Reach or Phase.Lower or Phase.Wipe)
            {
                motor.Face(phase == Phase.Reach ? item.position : basePoint);
                motor.ApproachDoor(stand.position);
            }
            view.WalkOnly(motor.Speed);
            if (phase == Phase.ToSource) return;

            if (phase == Phase.Reach && !reached && TwoHands)
                reversed = Vector3.Dot(GripFrame * (definition.RightGrip - definition.LeftGrip), transform.right) < 0f;
            if (phase != Phase.Reach && !body.SettledOnTable && TwoHands)
                facing = transform.rotation * heldFacing;
            SetOffsets();
            float ease = CounterChoreography.Blend(progress);
            Vector3 carry = transform.TransformPoint(new Vector3(TwoHands ? .17f : .23f, 1.23f, TwoHands ? .38f : .28f)) - rightOffset;
            if (TwoHands) carry = transform.TransformPoint(new Vector3(0f, 1.18f, .39f));
            goal = phase switch
            {
                Phase.Lift => Vector3.Lerp(from, carry, ease) + Vector3.up * (.10f * Mathf.Sin(progress * Mathf.PI)),
                Phase.Carry => carry,
                Phase.Lower => Vector3.Lerp(from, basePoint, ease) + Vector3.up * (.06f * Mathf.Sin(progress * Mathf.PI)),
                Phase.Wipe => WipePath(),
                _ => item.position
            };
            float kneeBend = phase is Phase.Reach or Phase.Lift or Phase.Wipe
                ? Mathf.InverseLerp(.96f, .78f, goal.y - transform.position.y) : 0f;
            crouch = Mathf.MoveTowards(crouch, kneeBend, Time.deltaTime * 3f);
            posture.Crouch(crouch);
            bool curl = phase != Phase.Open && (phase != Phase.Reach || reached);
            close = Mathf.MoveTowards(close, curl ? 1f : 0f, Time.deltaTime * 6f);
            var profile = task != Task.Dish ? clothAngles : TwoHands ? plateAngles : cupAngles;
            for (int i = 0; i < fingers.Length; i++) fingers[i] = profile[i] * close;
            hand.SetObjectPose(transform.forward, task == Task.Dish ? -transform.right : Vector3.down, close, fingers);
            hand.SetPackageFrame(item.position, facing, body.SettledOnTable ? null : -rightOffset, productParts: surfaces);
            if (phase == Phase.Carry) hand.UseKitchenReach();
            Vector3 heldGoal = blockedPropMovement ? Vector3.MoveTowards(item.position, goal, .050f) : goal;
            motion.Follow(hand, heldGoal + rightOffset, 1.65f, .065f);
            if (TwoHands)
            {
                support.SetPackageFrame(definition.Id, item.position, facing, surfaces, null, null);
                support.Follow(heldGoal + leftOffset, transform.forward, transform.right, close, fingers);
            }
        }

        private Quaternion GripFrame => facing * Quaternion.Inverse(basis);

        private void SetOffsets()
        {
            if (TwoHands)
            {
                rightOffset = GripFrame * (reversed ? definition.LeftGrip : definition.RightGrip);
                leftOffset = GripFrame * (reversed ? definition.RightGrip : definition.LeftGrip);
            }
            else rightOffset = task == Task.Dish ? transform.right * .048f + Vector3.up * .062f : Vector3.up * .031f;
        }

        private void LateUpdate()
        {
            if (phase is Phase.Home or Phase.Return or Phase.ToSource || item == null) return;
            if (phase == Phase.Open)
            {
                if (close <= .025f) FinishProp();
                return;
            }
            var resolved = hand.PurchaseGrip.position - rightOffset;
            float error = Vector3.Distance(resolved, goal);
            bool hasSupport = !TwoHands || support.Touches((phase == Phase.Reach ? item.position : resolved) + leftOffset, .043f);
            bool clear = hand.ClearsKitchenTool(phase == Phase.Reach ? item.position : resolved, facing, surfaces);
            if (phase == Phase.Reach)
            {
                reached = hand.HasContact && error < (reached ? .034f : .024f);
                if (!reached || close < .91f || !hasSupport || !clear) return;
                body.AssignCarrier(transform);
                body.LiftFromTable();
                heldFacing = Quaternion.Inverse(transform.rotation) * facing;
                Change(Phase.Lift);
                return;
            }
            bool moved = clear && hasSupport && body.Move(resolved, facing, null);
            blockedPropMovement = !moved;
            if (phase == Phase.Carry)
            {
                if (!motor.HasArrived) motor.Pin(!moved || (item.position - goal).sqrMagnitude > .11f * .11f);
                return;
            }
            if (!moved || !hand.HasContact || error > .034f) return;
            progress = Mathf.Clamp01(progress + Time.deltaTime / (phase == Phase.Wipe ? 1.85f : .90f));
            if (progress < 1f) return;
            if (phase == Phase.Lift) Travel();
            else if (phase == Phase.Wipe)
            {
                if (task == Task.Opening || ++index == batch.Count) task = Task.ClothToHome;
                Change(Phase.Lift);
            }
            else if ((item.position - basePoint).sqrMagnitude < .022f * .022f && body.TrySupportOnTable(.03f, stayFixed: true))
                Change(Phase.Open);
        }

        private Vector3 WipePath()
        {
            Vector3 above = basePoint + Vector3.up * .045f;
            if (progress < .30f) return Vector3.Lerp(from, above, CounterChoreography.Blend(progress / .30f));
            if (progress < .50f) return Vector3.Lerp(above, basePoint, CounterChoreography.Blend((progress - .30f) / .20f));
            float stroke = (progress - .50f) * 2f;
            float radius = task == Task.Opening ? .045f : .065f;
            return basePoint + transform.right * (radius * Mathf.Sin(stroke * 4f * Mathf.PI));
        }

        private void FetchDish()
        {
            while (index < batch.Count && batch[index].Item == null) index++;
            if (index == batch.Count)
            {
                index = 0;
                task = Task.ClothToTable;
                Pick(cloth, clothBody, null, home, homeStand);
                return;
            }
            var dish = batch[index];
            task = Task.Dish;
            Pick(dish.Item, dish.Body, dish.Definition, dish.Seat.CleanerAccess, dish.Seat.CleanerStand);
        }

        private void Pick(GameObject prop, DiningOrderBody physical, ShopProductDefinition product, Transform route, Transform stop)
        {
            item = prop.transform;
            body = physical;
            definition = product;
            basis = definition != null ? definition.Model.transform.localRotation : Quaternion.identity;
            facing = item.rotation;
            surfaces = DiningOrderBody.VisiblePartBounds(item);
            Go(route, stop, Phase.ToSource);
        }

        private void Travel()
        {
            if (task == Task.Opening)
            {
                basePoint = openingSurface.position;
                Go(home, openingStand, Phase.Carry);
            }
            else if (task == Task.ClothToTable)
            {
                var seat = batch[index].Seat;
                basePoint = seat.Meal.position;
                Go(seat.CleanerAccess, seat.CleanerStand, Phase.Carry);
            }
            else
            {
                basePoint = task == Task.Dish ? dishDock.position : clothDock.position;
                Go(home, table < 0 ? openingStand : homeStand, Phase.Carry);
            }
        }

        private void FinishProp()
        {
            motion.Release();
            if (task != Task.Dish)
            {
                item.SetParent(clothDock, true);
                CloseJob(true);
                return;
            }
            Destroy(item.gameObject);
            item = null;
            deliveredDishes++;
            index++;
            FetchDish();
        }

        private void Go(Transform route, Transform stop, Phase next)
        {
            access = route;
            stand = stop;
            motor.Pin(false);
            var p = access.position;
            if (motor.MoveTo(new CityPoint(p.x, p.y, p.z))) Change(next);
            else CloseJob(false);
        }

        private void Change(Phase next)
        {
            phase = next;
            since = Time.time;
            progress = 0f;
            if (item != null) from = item.position;
            if (next == Phase.Reach) { reached = false; close = 0f; blockedPropMovement = false; }
        }

        private void CloseJob(bool done)
        {
            motion.Release();
            string location = table >= 0 ? $"mesa {table}" : "puesto de lavado";
            if (!done)
            {
                string detail = body?.Obstacle ?? (phase is Phase.ToSource or Phase.Carry
                    ? "no alcanzó el destino"
                    : $"sin completar el contacto a {Vector3.Distance(hand.PurchaseGrip.position, goal + rightOffset) * 100f:F1} cm, avance {progress:P0}");
                Debug.LogWarning($"[Limpieza] {shop.Tasks.ShopId}, {location}, {phase}: {detail}.", this);
            }
#if UNITY_EDITOR
            else if (table < 0) Debug.Log($"[Limpieza] {shop.Tasks.ShopId}: preparó el escurridor y guardó el paño.", this);
            else Debug.Log($"[Limpieza] {shop.Tasks.ShopId}, mesa {table}: dejó {deliveredDishes} piezas en la bandeja, limpió y guardó el paño.", this);
#endif
            if (table >= 0)
            {
                foreach (var dish in batch) if (dish.Item != null) Destroy(dish.Item);
                batch.Clear();
                shop.FinishCleaning(table);
                table = -1;
            }
            if (!done) RestoreCloth();
            item = null; body = null; definition = null;
            crouch = 0f;
            posture.Crouch(crouch);
            ReturnHome();
        }

        private void ReturnHome()
        {
            motor.Pin(false);
            var p = home.position;
            if (motor.MoveTo(new CityPoint(p.x, p.y, p.z))) Change(Phase.Return);
            else { motor.Pin(true); Change(Phase.Home); }
        }

        private void RestoreCloth()
        {
            if (cloth == null || !clothBody.SettledOnTable
                || (cloth.transform.position - clothDock.position).sqrMagnitude > .06f * .06f)
            {
                if (cloth != null) Destroy(cloth);
                cloth = Instantiate(clothPrefab, clothDock.position, clothDock.rotation, clothDock);
                clothBody = new DiningOrderBody(cloth, transform);
                clothBody.HoldOnDock();
            }
        }

        private void OnDisable()
        {
            motion.Release();
            registered = false;
            motor?.Suspend();
            crouch = 0f;
            posture?.Crouch(crouch);
            foreach (var dish in dirty)
            {
                if (dish.Item != null) Destroy(dish.Item);
                shop.FinishCleaning(dish.Seat.Furniture);
            }
            dirty.Clear();
            foreach (var dish in batch) if (dish.Item != null) Destroy(dish.Item);
            batch.Clear();
            if (table >= 0) shop.FinishCleaning(table);
            table = -1;
            item = null;
            Change(Phase.Home);
        }
    }
}
