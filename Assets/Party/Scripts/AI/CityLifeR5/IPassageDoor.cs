using System.Collections.Generic;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    public interface IPassageDoor
    {
        Transform Gateway { get; }
        Vector3 PassageNormal { get; }
        float PassageHalfWidth { get; }
        float ApproachSeconds { get; }
        bool NeedsOpening { get; }
        bool InReach(Vector3 position);
        bool OwnsLeaf(Collider collider);
        bool TryGetPassageContact(Vector3 shoulder, out Vector3 point, out Vector3 normal);
        void RequestPassage(Vector3 position);
        void KeepClearFor(Vector3 position);
    }

    public static class PassageDoors
    {
        private static readonly List<IPassageDoor> Parents = new List<IPassageDoor>(4);

        public static IPassageDoor FromLeaf(Collider collider)
        {
            // Una fachada puede tener una puerta peatonal y otro portón en el mismo objeto.
            collider.GetComponentsInParent(false, Parents);
            foreach (var door in Parents)
                if (door is Behaviour component && component.isActiveAndEnabled && door.OwnsLeaf(collider))
                    return door;
            return null;
        }
    }
}
