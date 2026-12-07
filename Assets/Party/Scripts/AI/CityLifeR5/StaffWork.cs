using UnityEngine;

namespace Alarma.AI.CityLife
{
    // Atiende a quien está en la planta y vuelve a mirar su puesto al quedar libre.
    public sealed class StaffWork : MonoBehaviour, IShopWorker
    {
        [SerializeField] private ShopActivity shop;
        [SerializeField] private Transform head, workstation;
        [SerializeField] private RestaurantToolWork stockWork;
        [SerializeField] private float radius = 3.2f;
        private Transform customer;
        private Quaternion headRest;
        private float next, yaw, jobRequestedAt;

        public bool Paused { get; set; }

        public void Configure(ShopActivity activity, Transform headBone, Transform focus, float lookRadius)
        {
            shop = activity;
            head = headBone;
            workstation = focus;
            radius = lookRadius;
        }

        public void ConfigureStock(RestaurantToolWork work) => stockWork = work;

        public void Attend() => next = Time.time;

        private void OnEnable()
        {
            if (head != null) headRest = head.localRotation;
            next = Time.time + Random.Range(.1f, .7f);
            if (stockWork != null && shop != null) shop.Transaction += RestockAfterSale;
        }

        private void OnDisable()
        {
            if (stockWork != null && shop != null) shop.Transaction -= RestockAfterSale;
            if (head != null) head.localRotation = headRest;
            customer = null;
            yaw = 0f;
        }

        private void RestockAfterSale(ShoppingSession session, ShopAction action)
        {
            if (action != ShopAction.Collected || Time.time < jobRequestedAt) return;
            jobRequestedAt = Time.time + 12f;
            stockWork.Attend();
        }

        private void LateUpdate()
        {
            if (head == null) return;
            if (!Paused && Time.time >= next)
            {
                customer = shop != null ? shop.CustomerNear(transform, radius) : null;
                next = Time.time + .65f;
            }
            Transform focus = customer != null && customer.gameObject.activeInHierarchy ? customer : workstation;
            float desired = 0f;
            if (!Paused && focus != null)
            {
                Vector3 direction = Vector3.ProjectOnPlane(focus.position - transform.position, Vector3.up);
                if (direction.sqrMagnitude > .01f)
                    desired = Mathf.Clamp(Vector3.SignedAngle(transform.forward, direction, Vector3.up), -42f, 42f);
            }
            yaw = Mathf.MoveTowards(yaw, desired, 105f * Time.deltaTime);
            head.localRotation = Quaternion.AngleAxis(yaw, head.parent.InverseTransformDirection(Vector3.up)) * headRest;
        }
    }
}
