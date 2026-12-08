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
        [SerializeField] private ReviewInput input;
        [SerializeField] private ReviewPlayerMotor motor;
        [SerializeField] private Transform view;
        [SerializeField] private LootBag bag;
        private IInteractable holding;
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

        public void Configure(ReviewInput controls, ReviewPlayerMotor body, Transform camera, LootBag lootBag)
        {
            input = controls; motor = body; view = camera; bag = lootBag;
        }

        private void Update()
        {
            Focus = null; Prompt = ""; Ready = false; Progress = -1f;
            if (input == null || motor == null || view == null || !input.Active || motor.Blocked) { Release(); return; }
            if (input.ThrowPressed && holding == null && bag != null && bag.Throw(view.forward)) Say("Bolsa lanzada");

            var target = Find();
            string prompt = target?.PromptFor(gameObject);
            if (string.IsNullOrEmpty(prompt)) { Release(); return; }
            Focus = target; Prompt = prompt; Ready = target.CanInteract(gameObject);
            if (holding != null && holding != target || !Ready) { Release(); return; }

            float duration = target.InteractionDuration;
            if (duration <= 0f) { if (input.InteractPressed) Say(target.Interact(gameObject)); return; }
            if (holding == null)
            {
                if (!input.InteractPressed) return;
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
                if (found != null) return found; // el mostrador no tapa la caja: se alcanza por encima
            }

            IInteractable best = null;
            float bestDistance = float.PositiveInfinity;
            Vector3 front = chest + transform.forward * .8f;
            count = Physics.OverlapSphereNonAlloc(front, NearRadius, Around, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                if (Around[i].transform.IsChildOf(transform)) continue;
                var found = Around[i].GetComponentInParent<IInteractable>();
                if (found == null) continue;
                float distance = (Around[i].ClosestPoint(front) - front).sqrMagnitude;
                if (distance < bestDistance) { best = found; bestDistance = distance; }
            }
            return best;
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
