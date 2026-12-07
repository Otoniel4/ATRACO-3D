using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Police
{
    // Reserva de agentes (patrones Factory y Object Pool): crea un agente solo cuando no hay uno libre (Create es la
    // fábrica) y los reutiliza en vez de destruirlos, para no pagar la creación en plena persecución.
    public sealed class PoliceOfficerPool : MonoBehaviour
    {
        [SerializeField] private PoliceOfficer prefab;
        [SerializeField] private PoliceOfficer[] roster;
        private readonly Dictionary<int, Stack<PoliceOfficer>> idle = new Dictionary<int, Stack<PoliceOfficer>>();
        private readonly Dictionary<PoliceOfficer, int> assignment = new Dictionary<PoliceOfficer, int>();
        private int created;

        public void Configure(PoliceOfficer[] officerPrefabs) => roster = officerPrefabs;

        public PoliceOfficer Get(Vector3 position, Quaternion rotation, int appearance)
        {
            int slot = roster != null && roster.Length > 0 ? appearance % roster.Length : 0;
            var available = Available(slot);
            var officer = available.Count > 0 ? available.Pop() : Create(slot);
            officer.transform.SetPositionAndRotation(position, rotation);
            officer.gameObject.SetActive(true);
            return officer;
        }

        public void Release(PoliceOfficer officer)
        {
            officer.gameObject.SetActive(false);
            Available(assignment[officer]).Push(officer);
        }

        private Stack<PoliceOfficer> Available(int slot)
        {
            if (!idle.TryGetValue(slot, out var stack)) idle.Add(slot, stack = new Stack<PoliceOfficer>());
            return stack;
        }

        private PoliceOfficer Create(int slot)
        {
            var template = roster != null && roster.Length > 0 ? roster[slot] : prefab;
            var officer = Instantiate(template, transform);
            officer.name = template.name + " " + ++created;
            officer.gameObject.SetActive(false);
            assignment.Add(officer, slot);
            return officer;
        }
    }
}
