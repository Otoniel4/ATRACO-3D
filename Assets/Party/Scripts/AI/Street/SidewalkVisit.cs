using System;
using System.Collections.Generic;
using Alarma.AI.CityLife;
using UnityEngine;

namespace Alarma.AI.Street
{
    [Serializable]
    public sealed class SidewalkVisit
    {
        [SerializeField] private ShopActivity shop;
        [SerializeField] private int node, walkPoint, preferredInside;
        [SerializeField] private int initialInside;
        [SerializeField] private bool priority;
        [SerializeField] private Vector3 approach;
        [SerializeField] private int[] returnNodes = Array.Empty<int>();
        // Reservas de la partida en curso; no se guardan en la escena.
        private List<SidewalkWalker> customers;
        private SidewalkWalker entranceWaiter;
        private bool alarmActive;
        private float availableAt;
        private float lastDispatchAt = float.NegativeInfinity;
        private float purchaseCredit = .5f;

        public SidewalkVisit(ShopActivity activity, int streetNode, int marker, Vector3 feet, int[] alternatives = null,
            int preferredInside = 0, int initialInside = 0, bool priority = false)
        {
            shop = activity;
            node = streetNode;
            walkPoint = marker;
            approach = feet;
            returnNodes = alternatives ?? Array.Empty<int>();
            this.preferredInside = preferredInside;
            this.initialInside = initialInside;
            this.priority = priority;
        }

        public ShopActivity Shop => shop;
        public int Node => node;
        public int WalkPoint => walkPoint;
        public Vector3 Approach => approach;
        internal bool Priority => priority;
        internal bool QueuesAtEntrance => preferredInside > 0;
        internal int IncomingCount
        {
            get
            {
                int count = 0;
                if (customers != null)
                    foreach (var customer in customers)
                        if (customer.IsApproachingVisit) count++;
                return count;
            }
        }
        internal int InsideCount
        {
            get
            {
                int count = 0;
                if (customers != null)
                    foreach (var customer in customers)
                        if (customer.IsInsideVisit) count++;
                return count;
            }
        }
        internal int ReturnCount => 1 + returnNodes.Length;
        internal int ReturnNode(int choice) => choice == 0 ? node : returnNodes[choice - 1];
        private float BuyChance(float chance) => shop.Tasks.IsWithdrawal ? 1f
            : shop.DiningSeatCount > 0 ? Mathf.Max(.90f, chance) : chance;
        internal bool WantsToBuy(float chance) => purchaseCredit + BuyChance(chance) >= 1f;
        internal void RecordEntry(float chance)
        {
            purchaseCredit += BuyChance(chance);
            if (purchaseCredit >= 1f) purchaseCredit -= 1f;
        }

        internal int CompareDemand(SidewalkVisit other, int capacity)
        {
            int total = InsideCount + IncomingCount;
            int otherTotal = other.InsideCount + other.IncomingCount;
            int emptyFirst = (total != 0).CompareTo(otherTotal != 0);
            if (emptyFirst != 0) return emptyFirst;
            bool needsVisitors = priority && total < DesiredInside(capacity);
            bool otherNeedsVisitors = other.priority && otherTotal < other.DesiredInside(capacity);
            int priorityFirst = otherNeedsVisitors.CompareTo(needsVisitors);
            return priorityFirst != 0 ? priorityFirst : lastDispatchAt.CompareTo(other.lastDispatchAt);
        }

        internal bool HasExitAtDoor
        {
            get
            {
                if (customers == null) return false;
                var entrance = shop.Entrance;
                Vector3 gateway = entrance != null && entrance.Gateway != null ? entrance.Gateway.position : approach;
                foreach (var customer in customers)
                    if (customer.IsLeavingVisitNear(gateway)) return true;
                return false;
            }
        }

        internal bool EntranceBusy(SidewalkWalker visitor)
        {
            if (HasExitAtDoor || (entranceWaiter != null && entranceWaiter != visitor)) return true;
            if (customers == null) return false;
            var entrance = shop.Entrance;
            Vector3 gateway = entrance != null && entrance.Gateway != null ? entrance.Gateway.position : approach;
            foreach (var customer in customers)
                if (customer != visitor && customer.ControlsEntrance(this, gateway)) return true;
            return false;
        }

        internal bool TryWaitAtEntrance(SidewalkWalker visitor, Vector3 position)
        {
            if (entranceWaiter != null && entranceWaiter != visitor) return false;
            var entrance = shop.Entrance;
            Vector3 doorway = entrance != null && entrance.Gateway != null ? entrance.Gateway.position : approach;
            Vector3 offset = position - doorway;
            offset.y = 0f;
            if (offset.sqrMagnitude < 3.15f * 3.15f) return false;
            entranceWaiter = visitor;
            return true;
        }

        internal void LeaveEntranceWait(SidewalkWalker visitor)
        {
            if (entranceWaiter == visitor) entranceWaiter = null;
        }

        internal bool Open => !alarmActive && shop != null && shop.isActiveAndEnabled && shop.IsConfigured;
        internal void SetAlarm(bool active) => alarmActive = active;

        internal bool HasRoom(int capacity) => InsideCount + IncomingCount < Limit(capacity);
        internal int Limit(int capacity)
            => Math.Min(capacity, shop.IsService || shop.StationCount == 1 ? shop.StationCount
                : shop.StationCount + shop.CheckoutCount + Math.Min(5, shop.DiningSeatCount));

        internal int DesiredInside(int capacity)
            => shop.IsService ? Limit(capacity)
                : Math.Min(Limit(capacity), preferredInside > 0 ? preferredInside
                    : Math.Min(5, Math.Max(2, shop.CheckoutCount + shop.StationCount / 5)));

        internal int InitialInside(int capacity)
            => Math.Min(DesiredInside(capacity), Math.Min(Limit(capacity) - 1,
                initialInside > 0 ? initialInside : shop.DiningSeatCount > 0 ? 3 : 2));

        internal bool CanDispatch(int capacity)
        {
            if (!Open || Time.time < availableAt) return false;
            int incoming = IncomingCount;
            if (incoming >= 3) return false;
            if (InsideCount + incoming < Limit(capacity)) return true;
            if (incoming > 0 || customers == null) return false;

            // Adelanta un relevo si una visita ya termina y nadie más viene en camino.
            bool finishing = false;
            foreach (var customer in customers)
            {
                finishing |= customer.IsInsideVisit && customer.IsFinishingVisit;
            }
            return finishing;
        }

        internal bool CanAdmit(int capacity) => Open && InsideCount < Limit(capacity);

        // Cada reserva separa la siguiente llegada para que los clientes no coincidan en la puerta.
        internal void Reserve(SidewalkWalker visitor, float spacing, bool fromStreet = true)
        {
            customers ??= new List<SidewalkWalker>();
            if (customers.Contains(visitor)) return;
            customers.Add(visitor);
            if (!fromStreet) return;
            lastDispatchAt = Time.time;
            if (QueuesAtEntrance) spacing = Mathf.Min(spacing, 1.8f);
            availableAt = Mathf.Max(availableAt, Time.time + spacing);
        }

        internal void Release(SidewalkWalker visitor, float cooldown)
        {
            LeaveEntranceWait(visitor);
            if (customers == null || !customers.Remove(visitor)) return;
            availableAt = Mathf.Max(availableAt, Time.time + cooldown);
        }
    }

    // Busca locales alcanzables por el mismo lado de la calle. Cada local admite pocos clientes a la vez.
    internal sealed class SidewalkVisitPlanner
    {
        public const float ArrivalSpacing = 2.0f;
        private const int SearchLimit = 240;
        private const float SearchRadius = 70f;
        private readonly Queue<int> pending = new Queue<int>();
        private readonly Dictionary<int, int> cameFrom = new Dictionary<int, int>();
        private readonly List<int> order = new List<int>();

        public SidewalkVisitPlanner(int customersPerShop = 1) => Capacity = Math.Max(1, customersPerShop);

        public int Capacity { get; }

        // Ruta por la misma acera hacia un local concreto: la usan los clientes que envía la población.
        public bool Route(SidewalkGraph graph, int from, SidewalkVisit target, List<int> path)
        {
            path.Clear();
            Explore(graph, from);
            if (!cameFrom.ContainsKey(target.Node)) return false;
            Trace(from, target.Node, path);
            return true;
        }

        public void IncomingNodes(SidewalkGraph graph, SidewalkVisit visit, List<int> result)
        {
            Explore(graph, visit.Node);
            result.Clear();
            foreach (int node in order)
                if (node != visit.Node && graph.CanSpawn(node)) result.Add(node);
        }

        private void Explore(SidewalkGraph graph, int from)
        {
            Vector3 origin = graph.Position(from);
            pending.Clear();
            cameFrom.Clear();
            order.Clear();
            cameFrom.Add(from, -1);
            pending.Enqueue(from);
            while (pending.Count > 0)
            {
                int current = pending.Dequeue();
                order.Add(current);
                for (int edge = graph.EdgeStart(current); edge < graph.EdgeEnd(current); edge++)
                {
                    int next = graph.Target(edge);
                    if (cameFrom.Count >= SearchLimit || graph.Signal(edge) != SidewalkGraph.Sidewalk
                        || cameFrom.ContainsKey(next) || (graph.Position(next) - origin).sqrMagnitude > SearchRadius * SearchRadius) continue;
                    cameFrom.Add(next, current);
                    pending.Enqueue(next);
                }
            }
        }

        private void Trace(int from, int to, List<int> path)
        {
            for (int n = to; n != from; n = cameFrom[n]) path.Add(n);
            path.Reverse();
        }
    }
}
