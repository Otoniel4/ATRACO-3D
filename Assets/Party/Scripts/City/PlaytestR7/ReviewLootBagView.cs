using Alarma.Core.Contracts;
using Alarma.Heist.Loot;
using Alarma.Player.Items;
using UnityEngine;

namespace Alarma.City.Playtest
{
    // Muestra la bolsa de botín del jugador según el inventario:
    // - Elegida en la barra (LootBag.Ready): la mano izquierda, cerrada, la toma de las asas (marcador Grip_R) y la bolsa
    //   cuelga con física de péndulo: se balancea al caminar y girar, choca con la pierna y con paredes, muebles y piso
    //   (no los atraviesa). La derecha queda libre para robar.
    // - Guardada con botín adentro: cruzada en la espalda. Guardada y vacía, o lanzada: no se ve.
    // - Sacando botín (IGrabSource con piezas): la mano izquierda la apoya en el mostrador junto al cajón (SetDown) o,
    //   sin mostrador, la sostiene abierta delante de la cadera; la derecha mete cada fajo por la boca (TryGetOpening).
    // El modelo va dentro de un pivote: el FBX trae en su raíz el giro de ejes de Blender y no se debe pisar.
    // El brazo izquierdo la sigue con IK de dos huesos (TwoBoneIk). Corre después de la inclinación del torso (95).
    [DefaultExecutionOrder(96)]
    public sealed class ReviewLootBagView : MonoBehaviour
    {
        private const float HandScale = .85f, BackScale = .75f, CounterScale = .62f, BlendSeconds = .35f;
        // Medidas de build_loot_bag.py (escala 1): radio del cuerpo, altura del cierre y del centro del cuerpo.
        private const float BodyRadius = .15f, TopHeight = .30f, CenterHeight = .15f;
        // Grosor de la pierna; cuánto balanceo conserva por cuadro y qué tan rápido vuelve a colgar derecha (por segundo):
        // se mueve poco, como una bolsa con peso.
        private const float LegRadius = .15f, Damping = .88f, Settle = 9f;
        private const int Solids = ~((1 << 29) | (1 << 30) | (1 << 31)); // sin NPC, jugador ni interfaz
        private static readonly Collider[] Touching = new Collider[12];
        private static readonly Vector3 HeldOpen = new Vector3(-.2f, .98f, .34f); // asas al sostenerla abierta: izquierda, delante
        private static readonly Vector3 BackOffset = new Vector3(0f, -.08f, -.27f); // desde el pecho: abajo y atrás
        [SerializeField] private LootBag bag;
        [SerializeField] private ReviewCharacterView rig;
        [SerializeField] private GameObject model;
        [SerializeField] private ReviewInteraction interaction;
        private Transform pivot, handle;
        private SphereCollider probe;
        private Vector3 handleLocal; // asas respecto de la base de la bolsa (pivote), a escala 1
        private Vector3 bob, lastBob; // centro del cuerpo de la bolsa (péndulo) y su posición en el cuadro anterior
        private bool swinging;
        private bool onCounter;
        private Vector3 counterSpot;
        private Quaternion counterFacing;
        private float blend; // 0 colgando de la mano, 1 apoyada para llenarla
        private Transform posedUpper, posedLower;
        private Quaternion upperPose, lowerPose;
        private HandGripPose grip;

        public void Configure(LootBag lootBag, ReviewCharacterView character, GameObject bagModel, ReviewInteraction objects)
        {
            bag = lootBag; rig = character; model = bagModel; interaction = objects;
        }

        private bool Filling => bag != null && bag.Ready && interaction != null && interaction.Holding is IGrabSource source && source.PieceCount > 0;

        private void OnEnable() { if (rig != null) rig.RigChanged += ForgetHand; }

        private void OnDisable()
        {
            if (rig != null) rig.RigChanged -= ForgetHand;
            RestoreArm();
        }

        private void Update() => RestoreArm();

        private void LateUpdate()
        {
            if (bag == null || rig == null || rig.Chest == null || !bag.Owned || (!bag.Ready && !bag.HasLoot)) { Hide(); return; }
            if (pivot == null) Create();
            pivot.gameObject.SetActive(true);
            Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up), Vector3.up);

            if (!bag.Ready)
            {
                // Guardada con botín: en la espalda, acostada de lado a lado detrás del pecho.
                blend = 0f;
                swinging = false;
                pivot.localScale = Vector3.one * BackScale;
                pivot.rotation = facing;
                pivot.position = rig.Chest.position + facing * BackOffset - Vector3.up * (CenterHeight * BackScale);
                return;
            }

            blend = Mathf.MoveTowards(blend, Filling ? 1f : 0f, Time.deltaTime / BlendSeconds);
            float t = Mathf.SmoothStep(0f, 1f, blend);
            Quaternion along = facing * Quaternion.Euler(0f, 90f, 0f); // largo de la bolsa en el sentido del paso

            // Colgando: las asas en la palma izquierda y el cuerpo donde lo deja el péndulo.
            Vector3 palm = rig.LeftPalm != null ? rig.LeftPalm.position : transform.TransformPoint(-.25f, .8f, 0f);
            Quaternion hangTurn = Swing(palm, along);
            Vector3 hangBase = palm - hangTurn * handleLocal * HandScale;

            // Para llenarla: sobre el mostrador, o sostenida abierta delante de la cadera izquierda.
            Quaternion placeTurn = onCounter ? counterFacing * Quaternion.Euler(0f, 90f, 0f) : along;
            float placeScale = onCounter ? CounterScale : HandScale;
            Vector3 placeBase = onCounter ? counterSpot : transform.TransformPoint(HeldOpen) - placeTurn * handleLocal * placeScale;

            pivot.localScale = Vector3.one * Mathf.Lerp(HandScale, placeScale, t);
            pivot.rotation = Quaternion.Slerp(hangTurn, placeTurn, t);
            pivot.position = Vector3.Lerp(hangBase, placeBase, t);
            HoldWithLeftHand(handle.position, t);
        }

        // Péndulo de un punto: el centro de la bolsa sigue su inercia y la gravedad, a la distancia fija de las asas.
        // Se lo saca de la pierna y de lo que esté tocando. Devuelve el giro con el que cuelga.
        private Quaternion Swing(Vector3 grip, Quaternion along)
        {
            float rope = (handleLocal.y - CenterHeight) * HandScale;
            if (!swinging)
            {
                bob = lastBob = grip + Vector3.down * rope;
                swinging = true;
            }
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            Vector3 velocity = (bob - lastBob) * Damping;
            lastBob = bob;
            bob += velocity + Physics.gravity * (dt * dt);
            bob = Vector3.Lerp(bob, grip + Vector3.down * rope, 1f - Mathf.Exp(-Settle * dt)); // tira hacia colgar derecha
            bob = grip + (bob - grip).normalized * rope;

            float radius = BodyRadius * HandScale;
            // La pierna: un cilindro vertical en el centro del jugador.
            Vector3 fromBody = bob - transform.position;
            fromBody.y = 0f;
            float gap = LegRadius + radius;
            if (fromBody.sqrMagnitude < gap * gap)
            {
                Vector3 outward = fromBody.sqrMagnitude > .0001f ? fromBody.normalized : -transform.right;
                bob += outward * (gap - fromBody.magnitude);
            }
            // Paredes, muebles y piso.
            probe.radius = radius;
            int count = Physics.OverlapSphereNonAlloc(bob, radius, Touching, Solids, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var other = Touching[i];
                if (other.transform.root == transform.root) continue;
                if (Physics.ComputePenetration(probe, bob, Quaternion.identity, other, other.transform.position, other.transform.rotation,
                        out var direction, out float distance))
                    bob += direction * distance;
            }
            bob = grip + (bob - grip).normalized * rope;

            Vector3 up = (grip - bob).normalized;
            return Quaternion.FromToRotation(Vector3.up, up) * along;
        }

        // La mano izquierda se cierra en las asas y, al apoyar la bolsa, el brazo va con ellas.
        private void HoldWithLeftHand(Vector3 target, float weight)
        {
            if (rig.LeftUpperArm == null || rig.LeftLowerArm == null || rig.LeftPalm == null) return;
            posedUpper = rig.LeftUpperArm; posedLower = rig.LeftLowerArm;
            upperPose = posedUpper.localRotation; lowerPose = posedLower.localRotation;
            if (grip == null) grip = new HandGripPose(rig.LeftPalm, false);
            grip.Capture(null, null);
            if (weight > .001f)
            {
                Vector3 elbowOut = -transform.right * .6f + Vector3.down * .4f - transform.forward * .2f;
                TwoBoneIk.Solve(posedUpper, posedLower, rig.LeftPalm, target, elbowOut, weight);
            }
            grip.Curl(.9f, false);
        }

        // Devuelve el brazo y los dedos antes de que la animación del cuadro siguiente los vuelva a escribir.
        private void RestoreArm()
        {
            grip?.Restore();
            if (posedLower != null) posedLower.localRotation = lowerPose;
            if (posedUpper != null) posedUpper.localRotation = upperPose;
            posedUpper = posedLower = null;
        }

        // Cambió el personaje (F1–F4): la mano es otra.
        private void ForgetHand()
        {
            RestoreArm();
            grip = null;
            swinging = false;
        }

        private void Hide()
        {
            blend = 0f;
            swinging = false;
            if (pivot != null) pivot.gameObject.SetActive(false);
        }

        // Dónde apoyarla mientras se llena: sobre el mostrador («onTop») o, si no hay lugar, sostenida delante.
        public void SetDown(bool onTop, Vector3 spot, Quaternion facing)
        {
            onCounter = onTop; counterSpot = spot; counterFacing = Quaternion.Euler(0f, facing.eulerAngles.y, 0f);
        }

        // Boca de la bolsa (el cierre, en la parte de arriba del cuerpo) mientras se está llenando: el fajo entra por ahí.
        public bool TryGetOpening(out Vector3 point)
        {
            bool open = pivot != null && pivot.gameObject.activeSelf && Filling;
            point = open ? pivot.TransformPoint(new Vector3(handleLocal.x, TopHeight, handleLocal.z)) : Vector3.zero;
            return open;
        }

        private void Create()
        {
            pivot = new GameObject("Bolsa de botín (jugador)").transform;
            var shown = Instantiate(model, pivot, false).transform; // conserva el giro de ejes del FBX
            foreach (var part in shown.GetComponentsInChildren<Collider>(true)) Destroy(part);
            handle = FindChild(shown, "Grip_R") ?? shown;
            handleLocal = pivot.InverseTransformPoint(handle.position);
            // Esfera para medir con qué se superpone la bolsa (ComputePenetration); en la capa de interfaz, no choca. Va
            // aparte del pivote para que su escala no cambie el radio.
            var contact = new GameObject("Contacto de la bolsa") { layer = 31 };
            probe = contact.AddComponent<SphereCollider>();
            probe.isTrigger = true;
        }

        private static Transform FindChild(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private void OnDestroy()
        {
            if (pivot != null) Destroy(pivot.gameObject);
            if (probe != null) Destroy(probe.gameObject);
        }
    }
}
