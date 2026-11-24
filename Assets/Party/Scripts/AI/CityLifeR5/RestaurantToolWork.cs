using UnityEngine;

namespace Alarma.AI.CityLife
{
    [DefaultExecutionOrder(135)]
    public sealed class RestaurantToolWork : MonoBehaviour
    {
        private enum Phase { Idle, Take, Lift, Work, Return }
        [SerializeField] private PedestrianReach hand;
        [SerializeField] private Transform tool, workStart, workEnd, ingredient;
        [SerializeField] private GameObject stream, liquid;
        [SerializeField] private Vector3 localGrip, localFingers, localNormal;
        [SerializeField] private float[] gripAngles;
        [SerializeField] private bool recurring;
        private readonly CommerceHandMotion motion = new();
        private readonly float[] posedAngles = new float[15];
        private Phase phase;
        private DiningOrderBody body, ingredientBody;
        private Bounds[] gripSurfaces;
        private Transform rightJaw, leftJaw;
        private Quaternion rightJawRest, leftJawRest;
        private Quaternion orientation;
        private Vector3 home, from, goal, workFrom, workTo, ingredientOffset;
        private float since, next, progress, closure, jawClosure;
        private int pending;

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

        private void Awake()
        {
            home = tool.position;
            orientation = tool.rotation;
            gripSurfaces = DiningOrderBody.VisiblePartBounds(tool);
            body = new DiningOrderBody(tool.gameObject, transform);
            body.SupportOnTable();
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
                ingredientOffset = ingredient.position - workStart.position;
                ingredientBody = new DiningOrderBody(ingredient.gameObject, transform);
                ingredientBody.SupportOnTable();
            }
            next = Time.time + 2f + Mathf.Repeat(transform.localPosition.x, 2f);
        }

        private void Update()
        {
            if (phase == Phase.Idle)
            {
                if (Time.time < next || pending == 0 && !recurring) return;
                if (pending > 0) pending--;
                Change(Phase.Take);
            }

            goal = phase switch
            {
                Phase.Lift => Arc(from, workFrom, progress, .115f),
                Phase.Work => Arc(workFrom, workTo, progress, ingredient == null ? 0f : .054f),
                Phase.Return => Arc(from, home, progress, .15f),
                _ => tool.position
            };
            Vector3 gripPoint = goal + orientation * localGrip;
            bool close = phase != Phase.Take || (hand.PurchaseGrip.position - gripPoint).sqrMagnitude < .046f * .046f;
            closure = Mathf.MoveTowards(closure, close ? 1f : 0f, Time.deltaTime * 7f);
            if (rightJaw != null && leftJaw != null)
            {
                jawClosure = Mathf.MoveTowards(jawClosure, phase == Phase.Work ? 1f : 0f, Time.deltaTime * 5f);
                float opening = 10f * (1f - jawClosure);
                rightJaw.localRotation = Quaternion.AngleAxis(opening, Vector3.up) * rightJawRest;
                leftJaw.localRotation = Quaternion.AngleAxis(-opening, Vector3.up) * leftJawRest;
            }
            for (int i = 0; i < posedAngles.Length; i++) posedAngles[i] = gripAngles[i] * closure;
            hand.SetObjectPose(orientation * localFingers, orientation * localNormal, closure, posedAngles);
            hand.TrackPackageFrame(tool, Vector3.zero, Quaternion.identity, gripSurfaces);
            hand.UseKitchenReach();
            motion.Follow(hand, gripPoint, 1.25f, .055f);
        }

        private void LateUpdate()
        {
            if (phase == Phase.Idle) return;
            Vector3 grip = hand.PurchaseGrip.position;
            Vector3 reached = grip - orientation * localGrip;
            float error = Vector3.Distance(reached, goal);
            bool contact = hand.HasContact && error < .023f;
            float elapsed = Time.time - since;
            if (phase == Phase.Take)
            {
                if (contact && error < .012f && closure >= .90f)
                {
                    body.LiftFromTable();
                    Change(Phase.Lift);
                }
                else if (elapsed > 3.1f) Rest();
                return;
            }

            // La herramienta sigue la palma resuelta y el volumen se comprueba contra el mobiliario.
            bool moved = body.Move(reached, orientation, ingredient);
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
                float duration = phase == Phase.Work ? 1.6f : .86f;
                progress = Mathf.Clamp01(progress + Time.deltaTime / duration);
            }

            switch (phase)
            {
                case Phase.Lift:
                    if (progress >= 1f && contact && matched) Change(Phase.Work);
                    else if (elapsed > 4f) Change(Phase.Return);
                    break;
                case Phase.Work:
                    if (stream != null)
                    {
                        stream.SetActive(contact && matched && progress < .95f);
                        if (progress > .36f && liquid != null) liquid.SetActive(true);
                    }
                    if (progress >= 1f || elapsed > 4.5f) Change(Phase.Return);
                    break;
                case Phase.Return:
                    if (progress >= 1f && contact && matched || elapsed > 4f) Rest();
                    break;
            }
        }

        private void Rest()
        {
            body.SupportOnTable();
            Change(Phase.Idle);
            next = Time.time + (pending > 0 ? .45f : 6.5f);
            closure = 0f;
            motion.Release();
        }

        private void Change(Phase state)
        {
            phase = state;
            from = tool.position;
            since = Time.time;
            progress = 0f;
            if (stream != null) stream.SetActive(false);
            if (state == Phase.Take)
            {
                if (liquid != null) liquid.SetActive(false);
                workFrom = workStart.position;
                workTo = workEnd.position;
                if (ingredient != null)
                {
                    workFrom = ingredient.position - ingredientOffset;
                    workFrom.y = workStart.position.y;
                    if ((workFrom - workEnd.position).sqrMagnitude < (workFrom - workStart.position).sqrMagnitude)
                        workTo = workStart.position;
                }
            }
            else if (state == Phase.Return)
                ingredientBody?.SupportOnTable();
        }

        private static Vector3 Arc(Vector3 from, Vector3 to, float t, float height)
            => Vector3.Lerp(from, to, CounterChoreography.Blend(t)) + Vector3.up * (height * Mathf.Sin(t * Mathf.PI));

        private void OnDisable()
        {
            if (stream != null) stream.SetActive(false);
            motion.Release();
        }
    }
}
