using System;
using Alarma.Core.Contracts;
using Alarma.Heist.Loot;
using UnityEngine;

namespace Alarma.City.Playtest
{
    // Tecla E sobre objetos (IInteractable): busca lo que el jugador mira a su alcance, muestra qué se puede hacer y,
    // si la acción es larga, la completa mientras se mantenga E con el jugador quieto. G lanza la bolsa de botín.
    // Corre antes que las puertas: si hay un objeto enfocado, la E es para él. Robar a la vista delata (IConspicuous).
    [DefaultExecutionOrder(-90)]
    public sealed class ReviewInteraction : MonoBehaviour, IFeedbackSource, IConspicuous
    {
        private const float Reach = 2.2f, Probe = .15f, NearRadius = 1f;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static readonly Collider[] Around = new Collider[24];
        private static readonly RaycastHit[] Between = new RaycastHit[16];
        // Lo que tapa: todo menos autos, personas, el jugador y la capa de ayudas.
        private const int Solid = ~((1 << 28) | (1 << 29) | (1 << 30) | (1 << 31));
        [SerializeField] private ReviewInput input;
        [SerializeField] private ReviewPlayerMotor motor;
        [SerializeField] private Transform view;
        [SerializeField] private LootBag bag;
        private IInteractable holding;
        // Lo que rechazó la pulsación (faltaba la bolsa, por ejemplo): si se sigue manteniendo E y queda listo, empieza solo.
        private IInteractable refused;
        private float held;

        public IInteractable Focus { get; private set; }
        // La acción larga en curso (E mantenida); null si no hay ninguna.
        public IInteractable Holding => holding;
        // Sacando botín a la vista (IGrabSource: caja, vitrina, caja fuerte): cámaras y guardias lo notan como a un arma.
        public bool Conspicuous => holding is IGrabSource;
        public string Prompt { get; private set; } = "";
        public bool Ready { get; private set; }
        // 0–1 mientras se mantiene E; negativo si no hay acción en curso.
        public float Progress { get; private set; } = -1f;
        public event Action<string> Feedback;
        // Terminó la acción larga: true si se completó, false si se soltó E o se dejó de mirar el objeto.
        public event Action<IInteractable, bool> HoldEnded;
        // Se pulsó E sobre algo que todavía no se puede usar (falta la bolsa en la mano, una herramienta...): quien sabe
        // resolverlo (por ejemplo, sacar la bolsa) lo escucha.
        public event Action<IInteractable> RefusedPress;

        public void Configure(ReviewInput controls, ReviewPlayerMotor body, Transform camera, LootBag lootBag)
        {
            input = controls; motor = body; view = camera; bag = lootBag;
        }

        private void Update()
        {
            Focus = null; Prompt = ""; Ready = false; Progress = -1f;
            if (input != null && !input.InteractHeld) refused = null;
            if (input == null || motor == null || view == null || !input.Active || motor.Blocked) { Release(); return; }
            if (input.ThrowPressed && holding == null && bag != null && bag.Throw(view.forward)) Say("Bolsa lanzada");

            var target = Find();
            string prompt = target?.PromptFor(gameObject);
            if (string.IsNullOrEmpty(prompt)) { Release(); return; }
            Focus = target; Prompt = prompt; Ready = target.CanInteract(gameObject);
            if (!Ready && holding == null && input.InteractPressed) { refused = target; RefusedPress?.Invoke(target); }
            if (holding != null && holding != target || !Ready) { Release(); return; }

            float duration = target.InteractionDuration;
            if (duration <= 0f) { if (input.InteractPressed) Say(target.Interact(gameObject)); return; }
            if (holding == null)
            {
                if (!input.InteractPressed && !(input.InteractHeld && ReferenceEquals(refused, target))) return;
                refused = null;
                holding = target; held = 0f; motor.HoldStill = true;
            }
            if (!input.InteractHeld) { Release(); return; }
            held += Time.deltaTime;
            Progress = Mathf.Clamp01(held / duration);
            if (held < duration) return;
            Release(completed: true);
            Say(target.Interact(gameObject));
        }

        // Lo que está en la mira a su alcance (también detrás de un mostrador); si no, lo más cercano delante del pecho.
        private IInteractable Find()
        {
            Vector3 chest = transform.position + Vector3.up * 1.2f;
            float far = Vector3.Distance(view.position, chest) + Reach;
            int count = Physics.SphereCastNonAlloc(view.position, Probe, view.forward, Hits, far, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(Hits, 0, count, ByDistance.Instance);
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance > 0f && Vector3.Distance(hit.point, chest) > Reach) continue;
                var found = hit.collider.GetComponentInParent<IInteractable>();
                if (found != null && Reachable(found, hit.collider, chest)) return found; // el mostrador no tapa la caja: se alcanza por encima
            }

            IInteractable best = null;
            float bestDistance = float.PositiveInfinity;
            Vector3 front = chest + transform.forward * .8f;
            count = Physics.OverlapSphereNonAlloc(front, NearRadius, Around, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                if (Around[i].transform.IsChildOf(transform)) continue;
                var found = Around[i].GetComponentInParent<IInteractable>();
                if (found == null || !Reachable(found, Around[i], chest)) continue;
                float distance = (Around[i].ClosestPoint(front) - front).sqrMagnitude;
                if (distance < bestDistance) { best = found; bestDistance = distance; }
            }
            return best;
        }

        // Se alcanza si entre el pecho y el objeto no hay nada más alto que el pecho (una pared, una persiana o una puerta
        // cerradas): por encima de un mostrador sí se llega; a la camioneta detrás de la persiana del garaje, no.
        private bool Reachable(IInteractable found, Collider part, Vector3 chest)
        {
            Transform owner = found is Component component ? component.transform : part.transform;
            Vector3 gap = part.bounds.ClosestPoint(chest) - chest;
            float distance = gap.magnitude;
            if (distance < .05f) return true;
            int count = Physics.RaycastNonAlloc(chest, gap / distance, Between, distance, Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform blocker = Between[i].collider.transform;
                if (blocker.IsChildOf(owner) || blocker.IsChildOf(transform)) continue;
                if (Between[i].collider.bounds.max.y > chest.y + .1f) return false;
            }
            return true;
        }

        private sealed class ByDistance : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly ByDistance Instance = new ByDistance();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }

        private void Release(bool completed = false)
        {
            if (holding == null) return;
            if (motor != null) motor.HoldStill = false;
            var ended = holding;
            holding = null;
            HoldEnded?.Invoke(ended, completed);
            held = 0f;
        }

        private void Say(string message) { if (!string.IsNullOrEmpty(message)) Feedback?.Invoke(message); }

        // Apagado (al subir a un auto, en un menú): sin esto quedaba el último mensaje en pantalla todo el viaje.
        private void OnDisable()
        {
            Release();
            Focus = null; Prompt = ""; Ready = false; Progress = -1f;
        }
    }
}
