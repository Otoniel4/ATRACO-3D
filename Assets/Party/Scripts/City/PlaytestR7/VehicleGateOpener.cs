using Alarma.AI.CityLife;
using Alarma.Vehicles;
using UnityEngine;

namespace Alarma.City.Playtest
{
    // Abre sola una persiana o un portón cuando se acerca un auto manejado: al volante la E sirve para bajarse,
    // así que el conductor no puede apretarla para abrir. Mientras el auto siga cerca, la puerta no se cierra.
    public sealed class VehicleGateOpener : MonoBehaviour
    {
        private const int VehicleLayer = 28, PlayerLayer = 30;
        // Ya abierta, tampoco se cierra mientras el jugador ande a pie cerca (va hacia el auto del garaje o sale de él):
        // antes se bajaba a los 3,5 s y lo dejaba encerrado o tapaba el auto.
        private const float WalkerReach = 6f;
        [SerializeField] private Behaviour door; // un IPassageDoor (Unity no guarda campos de interfaz)
        [SerializeField] private float reach = 6f;
        private readonly Collider[] nearby = new Collider[16];
        private IPassageDoor passage;

        public void Configure(Behaviour gate, float distance)
        {
            door = gate;
            reach = distance;
        }

        private void Awake() => passage = door as IPassageDoor;

        private void Update()
        {
            if (passage == null || passage.Gateway == null) return;
            Vector3 gateway = passage.Gateway.position;
            int count = Physics.OverlapSphereNonAlloc(gateway, reach, nearby, 1 << VehicleLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var car = nearby[i].GetComponentInParent<DrivableCar>();
                if (car == null || !car.Driven) continue;
                passage.RequestPassage(car.transform.position);
                return;
            }
            if (passage.NeedsOpening) return;
            count = Physics.OverlapSphereNonAlloc(gateway, WalkerReach, nearby, 1 << PlayerLayer, QueryTriggerInteraction.Ignore);
            if (count > 0) passage.RequestPassage(nearby[0].transform.position);
        }
    }
}
