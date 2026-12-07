using System;
using System.Collections.Generic;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    [DefaultExecutionOrder(135)]
    public sealed class RestaurantToolWork : MonoBehaviour, IShopWorker
    {
        private enum Phase { Idle, Take, Lift, Work, Return, Release, CoffeeButton, Brewing, RetakeCup, CarryCoffee, WalkBack }
        private const float GripTolerance = .016f, SupportGap = .028f;
        private static readonly float[] ButtonFingerAngles =
        {
            12f, 9f, 3f, 0f, 0f, 0f, 26f, 22f, 13f, 38f, 25f, 14f, 43f, 27f, 16f
        };
        [SerializeField] private PedestrianReach hand;
        [SerializeField] private Transform tool, workStart, workEnd, ingredient;
        [SerializeField] private GameObject stream, liquid;
        [SerializeField] private Vector3 localGrip, localFingers, localNormal;
        [SerializeField] private float[] gripAngles;
        [SerializeField] private bool recurring;
        [SerializeField] private AnimationCurve workMotion;
        [SerializeField] private float workSeconds = 1.6f;
        [SerializeField] private Transform servingPoint, idleWorkPoint;
        [SerializeField] private Transform coffeeButton, handoffStand;
        [SerializeField] private GameObject cleanCup;
        [SerializeField] private bool pastry, appliesGlaze;
        [SerializeField] private ShopProductDefinition inventoryItem;
        private readonly List<GameObject> decoration = new();
        private readonly CommerceHandMotion motion = new();
        private readonly Queue<Request> orders = new();
        private readonly float[] posedAngles = new float[15];
        private sealed class Request
        {
            public Func<bool> Needed;
            public Action<bool, GameObject, DiningOrderBody> Report;
            public ShopProductDefinition Dish;
        }
        private Request order;
        private Phase phase;
        private DiningOrderBody body, ingredientBody;
        private Bounds[] gripSurfaces;
        private Transform rightJaw, leftJaw;
        private CommerceSupportHand supportHand;
        private Quaternion rightJawRest, leftJawRest;
        private Quaternion orientation, gripBasis = Quaternion.identity;
        private Vector3 home, from, goal, workFrom, workTo, ingredientOffset, ingredientHome, workingGrip;
        private float since, next, progress, closure, jawClosure;
        private int pending, gripCandidate;
        private string station;
        private bool finishedWork, reportedCycle, takeContact, recovering;
        private int reportedDelays;
        private GameObject itemAtPass;
        private bool servingTables;
        private Vector3 workStand;
        private Quaternion workFacing, toolFacing;
        private PedestrianPresentation locomotion;
        private readonly RaycastHit[] walkingObstacles = new RaycastHit[16];

        public void Configure(PedestrianReach reach, Transform instrument, Transform start, Transform end,
            Vector3 grip, Vector3 fingers, Vector3 normal, float[] angles, bool repeats,
            GameObject flow = null, GameObject contents = null, Transform food = null)
        {
            hand = reach;
            tool = instrument;
            workStart = start;
            workEnd = end;
            localGrip = grip;
            localFingers = fingers;
            localNormal = normal;
            gripAngles = angles;
            recurring = repeats;
            stream = flow;
            liquid = contents;
            ingredient = food;
        }

        public void Attend() => pending = Mathf.Min(4, pending + 1);

        public void ConfigureStockItem(ShopProductDefinition definition) => inventoryItem = definition;

        public void ConfigureService(AnimationCurve curve, float seconds, Transform pass = null, GameObject cupPrefab = null,
            bool newPastry = false, bool glaze = false, Transform idlePoint = null)
        {
            workMotion = curve;
            workSeconds = seconds;
            servingPoint = pass;
            cleanCup = cupPrefab;
            pastry = newPastry;
            appliesGlaze = glaze;
            idleWorkPoint = idlePoint;
        }

        public void ConfigureCoffee(Transform button, Transform deliveryStand)
        {
            coffeeButton = button;
            handoffStand = deliveryStand;
        }

        internal bool TryStartTableService()
        {
            if (phase != Phase.Idle || servingTables) return false;
            servingTables = true;
            return true;
        }

        internal void FinishTableService() => servingTables = false;

        internal bool Schedule(Func<bool> needed, Action<bool, GameObject, DiningOrderBody> report,
            ShopProductDefinition dish = null)
        {
            if (!isActiveAndEnabled || orders.Count >= 4) return false;
            orders.Enqueue(new Request { Needed = needed, Report = report, Dish = dish });
            return true;
        }

        private void Awake()
        {
            station = GetComponentInParent<ShopActivity>()?.Tasks?.ShopId ?? gameObject.name;
            if (hand == null || tool == null || workStart == null || workEnd == null || gripAngles?.Length != posedAngles.Length)
            {
                Debug.LogWarning($"[Cocina] {station} | {name} | faltan los datos de agarre del puesto.", this);
                enabled = false;
                return;
            }
            home = tool.position;
            orientation = tool.rotation;
            if (inventoryItem != null) gripBasis = inventoryItem.Model.transform.localRotation;
            if (coffeeButton != null)
            {
                workStand = transform.position;
                workFacing = transform.rotation;
                toolFacing = orientation;
                locomotion = GetComponent<PedestrianPresentation>();
            }
            if (DispatchesFood) tool.gameObject.SetActive(false);
            else MountTool();
            foreach (var piece in tool.GetComponentsInChildren<Transform>())
            {
                if (piece.name.StartsWith("MordazaDerecha", System.StringComparison.Ordinal)) rightJaw = piece;
                if (piece.name.StartsWith("MordazaIzquierda", System.StringComparison.Ordinal)) leftJaw = piece;
            }
            if (rightJaw != null && leftJaw != null)
            {
                rightJawRest = rightJaw.localRotation;
                leftJawRest = leftJaw.localRotation;
            }
            if (ingredient != null)
            {
                ingredientHome = ingredient.position;
                if (pastry)
                {
                    foreach (var part in ingredient.GetComponentsInChildren<Renderer>())
                        if (part.name.StartsWith("GlaseadoVisible", StringComparison.Ordinal) || part.name.StartsWith("Gragea", StringComparison.Ordinal))
                            decoration.Add(part.gameObject);
                    ShowGlaze(false);
                }
                ingredientOffset = ingredient.position - workStart.position;
                ingredientBody = new DiningOrderBody(ingredient.gameObject, transform);
                ingredientBody.HoldOnDock();
            }
            next = Time.time + 2f + Mathf.Repeat(transform.localPosition.x, 2f);
        }

        private void MountTool()
        {
            if (stream != null)
            {
                foreach (var mesh in tool.GetComponentsInChildren<Transform>(true))
                    if (mesh.name.StartsWith("CafeServido", StringComparison.Ordinal))
                    {
                        liquid = mesh.gameObject;
                        liquid.SetActive(false);
                        break;
                    }
            }
            gripSurfaces = DiningOrderBody.VisiblePartBounds(tool);
            body = new DiningOrderBody(tool.gameObject, transform);
            body.HoldOnDock();
        }

        private bool DispatchesFood => servingPoint != null && cleanCup == null;
        private bool Serving => servingPoint != null && order != null && finishedWork;
        private Vector3 ReturnPoint => Serving ? servingPoint.position : home;
        private bool TidyingCups => order == null && idleWorkPoint != null;
        private bool MakingCoffee => order != null && coffeeButton != null;
        private bool TakingTool => phase is Phase.Take or Phase.RetakeCup;
        private Vector3 InitialGrip
        {
            get
            {
                var dish = order?.Dish;
                if (dish == null) return localGrip;
                return DispatchesFood && CommerceFingerPose.IsCup(dish.Id)
                    ? dish.RightGrip - dish.PalmNormal.normalized * .008f : dish.RightGrip;
            }
        }
        private Vector3 ButtonFingers => (transform.forward + Vector3.up * .18f).normalized;
        private Vector3 ButtonPalm => coffeeButton.position - ButtonFingers * .066f;

        private void Update()
        {
            if (servingTables) return;
            if (phase == Phase.WalkBack)
            {
                if (WalkBarista(workStand)) phase = Phase.Idle;
                return;
            }
            if (phase == Phase.Idle)
            {
                if (Time.time < next || itemAtPass != null && (itemAtPass.transform.position - servingPoint.position).sqrMagnitude < .32f * .32f) return;
                while (orders.Count > 0 && !orders.Peek().Needed()) orders.Dequeue();
                if (orders.Count > 0) order = orders.Dequeue();
                else if (DispatchesFood) return;
                else if (pending > 0) pending--;
                else if (!recurring) return;
                if (DispatchesFood)
                {
                    finishedWork = false;
                    var dish = order.Dish;
                    if (dish == null || dish.Model == null) { CompleteOrder(); return; }
                    gripBasis = dish.Model.transform.localRotation;
                    // El encargado trabaja de lado y el cliente recoge de frente. Ambos alcanzan los bordes.
                    Quaternion trayHeading = Quaternion.AngleAxis(-25f, Vector3.up) * transform.rotation;
                    orientation = trayHeading * gripBasis;
                    tool = Instantiate(dish.Model, home - trayHeading * dish.Support, orientation, transform.parent).transform;
                    MountTool();
                }
                Change(Phase.Take);
            }

            if (order != null && !order.Needed() && phase != Phase.Release && !MakingCoffee)
            {
                if (phase == Phase.Take) { CompleteOrder(); return; }
                if (!recovering)
                {
                    recovering = true;
                    finishedWork = false;
                    Change(Phase.Return);
                }
            }
            if (phase == Phase.CoffeeButton)
            {
                closure = 0f;
                hand.SetObjectPose(ButtonFingers, Vector3.down, .08f, ButtonFingerAngles);
                hand.SetPackageFrame(tool.position, orientation);
                hand.UseKitchenReach();
                motion.Follow(hand, ButtonPalm, 1.15f, .055f);
                return;
            }
            if (phase == Phase.Brewing) { motion.Release(); return; }
            if (phase == Phase.CarryCoffee) orientation = transform.rotation * Quaternion.Inverse(workFacing) * toolFacing;
            goal = phase switch
            {
                Phase.Lift => Arc(from, workFrom, progress, .115f),
                Phase.Work when ingredient != null && workMotion != null && workMotion.length > 0 =>
                    Vector3.Lerp(workFrom, workTo, CounterChoreography.Blend(progress)) + Vector3.up * workMotion.Evaluate(progress),
                Phase.Work => Arc(workFrom, workTo, progress, ingredient == null ? 0f : .054f),
                Phase.Return when ingredient != null => ReturnToBoard(),
                Phase.Return => Arc(from, ReturnPoint, progress, Serving ? .06f : .105f),
                Phase.CarryCoffee => transform.TransformPoint(new Vector3(.19f, 1.29f, .24f)) - orientation * workingGrip,
                _ => tool.position
            };
            if (TakingTool)
            {
                int candidate = Mathf.Min(3, (int)((Time.time - since) / .64f));
                if (candidate != gripCandidate)
                {
                    gripCandidate = candidate;
                    Vector3 margin = -(order?.Dish?.PalmNormal ?? localNormal) * (.006f * candidate);
                    workingGrip = InitialGrip + margin;
                    takeContact = false;
                }
            }
            Quaternion gripFrame = orientation * Quaternion.Inverse(gripBasis);
            Vector3 gripOffset = gripFrame * workingGrip;
            Vector3 gripPoint = goal + gripOffset;
            // Update corre después de restaurar el brazo. Conserva el contacto del último cuadro resuelto.
            bool close = phase != Phase.Release && (!TakingTool || takeContact);
            closure = Mathf.MoveTowards(closure, close ? 1f : 0f, Time.deltaTime * 7f);
            if (rightJaw != null && leftJaw != null)
            {
                jawClosure = Mathf.MoveTowards(jawClosure, phase == Phase.Work ? 1f : 0f, Time.deltaTime * 5f);
                float opening = 10f * (1f - jawClosure);
                rightJaw.localRotation = Quaternion.AngleAxis(opening, Vector3.up) * rightJawRest;
                leftJaw.localRotation = Quaternion.AngleAxis(-opening, Vector3.up) * leftJawRest;
            }
            var dishGrip = order?.Dish;
            float[] targetAngles = DispatchesFood ? dishGrip?.Hand?.Angles ?? gripAngles : gripAngles;
            for (int i = 0; i < posedAngles.Length; i++) posedAngles[i] = targetAngles[i] * closure;
            hand.SetObjectPose(gripFrame * (dishGrip != null ? dishGrip.Fingers : localFingers),
                gripFrame * (dishGrip != null ? dishGrip.PalmNormal : localNormal), closure, posedAngles,
                DispatchesFood ? dishGrip?.Id : null, alignClothingElbow: true,
                verifyProductGrip: DispatchesFood && dishGrip?.Hand?.VerifyGrip == true);
            // En la mano, el cierre de los dedos usa la posición que tendrá el utensilio en este mismo cuadro.
            Vector3? offset = body.SettledOnTable ? null : -gripOffset;
            hand.SetPackageFrame(tool.position, orientation, offset, productParts: gripSurfaces);
            if (inventoryItem == null) hand.UseKitchenReach();
            motion.Follow(hand, gripPoint, 1.25f, .055f);
            if (dishGrip != null && dishGrip.TwoHands)
            {
                supportHand ??= GetComponent<CommerceSupportHand>() ?? gameObject.AddComponent<CommerceSupportHand>();
                Vector3 side = gripFrame * (dishGrip.LeftGrip - workingGrip);
                bool moving = !body.SettledOnTable;
                supportHand.SetPackageFrame(dishGrip.Id, tool.position, orientation, gripSurfaces, offset, hand.PurchaseGrip,
                    DispatchesFood && dishGrip.Hand?.VerifyGrip == true);
                supportHand.Follow(gripPoint + side, gripFrame * dishGrip.LeftFingers, gripFrame * dishGrip.LeftNormal,
                    closure * dishGrip.FingerCurl, dishGrip.Hand != null ? posedAngles : null,
                    accompanyingGrip: moving ? hand.PurchaseGrip : null, gripOffset: side);
            }
        }

        private void LateUpdate()
        {
            if (phase is Phase.Idle or Phase.WalkBack) return;
            if (phase is Phase.CoffeeButton or Phase.Brewing)
            {
                PrepareCoffee();
                return;
            }
            if (phase == Phase.Release)
            {
                if (closure <= .02f)
                {
                    if (finishedWork && !reportedCycle)
                    {
                        string action = inventoryItem != null ? "revisó el producto y lo dejó en su apoyo"
                            : Serving ? "dejó el pedido en Retiro" : "tomó, usó y dejó el utensilio sobre su apoyo";
                        string area = inventoryItem != null ? "Reposición" : "Cocina";
                        Debug.Log($"[{area}] {station} | {name} | {action} | {tool.name}.", this);
                        reportedCycle = true;
                    }
                    CompleteOrder();
                }
                return;
            }
            Vector3 grip = hand.PurchaseGrip.position;
            Quaternion gripFrame = orientation * Quaternion.Inverse(gripBasis);
            Vector3 reached = grip - gripFrame * workingGrip;
            float error = Vector3.Distance(reached, goal);
            bool contact = hand.HasContact && error < .023f;
            float elapsed = Time.time - since;
            if (TakingTool)
            {
                takeContact = hand.HasContact && error < (takeContact ? .037f : .023f);
                var dish = order?.Dish;
                bool supported = dish == null || !dish.TwoHands || supportHand != null
                    && supportHand.Touches(tool.position + gripFrame * dish.LeftGrip);
                bool verify = DispatchesFood && dish?.Hand?.VerifyGrip == true;
                bool clear = verify ? hand.MatchesProductGrip(gripFrame * dish.Fingers, gripFrame * dish.PalmNormal,
                    tool.position, orientation, gripSurfaces, dish.Id) : hand.ClearsKitchenTool(tool.position, orientation, gripSurfaces);
                if (verify && dish.TwoHands && supported)
                    supported = supportHand.MatchesProductGrip(gripFrame * dish.LeftFingers, gripFrame * dish.LeftNormal,
                        tool.position, orientation, gripSurfaces);
                if (supported && contact && error < GripTolerance && closure >= .90f && clear)
                {
                    body.LiftFromTable();
                    if (phase == Phase.Take) Change(Phase.Lift);
                    else Change(finishedWork ? Phase.CarryCoffee : Phase.Return);
                }
                else if (elapsed > 3.9f)
                {
                    ReportDelay($"sin agarre, palma a {error * 100f:F1} cm, cierre {closure:P0}, contacto {hand.HasContact}, mano libre {clear}, apoyo {supported}");
                    if (phase == Phase.RetakeCup) ReplaceFailedCup();
                    CompleteOrder();
                }
                return;
            }

            // La herramienta sigue la palma resuelta y el volumen se comprueba contra el mobiliario.
            var tray = order?.Dish;
            bool gripClear = hand.ClearsKitchenTool(reached, orientation, gripSurfaces, DispatchesFood ? tray?.Id : null) && (tray == null || !tray.TwoHands
                || supportHand != null && supportHand.Touches(reached + gripFrame * tray.LeftGrip));
            bool moved = gripClear && body.Move(reached, orientation, ingredient);
            bool matched = moved && Vector3.Distance(tool.position, goal) < .024f;
            bool ready = contact && matched;
            if (phase == Phase.Work && ingredientBody != null && ready)
            {
                ready = rightJaw == null || jawClosure > .95f;
                if (ready)
                {
                    if (ingredientBody.SettledOnTable) ingredientBody.LiftFromTable();
                    ready = ingredientBody.Move(tool.position + ingredientOffset, ingredient.rotation, tool);
                }
            }
            if (ready)
            {
                float duration = phase == Phase.Work ? (TidyingCups ? .7f : workSeconds) : .86f;
                progress = Mathf.Clamp01(progress + Time.deltaTime / duration);
            }

            switch (phase)
            {
                case Phase.Lift:
                    if (progress >= 1f && ready && (!MakingCoffee || body.TrySupportOnTable(SupportGap, stayFixed: true)))
                        Change(MakingCoffee ? Phase.CoffeeButton : Phase.Work);
                    else if (elapsed > 4f)
                    {
                        ReportDelay(body.Obstacle ?? "no llegó al puesto de trabajo");
                        Change(Phase.Return);
                    }
                    break;
                case Phase.CarryCoffee:
                    bool holdingCup = moved && hand.HasContact && error < .075f;
                    if (!holdingCup) locomotion?.WalkOnly(0f);
                    if (holdingCup && WalkBarista(finishedWork ? handoffStand.position : workStand))
                    {
                        orientation = toolFacing;
                        Change(Phase.Return);
                    }
                    else if (elapsed > 7f)
                    {
                        ReportDelay(body.Obstacle ?? "el paso hacia el punto de servicio está ocupado");
                        if (finishedWork)
                        {
                            finishedWork = false;
                            recovering = true;
                            Change(Phase.CarryCoffee);
                        }
                        else { ReplaceFailedCup(); CompleteOrder(); }
                    }
                    break;
                case Phase.Work:
                    if (appliesGlaze && progress >= .54f) ShowGlaze(true);
                    if (stream != null && !TidyingCups)
                    {
                        stream.SetActive(contact && matched && progress < .95f);
                        if (liquid != null && progress > .10f)
                        {
                            float fill = workMotion != null && workMotion.length > 0 ? workMotion.Evaluate(progress) : progress;
                            liquid.SetActive(true);
                            liquid.transform.position = tool.position + tool.up * Mathf.Lerp(.024f, .082f, fill);
                        }
                    }
                    if (progress >= 1f || elapsed > workSeconds + 3.5f)
                    {
                        finishedWork = progress >= 1f;
                        if (!finishedWork) ReportDelay(ingredientBody?.Obstacle ?? body.Obstacle ?? "no completó la preparación");
                        Change(Phase.Return);
                    }
                    break;
                case Phase.Return:
                    if (progress >= 1f && contact && matched && (tool.position - ReturnPoint).sqrMagnitude < GripTolerance * GripTolerance
                        && body.TrySupportOnTable(SupportGap, stayFixed: true))
                        Change(Phase.Release);
                    else if (elapsed > 4f)
                    {
                        ReportDelay(body.Obstacle ?? $"apoyo pendiente, palma a {error * 100f:F1} cm, descenso {progress:P0}");
                        if (MakingCoffee && (transform.position - workStand).sqrMagnitude > .01f && !recovering)
                        {
                            finishedWork = false;
                            recovering = true;
                            Change(Phase.CarryCoffee);
                        }
                        else if (!recovering) { recovering = true; Change(Phase.Return); }
                        else
                        {
                            finishedWork = false;
                            if (MakingCoffee) ReplaceFailedCup(); else body.SupportOnTable();
                            CompleteOrder();
                        }
                    }
                    break;
            }
        }

        private void CompleteOrder()
        {
            var completed = order;
            bool ready = finishedWork;
            GameObject served = null;
            DiningOrderBody servedBody = null;
            if (Serving)
            {
                served = tool.gameObject;
                tool.SetParent(servingPoint, true);
                itemAtPass = served;
                servedBody = body;
                if (cleanCup != null)
                {
                    tool = Instantiate(cleanCup, home, coffeeButton != null ? toolFacing : orientation, transform.parent).transform;
                    MountTool();
                }
            }
            else if (DispatchesFood && body != null) Destroy(tool.gameObject);
            if (DispatchesFood) body = null;
            order = null;
            phase = coffeeButton != null && (transform.position - workStand).sqrMagnitude > .0025f ? Phase.WalkBack : Phase.Idle;
            next = Time.time + (orders.Count > 0 || pending > 0 ? .45f : idleWorkPoint != null ? 6f : 2f);
            closure = 0f;
            motion.Release();
            completed?.Report(ready, served, servedBody);
        }

        private void PrepareCoffee()
        {
            if (phase == Phase.CoffeeButton)
            {
                if (hand.HasContact && (hand.PurchaseGrip.position - ButtonPalm).sqrMagnitude < .028f * .028f)
                    progress += Time.deltaTime;
                if (progress >= .22f)
                {
                    Change(Phase.Brewing);
                    Debug.Log($"[Cocina] {station} | {name} | activó la máquina con el vaso apoyado.", this);
                }
                else if (Time.time - since > 3.2f)
                {
                    ReportDelay("no alcanzó el botón de la cafetera");
                    Change(Phase.RetakeCup);
                }
                return;
            }

            float time = Mathf.Clamp01((Time.time - since) / workSeconds);
            stream.SetActive(time is >= .1f and < .96f);
            if (liquid != null && time >= .1f)
            {
                liquid.SetActive(true);
                float fill = workMotion != null && workMotion.length > 0 ? workMotion.Evaluate(time) : time;
                liquid.transform.position = tool.position + tool.up * Mathf.Lerp(.024f, .082f, fill);
            }
            if (time < 1f) return;
            finishedWork = true;
            Change(Phase.RetakeCup);
        }

        private void ReplaceFailedCup()
        {
            finishedWork = false;
            Destroy(tool.gameObject);
            orientation = toolFacing;
            tool = Instantiate(cleanCup, home, toolFacing, transform.parent).transform;
            MountTool();
        }

        private bool WalkBarista(Vector3 destination)
        {
            Vector3 delta = destination - transform.position;
            bool arrived = delta.sqrMagnitude < .008f * .008f;
            var facing = arrived ? workFacing : Quaternion.LookRotation(delta);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, 230f * Time.deltaTime);
            bool turning = Quaternion.Angle(transform.rotation, facing) > 16f;
            float stride = arrived || turning ? 0f : Mathf.Min(.78f * Time.deltaTime, delta.magnitude);
            if (stride > 0f)
            {
                Vector3 direction = delta.normalized;
                int hits = Physics.CapsuleCastNonAlloc(transform.position + Vector3.up * .30f,
                    transform.position + Vector3.up * 1.44f, .19f, direction, walkingObstacles, stride,
                    ~(1 << 31), QueryTriggerInteraction.Ignore);
                if (hits == walkingObstacles.Length) stride = 0f;
                for (int i = 0; i < hits; i++)
                    if (walkingObstacles[i].collider != null && !walkingObstacles[i].collider.transform.IsChildOf(transform))
                        stride = 0f;
                transform.position += direction * stride;
            }
            locomotion?.WalkOnly(Time.deltaTime > 0f ? stride / Time.deltaTime : 0f, turning);
            return arrived && !turning;
        }

        private void Change(Phase state)
        {
            phase = state;
            from = tool.position;
            since = Time.time;
            progress = 0f;
            if (stream != null) stream.SetActive(false);
            if (state == Phase.RetakeCup)
            {
                closure = 0f;
                workingGrip = localGrip;
                gripCandidate = 0;
                takeContact = false;
            }
            if (state == Phase.Take)
            {
                finishedWork = false;
                recovering = false;
                takeContact = false;
                workingGrip = InitialGrip;
                gripCandidate = 0;
                if (liquid != null) liquid.SetActive(false);
                workFrom = TidyingCups ? idleWorkPoint.position : workStart.position;
                workTo = TidyingCups ? workFrom : workEnd.position;
                if (ingredient != null)
                {
                    if (pastry)
                    {
                        ingredientBody.HoldOnDock();
                        ingredient.position = ingredientHome;
                        ShowGlaze(false);
                    }
                    workFrom = ingredient.position - ingredientOffset;
                    workFrom.y = workStart.position.y;
                    if ((workFrom - workEnd.position).sqrMagnitude < (workFrom - workStart.position).sqrMagnitude)
                        workTo = workStart.position;
                }
            }
            else if (state == Phase.Return && ingredientBody != null)
            {
                if (pastry) ingredientBody.HoldOnDock(); else ingredientBody.SupportOnTable();
            }
        }

        private void ShowGlaze(bool show)
        {
            foreach (var piece in decoration) piece.SetActive(show);
        }

        private void ReportDelay(string reason)
        {
            int flag = 1 << (int)phase;
            if ((reportedDelays & flag) != 0) return;
            reportedDelays |= flag;
            Debug.LogWarning($"[Cocina] {station} | {name} | {tool.name} | {phase}: {reason}.", this);
        }

        private static Vector3 Arc(Vector3 from, Vector3 to, float t, float height)
            => Vector3.Lerp(from, to, CounterChoreography.Blend(t)) + Vector3.up * (height * Mathf.Sin(t * Mathf.PI));

        private Vector3 ReturnToBoard()
        {
            Vector3 above = home + Vector3.up * .056f;
            return progress < .62f
                ? Arc(from, above, progress / .62f, .022f)
                : Vector3.Lerp(above, home, CounterChoreography.Blend((progress - .62f) / .38f));
        }

        private void OnDisable()
        {
            if (stream != null) stream.SetActive(false);
            motion.Release();
            locomotion?.WalkOnly(0f);
            if (inventoryItem == null || body == null || tool == null) return;
            body.HoldOnDock();
            tool.SetPositionAndRotation(home, orientation);
            phase = Phase.Idle;
            pending = 0;
        }
    }
}
