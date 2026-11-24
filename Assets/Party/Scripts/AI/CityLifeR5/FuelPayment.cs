using UnityEngine;

namespace Alarma.AI.CityLife
{
    [DefaultExecutionOrder(140)]
    public sealed class FuelPayment : MonoBehaviour
    {
        public enum Result { InProgress, Stored, Cancelled, Collected }
        private enum Step { Pocket, Offer, PickUp, Carry, OpenDrawer, Deposit, ReleaseBill, CloseDrawer }
        [SerializeField] private PedestrianReach clerk;
        [SerializeField] private Transform counter, drawer, deposit, handoff;
        [SerializeField] private GameObject billPrefab;
        [SerializeField] private HandPose pinch;
        [SerializeField, Min(1)] private int priceCents = 2000;
        [SerializeField] private int tillCents;
        private PedestrianReach customer, holder;
        private Transform customerTarget, clerkTarget, bill;
        private Vector3 drawerClosed, drawerOpen, paperBase, paperOffset;
        private Quaternion paperBasis, fromRotation, toRotation, exchangeFrame;
        private Bounds[] paperParts;
        private Step step;
        private float elapsed, contact, slide, heldEnd;
        private Vector3 fromPosition, toPosition, exchangePoint;
        private const float TransferSeconds = .27f;
        public int PriceCents => priceCents;
        public string BlockedGesture => step switch
        {
            Step.Pocket => "el conductor no alcanzó su bolsillo",
            Step.Offer => "el conductor no logró extender el billete",
            Step.PickUp => "el encargado no agarró la esquina del billete",
            Step.Carry => "el encargado no inició el depósito",
            Step.OpenDrawer => "el cajón de efectivo no abrió",
            Step.Deposit => "el encargado no alcanzó el cajón con el billete",
            Step.ReleaseBill => "el billete no terminó de apoyarse en el cajón",
            _ => "el cajón de efectivo no cerró"
        };
        public bool IsConfigured => clerk != null && counter != null && drawer != null && deposit != null
            && billPrefab != null && pinch != null;

        public void Configure(PedestrianReach worker, Transform surface, Transform cashDrawer, Transform depositPoint,
            GameObject money, HandPose fingers, Transform handoffPoint = null)
        {
            clerk = worker;
            counter = surface;
            drawer = cashDrawer;
            deposit = depositPoint;
            billPrefab = money;
            pinch = fingers;
            handoff = handoffPoint;
        }

        private void Awake()
        {
            drawerClosed = drawer.localPosition;
            drawerOpen = drawerClosed + drawer.parent.InverseTransformVector(counter.forward * (handoff == null ? -.23f : .24f));
            customerTarget = MakeTarget("Contacto del conductor");
            clerkTarget = MakeTarget("Contacto del encargado");
        }

        private Transform MakeTarget(string label)
        {
            var target = new GameObject(label).transform;
            target.SetParent(transform, false);
            return target;
        }

        public Result Collect(PedestrianReach payer, float dt, ref int walletCents)
        {
            if (step >= Step.Carry || payer == null || clerk == null || !clerk.isActiveAndEnabled || walletCents < priceCents
                || tillCents > int.MaxValue - priceCents) return Result.Cancelled;
            if (customer == null)
            {
                customer = payer;
                Vector3 direction = Vector3.ProjectOnPlane(customer.transform.position - clerk.transform.position, Vector3.up);
                if (direction.sqrMagnitude < .04f) direction = Exchange.forward;
                exchangeFrame = Quaternion.LookRotation(Vector3.Cross(direction, Vector3.up));
                exchangePoint = Vector3.Lerp(clerk.transform.position, customer.transform.position, .5f) + Vector3.up * 1.10f;
            }
            if (customer != payer) return Result.Cancelled;
            elapsed += dt;
            if (elapsed > 6f) return Result.Cancelled;
            switch (step)
            {
                case Step.Pocket:
                    if (Reach(customer, customer.CashPocketPoint))
                    {
                        SpawnBill();
                        Change(Step.Offer);
                    }
                    break;
                case Step.Offer:
                    if (HoldContact(Corner(customer, 1f, true), dt))
                    {
                        Change(Step.PickUp);
                    }
                    break;
                case Step.PickUp:
                    bool offered = Corner(customer, 1f, true);
                    bool received = Corner(clerk, -1f, false);
                    if (HoldContact(offered && received && slide <= 0f, dt))
                    {
                        Hold(clerk, -1f);
                        customer.Release(customerTarget);
                        customer = null;
                        walletCents -= priceCents;
                        tillCents += priceCents;
                        Change(Step.Carry);
                        return Result.Collected;
                    }
                    break;
            }
            return Result.InProgress;
        }

        private void KeepBillInHand()
        {
            clerk.CarryRelaxed();
            Pose(clerk, true, -1f, clerk.transform.forward);
        }

        public Result Store(float dt)
        {
            if (bill == null || step < Step.Carry) return Result.Cancelled;
            if (step == Step.Carry)
            {
                clerk.Release(clerkTarget);
                Change(Step.OpenDrawer);
            }
            elapsed += dt;
            if (elapsed > 6f) return Result.Cancelled;
            switch (step)
            {
                case Step.OpenDrawer:
                    KeepBillInHand();
                    if (MoveDrawer(drawerOpen, dt))
                    {
                        Place(clerk.PurchaseGrip, clerk.PurchaseGrip.position - DrawerCornerOffset, DrawerFrame);
                        Change(Step.Deposit);
                    }
                    break;
                case Step.Deposit:
                    if (ReachDrawer(holdingBill: true))
                    {
                        holder = null;
                        Place(deposit, deposit.position, DrawerFrame);
                        Change(Step.ReleaseBill);
                    }
                    break;
                case Step.ReleaseBill:
                    ReachDrawer(holdingBill: false);
                    if (slide <= 0f && elapsed >= TransferSeconds + .18f)
                    {
                        clerk.Release(clerkTarget);
                        Change(Step.CloseDrawer);
                    }
                    break;
                case Step.CloseDrawer:
                    if (slide > 0f || !MoveDrawer(drawerClosed, dt)) break;
                    ResetExchange();
                    return Result.Stored;
            }
            return Result.InProgress;
        }

        private Vector3 DrawerDirection => handoff == null ? counter.forward : -counter.forward;
        private Quaternion DrawerFrame => Quaternion.LookRotation(DrawerDirection);
        private Vector3 DrawerCornerOffset
        {
            get
            {
                Vector3 corner = PaperCorner(1f);
                // La mano derecha entra por la esquina del cajón más cercana a ese hombro.
                corner.z = -corner.z;
                return DrawerFrame * corner;
            }
        }

        private bool ReachDrawer(bool holdingBill)
        {
            Vector3 desiredGrip = deposit.position + DrawerCornerOffset + Vector3.up * .014f;
            bool solved = clerk.TryGetSolvedHand(clerkTarget, out var palm, out var grip);
            // El billete sigue al marcador del agarre. Compensa su distancia a la palma antes de soltarlo.
            Vector3 target = solved ? desiredGrip - Vector3.ClampMagnitude(grip - palm, .12f) : desiredGrip;
            Pose(clerk, holdingBill, -1f, DrawerDirection);
            bool reached = Reach(clerk, target);
            return reached && solved && slide <= 0f
                && CashGripGeometry.AtCorner(Quaternion.Inverse(DrawerFrame) * (grip - desiredGrip));
        }

        private void Change(Step next) { step = next; elapsed = 0f; contact = 0f; }

        private bool MoveDrawer(Vector3 target, float dt)
        {
            drawer.localPosition = Vector3.MoveTowards(drawer.localPosition, target, dt * .6f);
            return drawer.localPosition == target;
        }

        private bool Reach(PedestrianReach actor, Vector3 target)
        {
            Transform contactPoint = Target(actor);
            contactPoint.position = target;
            actor.ReachObject(contactPoint, true);
            actor.UseUprightPayment();
            return elapsed >= .32f && actor.TryGetSolvedHand(contactPoint, out var palm, out _)
                && (palm - target).sqrMagnitude < .05f * .05f;
        }

        private Transform Target(PedestrianReach actor) => actor == clerk ? clerkTarget : customerTarget;

        private Transform Exchange => handoff != null ? handoff : counter;
        private Quaternion Frame => exchangeFrame;
        private Vector3 PaperCorner(float end)
            => CashGripGeometry.BarterPalmOffset(paperParts[0].extents.x, paperParts[0].extents.z, end);
        private Vector3 CornerOffset(float end) => Frame * PaperCorner(end);

        private bool Corner(PedestrianReach actor, float end, bool holding)
        {
            bool approaching = Reach(actor, exchangePoint + CornerOffset(end));
            Pose(actor, holding || approaching, end);
            var target = Target(actor);
            return approaching && actor.TryGetSolvedHand(target, out _, out var solvedGrip)
                && CashGripGeometry.AtCorner(Quaternion.Inverse(Frame) * (solvedGrip - target.position)) && actor.FingersClearOf(bill);
        }

        private bool HoldContact(bool touching, float dt)
        {
            contact = touching ? contact + dt : 0f;
            return contact >= .18f;
        }

        private void Pose(PedestrianReach actor, bool closed, float end, Vector3? fingers = null)
        {
            actor.TrackPackageFrame(bill, paperOffset, Quaternion.Inverse(paperBasis), paperParts);
            actor.SetObjectPose(fingers ?? Frame * Vector3.right * -end, Vector3.down, closed ? .45f : 0f,
                closed && pinch != null ? pinch.Angles : null, "Billete_Alarma");
        }

        private void SpawnBill()
        {
            bill = Instantiate(billPrefab, customer.PurchaseGrip, false).transform;
            paperBasis = bill.localRotation;
            Bounds bounds = default;
            bool first = true;
            foreach (var renderer in bill.GetComponentsInChildren<Renderer>())
            {
                Bounds part = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var local = new Vector3((corner & 1) == 0 ? part.min.x : part.max.x,
                        (corner & 2) == 0 ? part.min.y : part.max.y, (corner & 4) == 0 ? part.min.z : part.max.z);
                    var point = paperBasis * Vector3.Scale(bill.InverseTransformPoint(renderer.transform.TransformPoint(local)), bill.localScale);
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            paperBase = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            paperOffset = Quaternion.Inverse(paperBasis) * paperBase;
            paperParts = new[] { new Bounds(bounds.center - paperBase, bounds.size) };
            Hold(customer, 1f);
            bill.SetLocalPositionAndRotation(toPosition, toRotation);
            slide = 0f;
        }

        private void Hold(PedestrianReach actor, float end)
        {
            holder = actor;
            heldEnd = end;
            Place(actor.PurchaseGrip, actor.PurchaseGrip.position - CornerOffset(end), Frame);
        }

        private void Place(Transform parent, Vector3 support, Quaternion frame)
        {
            bill.SetParent(parent, true);
            fromPosition = bill.localPosition;
            fromRotation = bill.localRotation;
            toPosition = parent.InverseTransformPoint(support - frame * paperBase);
            toRotation = Quaternion.Inverse(parent.rotation) * frame * paperBasis;
            slide = TransferSeconds;
        }

        private void LateUpdate()
        {
            if (bill == null) return;
            if (slide > 0f)
            {
                slide = Mathf.Max(0f, slide - Time.deltaTime);
                float t = Mathf.SmoothStep(0f, 1f, 1f - slide / TransferSeconds);
                bill.SetLocalPositionAndRotation(Vector3.Lerp(fromPosition, toPosition, t), Quaternion.Slerp(fromRotation, toRotation, t));
            }
            else if (holder != null && (step == Step.Offer || step == Step.PickUp || step == Step.Deposit))
            {
                // La muñeca puede girar al extender el brazo. Conserva la esquina del papel en la palma.
                bool atDrawer = step == Step.Deposit;
                Quaternion frame = atDrawer ? DrawerFrame : Frame;
                Vector3 corner = atDrawer ? DrawerCornerOffset : CornerOffset(heldEnd);
                Vector3 position = holder.PurchaseGrip.position - corner - frame * paperBase;
                bill.SetPositionAndRotation(position, frame * paperBasis);
            }
        }

        public void ResetExchange()
        {
            if (clerk != null) clerk.Release(clerkTarget);
            if (customer != null) customer.Release(customerTarget);
            if (bill != null) Destroy(bill.gameObject);
            bill = null;
            customer = holder = null;
            slide = 0f;
            if (drawer != null) drawer.localPosition = drawerClosed;
            Change(Step.Pocket);
        }

        private void OnDisable() => ResetExchange();
    }
}
