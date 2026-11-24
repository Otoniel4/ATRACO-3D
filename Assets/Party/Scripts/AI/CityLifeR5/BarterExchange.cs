using UnityEngine;

namespace Alarma.AI.CityLife
{
    public sealed class BarterExchange : MonoBehaviour
    {
        public enum Result { InProgress, CashPickedUp, Finished, Cancelled }
        private enum Step { PlaceItem, TakeItem, InspectItem, PutCash, CollectCash, StoreCash, StowCash, ReturnItem, StoreReturnedWatch }
        private const float ContactTimeout = 3.8f;
        [SerializeField] private Transform customerStand, deposit, sellerPocket;
        [SerializeField] private Transform customerEdge, sellerEdge, sellerTray;
        [SerializeField] private PedestrianReach seller;
        [SerializeField] private StaffWork staff;
        [SerializeField] private GameObject itemModel, cashModel;
        [SerializeField] private HandPose cashPinch;
        private PedestrianReach owner;
        private GameObject item, money;
        private Transform customerPocket, cashTouch;
        private Transform moving;
        private Animator customerBody, sellerBody;
        private AnimatorCullingMode customerCulling, sellerCulling;
        private Vector3 fromPosition, toPosition, cashBase;
        private Quaternion fromRotation, toRotation, cashBasis;
        private float cashHalfWidth, cashHalfDepth, cashContactSeconds;
        private Bounds[] cashParts;
        private Vector3 localCashBase;
        private float moveElapsed, moveDuration;
        private Step phase;
        private float elapsed;

        public Transform CustomerStand => customerStand;
        private Transform ClientSide => customerEdge != null ? customerEdge : deposit;
        private Transform ClerkSide => sellerEdge != null ? sellerEdge : deposit;
        internal Vector3 Desk => ClientSide.position;
        private Quaternion PaperFrame => Quaternion.LookRotation(-ClerkSide.right, Vector3.up);
        private bool HasPaid => phase == Step.StoreCash || phase == Step.StowCash;

        public void Configure(Transform stand, Transform surface, Transform pocket, PedestrianReach clerk, StaffWork work,
            GameObject goods, GameObject bills, Transform nearClient, Transform nearClerk, Transform tray, HandPose pinch)
        {
            customerStand = stand;
            deposit = surface;
            sellerPocket = pocket;
            seller = clerk;
            staff = work;
            itemModel = goods;
            cashModel = bills;
            customerEdge = nearClient;
            sellerEdge = nearClerk;
            sellerTray = tray;
            cashPinch = pinch;
        }

        internal Result Tick(PedestrianReach customer, float dt)
        {
            if (!isActiveAndEnabled) return Result.Cancelled;
            if (seller == null || !seller.isActiveAndEnabled)
            {
                if (owner != customer) return Result.Cancelled;
                if (!HasPaid && phase != Step.ReturnItem && phase != Step.StoreReturnedWatch) return ReturnWatch();
            }
            if (owner != customer)
            {
                Clear();
                owner = customer;
                if (customerPocket == null)
                {
                    customerPocket = new GameObject("Destino del billete").transform;
                    customerPocket.SetParent(transform, false);
                }
                item = Spawn(itemModel, owner.PurchaseGrip);
                staff.Paused = true;
                customerBody = owner.GetComponentInChildren<Animator>();
                sellerBody = seller.GetComponentInChildren<Animator>();
                customerCulling = KeepHandsActive(customerBody);
                sellerCulling = KeepHandsActive(sellerBody);
            }
            elapsed += dt;
            if (elapsed > ContactTimeout)
                return HasPaid ? Result.Finished : ReturnWatch();

            switch (phase)
            {
                case Step.PlaceItem:
                    owner.ReachObject(ClientSide, true);
                    if (Touch(owner, ClientSide))
                    {
                        Transfer(item, ClerkSide, .48f);
                        owner.Release(ClientSide);
                        phase = Step.TakeItem;
                        elapsed = 0f;
                    }
                    break;
                case Step.TakeItem:
                    seller.ReachObject(ClerkSide, true);
                    if (moving == null && Touch(seller, ClerkSide))
                    {
                        Transfer(item, seller.PurchaseGrip);
                        phase = Step.InspectItem;
                        elapsed = 0f;
                    }
                    break;
                case Step.InspectItem:
                    seller.ReachObject(ClerkSide, true);
                    if (elapsed >= .65f && Touch(seller, ClerkSide))
                    {
                        Transfer(item, sellerTray != null ? sellerTray : ClerkSide);
                        seller.Release(ClerkSide);
                        phase = Step.PutCash;
                        elapsed = 0f;
                    }
                    break;
                case Step.PutCash:
                    if (money == null)
                    {
                        sellerPocket.position = seller.PocketPoint;
                        seller.ReachObject(sellerPocket);
                        if (Touch(seller, sellerPocket))
                        {
                            TakeCashFromPocket();
                            seller.Release(sellerPocket);
                            elapsed = 0f;
                        }
                    }
                    else
                    {
                        if (CashContact(seller, ClerkSide.position, -1f, dt, holding: true))
                        {
                            AtCashAnchor(ClientSide, ClientSide.position, .48f);
                            seller.Release(cashTouch);
                            phase = Step.CollectCash;
                            elapsed = 0f;
                            cashContactSeconds = 0f;
                        }
                    }
                    break;
                case Step.CollectCash:
                    if (CashContact(owner, ClientSide.position, 1f, dt, holding: false))
                    {
                        HoldCash(owner, 1f, .2f);
                        owner.Release(cashTouch);
                        phase = Step.StoreCash;
                        elapsed = 0f;
                        return Result.CashPickedUp;
                    }
                    break;
                case Step.StoreCash:
                    if (moving != null)
                    {
                        owner.ReachObject(cashTouch, true);
                        PoseCashHand(owner, true, -(PaperFrame * Vector3.right));
                        break;
                    }
                    customerPocket.position = owner.CashPocketPoint;
                    owner.ReachObject(customerPocket, true);
                    PoseCashHand(owner, true);
                    if (Touch(owner, customerPocket, .045f))
                    {
                        Vector3 pocket = customerPocket.position - owner.transform.right * .15f - Vector3.up * .06f;
                        AtCashAnchor(customerPocket, pocket, .32f);
                        phase = Step.StowCash;
                        elapsed = 0f;
                    }
                    break;
                case Step.StowCash:
                    owner.ReachObject(customerPocket, true);
                    PoseCashHand(owner, false);
                    if (moving == null) return Result.Finished;
                    break;
                case Step.ReturnItem:
                    owner.ReachObject(ClientSide, true);
                    if (moving == null && Touch(owner, ClientSide))
                    {
                        Transfer(item, owner.PurchaseGrip);
                        owner.Release(ClientSide);
                        phase = Step.StoreReturnedWatch;
                        elapsed = 0f;
                    }
                    break;
                case Step.StoreReturnedWatch:
                    customerPocket.position = owner.PocketPoint;
                    owner.ReachObject(customerPocket);
                    if (Touch(owner, customerPocket)) return Result.Cancelled;
                    break;
            }
            return Result.InProgress;
        }

        private bool Touch(PedestrianReach hand, Transform target, float distance = .082f)
            => elapsed > .32f && hand.Reaching && (hand.PalmPosition - target.position).sqrMagnitude <= distance * distance;

        private void TakeCashFromPocket()
        {
            Transform grip = seller.PurchaseGrip;
            money = Instantiate(cashModel, grip, false);
            var root = money.transform;
            cashBasis = root.localRotation;
            Bounds bounds = default;
            bool found = false;
            foreach (var renderer in money.GetComponentsInChildren<Renderer>())
            {
                Bounds box = renderer.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 local = new Vector3((i & 1) == 0 ? box.min.x : box.max.x,
                        (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z);
                    Vector3 vertex = cashBasis * Vector3.Scale(root.InverseTransformPoint(renderer.transform.TransformPoint(local)), root.localScale);
                    if (found) bounds.Encapsulate(vertex);
                    else { bounds = new Bounds(vertex, Vector3.zero); found = true; }
                }
            }
            cashBase = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            cashHalfWidth = bounds.extents.x;
            cashHalfDepth = bounds.extents.z;
            cashParts = new[] { new Bounds(bounds.center - cashBase, bounds.size) };
            localCashBase = Quaternion.Inverse(cashBasis) * cashBase;
            HoldCash(seller, -1f, 0f);
        }

        private void HoldCash(PedestrianReach hand, float end, float seconds)
        {
            Transform grip = hand.PurchaseGrip;
            Vector3 support = grip.position - PaperFrame * CashGripGeometry.BarterPalmOffset(cashHalfWidth, cashHalfDepth, end);
            AtCashAnchor(grip, support, seconds);
        }

        private void AtCashAnchor(Transform anchor, Vector3 support, float seconds)
        {
            Quaternion frame = PaperFrame;
            Vector3 origin = support - frame * cashBase;
            Transfer(money, anchor, seconds, anchor.InverseTransformPoint(origin),
                Quaternion.Inverse(anchor.rotation) * frame * cashBasis);
        }

        private bool CashContact(PedestrianReach hand, Vector3 support, float end, float dt, bool holding)
        {
            if (cashTouch == null)
            {
                cashTouch = new GameObject("Esquina del billete").transform;
                cashTouch.SetParent(transform, false);
            }
            Quaternion frame = PaperFrame;
            cashTouch.position = support + frame * CashGripGeometry.BarterPalmOffset(cashHalfWidth, cashHalfDepth, end);
            hand.ReachObject(cashTouch, true);
            Vector3 error = Quaternion.Inverse(frame) * (hand.PurchaseGrip.position - cashTouch.position);
            bool atCorner = moving == null && hand.Reaching && CashGripGeometry.AtCorner(error);
            bool clear = atCorner && hand.FingersClearOf(money.transform);
            cashContactSeconds = clear ? cashContactSeconds + dt : 0f;
            PoseCashHand(hand, holding || atCorner, frame * Vector3.right * -end);
            return cashContactSeconds >= .18f;
        }

        private void PoseCashHand(PedestrianReach hand, bool closed, Vector3? fingers = null)
        {
            hand.TrackPackageFrame(money.transform, localCashBase, Quaternion.Inverse(cashBasis), cashParts);
            hand.UseUprightPayment();
            hand.SetObjectPose(fingers ?? hand.transform.forward, Vector3.down, closed ? .45f : 0f,
                closed && cashPinch != null ? cashPinch.Angles : null, "Billete_Alarma");
        }

        private static GameObject Spawn(GameObject prefab, Transform hand)
        {
            var model = Instantiate(prefab, hand, false);
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            return model;
        }

        private void Transfer(GameObject model, Transform anchor, float seconds = .2f,
            Vector3 position = default, Quaternion? rotation = null)
        {
            moving = model.transform;
            moving.SetParent(anchor, true);
            toPosition = position;
            toRotation = rotation ?? Quaternion.identity;
            if (seconds <= 0f)
            {
                moving.SetLocalPositionAndRotation(toPosition, toRotation);
                moving = null;
                return;
            }
            fromPosition = moving.localPosition;
            fromRotation = moving.localRotation;
            moveElapsed = 0f;
            moveDuration = seconds;
        }

        private void LateUpdate()
        {
            if (moving == null) return;
            moveElapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, moveElapsed / moveDuration);
            moving.SetLocalPositionAndRotation(Vector3.Lerp(fromPosition, toPosition, t),
                Quaternion.Slerp(fromRotation, toRotation, t));
            if (moveElapsed >= moveDuration) moving = null;
        }

        private static AnimatorCullingMode KeepHandsActive(Animator body)
        {
            if (body == null) return AnimatorCullingMode.AlwaysAnimate;
            AnimatorCullingMode previous = body.cullingMode;
            body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return previous;
        }

        private Result ReturnWatch()
        {
            if (item == null || phase == Step.PlaceItem || phase == Step.ReturnItem || phase == Step.StoreReturnedWatch)
                return Result.Cancelled;
            if (seller != null)
            {
                seller.Release(ClerkSide);
                seller.Release(sellerPocket);
                seller.Release(cashTouch);
            }
            if (money != null) Destroy(money);
            money = null;
            Transfer(item, ClientSide, .38f);
            phase = Step.ReturnItem;
            elapsed = 0f;
            return Result.InProgress;
        }

        internal void Release(PedestrianReach customer)
        {
            if (owner == customer) Clear();
        }

        private void Clear()
        {
            if (owner != null)
            {
                owner.Release(ClientSide);
                owner.Release(customerPocket);
                owner.Release(cashTouch);
            }
            if (seller != null)
            {
                seller.Release(ClerkSide);
                seller.Release(sellerPocket);
                seller.Release(cashTouch);
            }
            if (staff != null) staff.Paused = false;
            if (customerBody != null) customerBody.cullingMode = customerCulling;
            if (sellerBody != null) sellerBody.cullingMode = sellerCulling;
            customerBody = sellerBody = null;
            if (item != null) Destroy(item);
            if (money != null) Destroy(money);
            item = money = null;
            moving = null;
            owner = null;
            phase = Step.PlaceItem;
            elapsed = 0f;
            cashContactSeconds = 0f;
        }

        private void OnDisable() => Clear();
    }
}
