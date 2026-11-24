using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Traffic
{
    internal sealed class TrafficRightOfWay
    {
        private const float RequestLifetime = .5f;
        private const int ContestedBatchSize = 2;

        private sealed class JunctionPass
        {
            internal int Approach, Admitted;
            internal readonly HashSet<TrafficCar> Cars = new HashSet<TrafficCar>();
            internal readonly List<(int approach, float renewedAt)> Waiting = new List<(int, float)>(4);

            internal void Wait(int approach, float now)
            {
                for (int i = 0; i < Waiting.Count; i++)
                {
                    if (Waiting[i].approach != approach) continue;
                    Waiting[i] = (approach, now);
                    return;
                }
                Waiting.Add((approach, now));
            }
        }

        private sealed class ServiceLot
        {
            internal TrafficCar Moving;
            internal readonly List<TrafficCar> Departures = new List<TrafficCar>(4);
        }

        private readonly int[] junctions;
        private readonly bool[] compoundJunctions;
        private readonly JunctionPass[] crossings;
        private readonly Dictionary<Transform, ServiceLot> lots = new Dictionary<Transform, ServiceLot>();

        internal TrafficRightOfWay(RoadNetwork roads)
        {
            junctions = BuildJunctions(roads, out compoundJunctions);
            crossings = new JunctionPass[junctions.Length];
        }

        internal int Junction(int link) => junctions[link];

        internal bool TryCross(int junction, int approach, LinkControl control, TrafficCar car)
        {
            JunctionPass pass = crossings[junction] ??= new JunctionPass();
            if (pass.Cars.Contains(car)) return true;

            float now = Time.time;
            for (int i = pass.Waiting.Count - 1; i >= 0; i--)
                if (now - pass.Waiting[i].renewedAt > RequestLifetime) pass.Waiting.RemoveAt(i);

            if (pass.Cars.Count == 0)
            {
                if (pass.Waiting.Count != 0 && pass.Waiting[0].approach != approach)
                {
                    pass.Wait(approach, now);
                    return false;
                }
                if (pass.Waiting.Count != 0) pass.Waiting.RemoveAt(0);
                pass.Approach = approach;
                pass.Admitted = 0;
            }
            else
            {
                // Si otro acceso pide paso, deja despejar el grupo y respeta el orden de llegada.
                bool contested = pass.Waiting.Count > 1
                    || pass.Waiting.Count == 1 && pass.Waiting[0].approach != approach;
                if (pass.Approach != approach || compoundJunctions[junction]
                    || control == LinkControl.Stop || control == LinkControl.Yield
                    || contested && pass.Admitted >= ContestedBatchSize)
                {
                    pass.Wait(approach, now);
                    return false;
                }
            }

            pass.Cars.Add(car);
            pass.Admitted++;
            return true;
        }

        internal void LeaveCrossing(int junction, TrafficCar car)
        {
            crossings[junction]?.Cars.Remove(car);
        }

        internal void RequestDeparture(Transform site, TrafficCar car)
        {
            ServiceLot lot = Lot(site);
            if (!lot.Departures.Contains(car)) lot.Departures.Add(car);
        }

        internal bool TryDriveThrough(Transform site, TrafficCar car)
        {
            ServiceLot lot = Lot(site);
            if (lot.Moving != null) return lot.Moving == car;
            if (lot.Departures.Count > 0 && lot.Departures[0] != car) return false;
            lot.Moving = car;
            return true;
        }

        internal void LeaveLotPath(Transform site, TrafficCar car)
        {
            if (!lots.TryGetValue(site, out var lot)) return;
            if (lot.Moving == car) lot.Moving = null;
            lot.Departures.Remove(car);
            if (lot.Moving == null && lot.Departures.Count == 0) lots.Remove(site);
        }

        private ServiceLot Lot(Transform site)
        {
            if (!lots.TryGetValue(site, out var lot))
            {
                lot = new ServiceLot();
                lots.Add(site, lot);
            }
            return lot;
        }

        private static int[] BuildJunctions(RoadNetwork roads, out bool[] compounds)
        {
            int count = roads.LinkCount;
            var parent = new int[count];
            var incoming = new int[count];
            var signalApproaches = new Dictionary<int, int>();
            for (int i = 0; i < count; i++) { parent[i] = i; incoming[i] = -1; }

            for (int link = 0; link < count; link++)
            {
                for (int i = 0; i < roads.NextCount(link); i++)
                {
                    int successor = roads.Next(link, i);
                    if (incoming[successor] >= 0) Join(link, incoming[successor]);
                    else incoming[successor] = link;
                }
                int signal = roads.Signal(link);
                if (signal < 0) continue;
                if (signalApproaches.TryGetValue(signal, out int previous)) Join(link, previous);
                else signalApproaches.Add(signal, link);
            }

            var separate = new int[count];
            for (int i = 0; i < count; i++) separate[i] = Find(i);

            // En un enlace corto, la parte trasera puede seguir en el primer cruce al llegar al siguiente.
            for (int link = 0; link < count; link++)
            {
                if (incoming[link] < 0) continue;
                float length = 0f;
                for (int i = 1; i < roads.PointCount(link) && length <= 7f; i++)
                    length += Vector3.Distance(roads.Point(link, i - 1), roads.Point(link, i));
                if (length <= 7f) Join(link, incoming[link]);
            }
            for (int i = 0; i < count; i++) parent[i] = Find(i);
            compounds = new bool[count];
            for (int i = 0; i < count; i++)
                if (separate[i] != separate[parent[i]]) compounds[parent[i]] = true;
            return parent;

            int Find(int link)
            {
                while (link != parent[link])
                {
                    parent[link] = parent[parent[link]];
                    link = parent[link];
                }
                return link;
            }

            void Join(int a, int b) => parent[Find(a)] = Find(b);
        }
    }
}
