using UnityEngine;

namespace Alarma.AI.CityLife
{
    [DefaultExecutionOrder(130)]
    public sealed class OfficeWork : MonoBehaviour, IShopWorker
    {
        private const float TapSeconds = .44f;
        private static readonly float[] FingerAngles = { 4f, 9f, 18f, 20f, 22f };
        [SerializeField] private PedestrianReach hand;
        [SerializeField] private Transform[] keys;
        [SerializeField] private ShopActivity shop;
        [SerializeField] private int lane;
        private readonly CommerceHandMotion motion = new CommerceHandMotion();
        private Vector3[] rest;
        private Vector3 palmOffset, keyRest;
        private float next, started, pressDepth;
        private int firstKey, currentKey, pressed = -1;
        private bool working;

        public void Configure(PedestrianReach reach, Transform[] keycaps, ShopActivity counter = null, int checkout = 0)
        {
            hand = reach;
            keys = keycaps;
            shop = counter;
            lane = checkout;
        }

        private void Awake()
        {
            rest = new Vector3[keys.Length];
            for (int i = 0; i < keys.Length; i++) rest[i] = keys[i].localPosition;
            next = Time.time + Random.Range(.35f, 2.3f);
        }

        private void Update()
        {
            if (shop != null && shop.Lanes[lane].Count != 0)
            {
                if (working) StopBurst();
                return;
            }

            float now = Time.time;
            if (!working)
            {
                if (now < next) return;
                working = true;
                started = now;
                firstKey = Random.Range(0, keys.Length);
                palmOffset = transform.up * .026f - transform.forward * .063f;
            }

            float t = now - started - .48f;
            if (t >= keys.Length * TapSeconds) { StopBurst(); return; }
            int step = Mathf.Max(0, Mathf.FloorToInt(t / TapSeconds));
            currentKey = (firstKey + step) % keys.Length;
            float stroke = Mathf.Clamp01((t - step * TapSeconds) / TapSeconds);
            Vector3 up = transform.up;
            keyRest = keys[currentKey].parent.TransformPoint(rest[currentKey]);
            pressDepth = Mathf.Sin(stroke * Mathf.PI);
            Vector3 contact = keyRest + up * (.035f - .028f * pressDepth) + palmOffset;
            hand.SetObjectPose(transform.forward, -up, .09f, FingerAngles);
            motion.Follow(hand, contact, 1.75f, .055f);
        }

        private void LateUpdate()
        {
            if (!working) return;
            if (pressed != currentKey) ResetKey();
            if (!hand.TryGetIndexTip(out Vector3 fingertip) || !hand.Reaching) { ResetKey(); return; }
            Vector3 offset = Vector3.ClampMagnitude(hand.PalmPosition - fingertip, .14f);
            palmOffset = Vector3.MoveTowards(palmOffset, offset, .42f * Time.deltaTime);

            Vector3 up = transform.up;
            Vector3 relative = fingertip - keyRest;
            float height = Vector3.Dot(relative, up);
            if (!hand.HasContact || height < 0f || height > .014f
                || (relative - up * height).sqrMagnitude > .019f * .019f)
            {
                ResetKey();
                return;
            }
            keys[currentKey].position = keyRest - up * (.005f * pressDepth);
            pressed = currentKey;
        }

        private void ResetKey()
        {
            if (pressed < 0) return;
            keys[pressed].localPosition = rest[pressed];
            pressed = -1;
        }

        private void StopBurst()
        {
            motion.Release();
            ResetKey();
            working = false;
            next = Time.time + Random.Range(1.7f, 4.6f);
        }

        private void OnDisable()
        {
            motion.Release();
            ResetKey();
            working = false;
        }
    }
}
