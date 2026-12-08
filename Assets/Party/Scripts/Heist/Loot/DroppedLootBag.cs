using System.Collections.Generic;
using System.Linq;
using Alarma.Core.Contracts;
using UnityEngine;

namespace Alarma.Heist.Loot
{
    // Bolsa en el piso (lanzada con G). Tiene física para caer y rodar, y se recoge con E: el botín pasa a la bolsa
    // de quien la toma.
    public sealed class DroppedLootBag : MonoBehaviour, IInteractable
    {
        private IReadOnlyList<LootLedger.Entry> lots = System.Array.Empty<LootLedger.Entry>();
        private int value;

        public static DroppedLootBag Spawn(GameObject model, Vector3 position, Vector3 velocity, IReadOnlyList<LootLedger.Entry> contents)
        {
            // El modelo va dentro de una raíz propia: el FBX trae en su raíz el giro de ejes de Blender y no se debe pisar.
            var bag = new GameObject("Bolsa de botín");
            bag.transform.position = position;
            if (model != null) Instantiate(model, bag.transform, false);
            // Las mallas importadas pueden traer colliders no convexos, que un Rigidbody no admite: una caja que la envuelve.
            foreach (var part in bag.GetComponentsInChildren<Collider>()) DestroyImmediate(part);
            var box = bag.AddComponent<BoxCollider>();
            var renderers = bag.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                box.center = bounds.center - position;
                box.size = bounds.size;
            }
            else box.size = new Vector3(.45f, .35f, .3f);
            Vector3 heading = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (heading.sqrMagnitude > .01f) bag.transform.rotation = Quaternion.LookRotation(heading) * Quaternion.Euler(0f, 90f, 0f);
            var body = bag.AddComponent<Rigidbody>();
            body.mass = 8f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity = velocity;
            var dropped = bag.AddComponent<DroppedLootBag>();
            dropped.lots = contents;
            dropped.value = contents.Sum(e => e.Amount);
            return dropped;
        }

        public float InteractionDuration => 0f;
        public Vector3 PromptPoint => transform.position + Vector3.up * .35f;
        public string PromptFor(GameObject interactor) => $"Recoger bolsa (${value:N0})";
        public bool CanInteract(GameObject interactor) => interactor.GetComponent<LootBag>() != null; // recogerla devuelve la bolsa al inventario

        public string Interact(GameObject interactor)
        {
            var bag = interactor.GetComponent<LootBag>();
            if (bag == null) return "";
            bag.PickUp(lots);
            Destroy(gameObject);
            return $"Bolsa recogida: ${bag.Value:N0}";
        }
    }
}
