using Alarma.AI.CityLife;
using Alarma.Core.Contracts;
using Alarma.Player.Items;
using UnityEngine;

namespace Alarma.City.Playtest
{
    // Gesto de sacar el botín a mano mientras se mantiene E (IGrabSource). La barra se reparte entre las piezas y cada
    // tramo es un movimiento continuo de la mano derecha, sin saltos: se acerca en arco al fajo (o a las joyas), baja,
    // lo agarra, lo levanta, lo lleva en arco hasta la boca de la bolsa (colgada a la izquierda, ReviewLootBagView),
    // lo mete y lo suelta adentro. Un solo marcador recorre esa curva y la mano lo sigue (PedestrianReach).
    // Al empezar, el jugador se acerca y se pone de frente a la fuente (el brazo nunca queda estirado en el aire) y la
    // bolsa abierta se apoya en el mostrador junto al cajón: la mano va y viene de lado, sin cruzar el cuerpo.
    // Los dedos de la mano derecha se cierran sobre el fajo mientras lo lleva y se abren al soltarlo en la bolsa.
    // Si se suelta E, la fuente devuelve las piezas. Solo es presentación: lo robado lo decide el objeto al completarse.
    // Corre después de la mano (orden 100): la pieza tomada sigue a la palma ya resuelta en este cuadro.
    [DefaultExecutionOrder(200)]
    public sealed class ReviewGrabGesture : MonoBehaviour
    {
        // Fases dentro de cada tramo (0–1): acercarse, agarrar, llevar y meter en la bolsa.
        private const float ReachEnd = .30f, GrabAt = .38f, GraspEnd = .46f, CarryEnd = .86f, ReleaseAt = .95f;
        private const float Hover = .04f, ReachLift = .10f, CarryLift = .16f, IntoBag = .10f; // alturas en metros
        private const float FallbackCycle = .75f; // sin piezas (teclado de la caja fuerte): va y vuelve
        private const float StandOff = .5f, BagBeside = .32f, BagCloser = .38f; // distancia a la fuente; bolsa al costado y más cerca
        private const float ArmReach = .5f, LeanRange = .35f; // hasta dónde llega el brazo sin inclinarse y cuánto más con el torso
        private const int Solids = ~((1 << 29) | (1 << 30) | (1 << 31));
        private static readonly Vector3 Stash = new Vector3(-.1f, 1f, .2f); // sin bolsa a la vista: delante de la cintura
        [SerializeField] private ReviewInteraction interaction;
        [SerializeField] private ReviewCharacterView view;
        [SerializeField] private ReviewLootBagView bagView;
        [SerializeField] private ReviewPlayerMotor motor;
        [SerializeField] private ReviewReachLean lean;
        private Transform marker;
        private IGrabSource source;
        private Transform inHand;
        private Quaternion heldTurn; // giro de la pieza respecto del jugador al tomarla
        private Vector3 start, grabbedFrom; // de dónde salió la mano en la primera pieza y dónde estaba la pieza tomada
        private int segment, grabbed;     // tramo actual y última pieza agarrada (−1 ninguna)
        private float time, closed;       // closed: 0 mano abierta, 1 cerrada sobre el fajo
        private HandGripPose fingers;
        private Transform fingersPalm;

        public void Configure(ReviewInteraction objects, ReviewCharacterView character, ReviewLootBagView bag, ReviewPlayerMotor body,
            ReviewReachLean torso)
        {
            interaction = objects; view = character; bagView = bag; motor = body; lean = torso;
        }

        private void Awake()
        {
            marker = new GameObject("Mano: botín").transform;
            marker.SetParent(transform, false);
        }

        private void OnEnable() { if (interaction != null) interaction.HoldEnded += Ended; }
        private void OnDisable() { if (interaction != null) interaction.HoldEnded -= Ended; Ended(null, false); fingers?.Restore(); }

        // Devuelve los dedos antes de que la animación del cuadro siguiente los vuelva a escribir.
        private void Update() => fingers?.Restore();

        private void LateUpdate()
        {
            var hand = view != null ? view.CurrentReach : null;
            closed = Mathf.MoveTowards(closed, inHand != null ? 1f : 0f, Time.deltaTime * 8f);
            if (hand == null || interaction == null || !(interaction.Holding is IGrabSource target)) { CloseFingers(); return; }
            if (source != target) Begin(target, hand);
            Follow(hand);

            Quaternion palm = Quaternion.LookRotation(transform.forward, Vector3.up);
            Vector3 opening = bagView != null && bagView.TryGetOpening(out var mouth) ? mouth : transform.TransformPoint(Stash);
            int count = source.PieceCount;
            if (count == 0) { Fallback(hand, palm, opening); return; }

            float span = Mathf.Clamp01(interaction.Progress) * count;
            int index = Mathf.Min(count - 1, Mathf.FloorToInt(span));
            float part = span - index;
            if (index != segment) { Store(); segment = index; } // la pieza anterior ya está en la bolsa

            var piece = source.Piece(index);
            bool holdingThis = grabbed == index;
            if (!holdingThis && (piece == null || !piece.gameObject.activeInHierarchy)) return; // ya no está: espera el próximo tramo
            Vector3 above = (holdingThis ? grabbedFrom : piece.position) + Vector3.up * Hover;
            Vector3 from = index == 0 ? start : opening + Vector3.up * Hover;

            Vector3 point;
            if (part < ReachEnd) point = Arc(from, above, Ease(part / ReachEnd), ReachLift);
            else if (part < GraspEnd)
            {
                // Baja los dedos sobre el fajo, lo toma y lo levanta un poco.
                float t = (part - ReachEnd) / (GraspEnd - ReachEnd);
                point = above + Vector3.down * (Hover * Mathf.Sin(t * Mathf.PI));
                if (part >= GrabAt && !holdingThis) Grab(piece, index);
            }
            else
            {
                if (!holdingThis) Grab(piece, index); // por si la barra avanzó de golpe
                Vector3 mouthTop = opening + Vector3.up * Hover;
                point = part < CarryEnd
                    ? Arc(above, mouthTop, Ease((part - GraspEnd) / (CarryEnd - GraspEnd)), CarryLift)
                    : Vector3.Lerp(mouthTop, opening + Vector3.down * IntoBag, Ease((part - CarryEnd) / (1f - CarryEnd)));
                if (part >= ReleaseAt) Store();
            }
            marker.SetPositionAndRotation(point, palm);
            Lean(point);
            hand.ReachObject(marker, fromAbove: true);
            CloseFingers();
        }

        // Cierra los dedos de la mano derecha según «closed» (la pose de la mano la dejó PedestrianReach, orden 100).
        private void CloseFingers()
        {
            if (closed <= .001f || view == null || view.RightPalm == null) return;
            if (fingers == null || fingersPalm != view.RightPalm) { fingersPalm = view.RightPalm; fingers = new HandGripPose(fingersPalm, true); }
            fingers.Capture(null, null);
            fingers.Curl(closed * .85f, false);
        }

        // Si el punto queda más allá del brazo (el cajón al otro lado del mostrador), se inclina sobre el mostrador.
        private void Lean(Vector3 point)
        {
            if (lean == null) return;
            Vector3 shoulder = transform.position + Vector3.up * 1.4f + transform.right * .18f; // hombro derecho erguido
            lean.Request((Vector3.Distance(shoulder, point) - ArmReach) / LeanRange);
        }

        // Recorrido de «a» a «b» que sube en el medio (una parábola de «lift» metros), para no arrastrar la mano.
        private static Vector3 Arc(Vector3 a, Vector3 b, float t, float lift)
            => Vector3.Lerp(a, b, t) + Vector3.up * (lift * 4f * t * (1f - t));

        // Arranca y llega despacio, como un brazo de verdad.
        private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        private void Begin(IGrabSource target, PedestrianReach hand)
        {
            source = target;
            segment = 0;
            grabbed = -1;
            time = 0f;
            inHand = null;
            start = hand.PalmPosition;
            source.BeginGrab();
            Approach(target.HandPoint);
            if (bagView != null)
            {
                Vector3 toward = Vector3.ProjectOnPlane(target.HandPoint - transform.position, Vector3.up);
                var facing = toward.sqrMagnitude > .0001f ? Quaternion.LookRotation(toward) : transform.rotation;
                bagView.SetDown(FindCounterSpot(target.HandPoint, out var spot), spot, facing);
            }
        }

        // Se para de frente a la fuente, a un brazo de distancia (si está más lejos camina; si está más cerca no retrocede).
        private void Approach(Vector3 point)
        {
            if (motor == null) return;
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < .0001f) return;
            float distance = to.magnitude;
            Vector3 stand = transform.position + to / distance * Mathf.Max(0f, distance - StandOff);
            motor.AlignTo(new Pose(stand, Quaternion.LookRotation(to)));
        }

        // Lugar del mostrador al lado del cajón (primero a la izquierda del jugador, la mano que sostiene la bolsa; después
        // a la derecha) donde apoyar la
        // bolsa: superficie a la altura de la fuente, libre por arriba.
        private bool FindCounterSpot(Vector3 source, out Vector3 spot)
        {
            Vector3 toward = source - transform.position;
            toward.y = 0f;
            Vector3 right = Vector3.Cross(Vector3.up, toward.normalized);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 probe = source + right * (side * BagBeside) - toward.normalized * BagCloser; // del lado del jugador
                if (!Physics.Raycast(probe + Vector3.up * .6f, Vector3.down, out var hit, 1f, Solids, QueryTriggerInteraction.Ignore)) continue;
                if (hit.point.y < source.y - .25f || hit.point.y > source.y + .15f || hit.normal.y < .8f) continue;
                spot = hit.point;
                return true;
            }
            spot = Vector3.zero;
            return false;
        }

        // Toma la pieza: desde ahora viaja con la palma derecha (sin hacerla hija de un hueso: la sigue cuadro a cuadro).
        private void Grab(Transform piece, int index)
        {
            grabbed = index;
            grabbedFrom = piece.position;
            inHand = piece;
            piece.SetParent(null, true);
            heldTurn = Quaternion.Inverse(transform.rotation) * piece.rotation;
        }

        private void Follow(PedestrianReach hand)
        {
            if (inHand == null) return;
            inHand.SetPositionAndRotation(hand.PalmPosition + Vector3.down * .02f, transform.rotation * heldTurn);
        }

        // La pieza queda dentro de la bolsa.
        private void Store()
        {
            if (inHand == null) return;
            inHand.gameObject.SetActive(false);
            inHand = null;
        }

        private void Fallback(PedestrianReach hand, Quaternion palm, Vector3 opening)
        {
            time += Time.deltaTime;
            float t = Mathf.PingPong(time / (FallbackCycle * .5f), 1f);
            marker.SetPositionAndRotation(Vector3.Lerp(source.HandPoint, opening, Ease(t)), palm);
            hand.Reach(marker, .12f);
        }

        private void Ended(IInteractable ended, bool completed)
        {
            if (source == null) return;
            if (!completed) source.CancelGrab(); // las piezas vuelven al cajón o a la vitrina
            var hand = view != null ? view.CurrentReach : null;
            if (hand != null) hand.Release(marker);
            source = null;
            inHand = null;
        }
    }
}
