using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;

namespace Alarma.Traffic
{
    // Recorrido por los carriles del tráfico (RoadNetwork), respetando el sentido de cada calle, con A* sobre los carriles.
    // Empieza en el carril más cercano al jugador y termina en el más cercano al destino. Puntos casi en línea recta se
    // juntan, así la línea del mapa usa pocos tramos.
    public sealed class RoadRoutePlanner : MonoBehaviour, IRoutePlanner
    {
        private const float StraightDegrees = 4f;
        [SerializeField] private RoadNetwork network;
        private float[] lengths;
        private float[] cost;
        private int[] parent;
        private bool[] closed;
        private readonly List<int> open = new List<int>();
        private readonly List<int> chain = new List<int>();
        private readonly List<Vector3> raw = new List<Vector3>();

        public void Configure(RoadNetwork roads) => network = roads;

        public bool TryPlan(Vector3 from, Vector3 to, List<Vector3> route)
        {
            route.Clear();
            if (network == null || network.LinkCount == 0) return false;
            Prepare();
            var (startLink, startIndex) = Nearest(from);
            var (goalLink, goalIndex) = Nearest(to);
            raw.Clear();
            raw.Add(from);
            if (startLink == goalLink && goalIndex >= startIndex)
                AddPoints(startLink, startIndex, goalIndex);
            else if (Search(startLink, startIndex, goalLink, goalIndex))
            {
                AddPoints(startLink, startIndex, network.PointCount(startLink) - 1);
                for (int i = chain.Count - 2; i >= 1; i--) AddPoints(chain[i], 1, network.PointCount(chain[i]) - 1);
                AddPoints(goalLink, 1, goalIndex);
            }
            else return false;
            raw.Add(to);
            Simplify(raw, route);
            return true;
        }

        // A*: el costo de un carril es lo recorrido hasta su final. El destino se alcanza entrando a su carril y recorriéndolo
        // hasta el punto más cercano. Deja en «chain» los carriles desde el destino hasta el inicio.
        private bool Search(int startLink, int startIndex, int goalLink, int goalIndex)
        {
            int count = network.LinkCount;
            for (int i = 0; i < count; i++) { cost[i] = float.PositiveInfinity; parent[i] = -1; closed[i] = false; }
            open.Clear();
            cost[startLink] = Partial(startLink, startIndex, network.PointCount(startLink) - 1);
            open.Add(startLink);
            Vector3 goal = network.Point(goalLink, goalIndex);
            int goalParent = -1;
            float best = float.PositiveInfinity;
            while (open.Count > 0)
            {
                int pick = 0;
                float pickScore = float.PositiveInfinity;
                for (int i = 0; i < open.Count; i++)
                {
                    int link = open[i];
                    float score = cost[link] + Vector3.Distance(End(link), goal);
                    if (score < pickScore) { pickScore = score; pick = i; }
                }
                int current = open[pick];
                open.RemoveAt(pick);
                if (closed[current]) continue;
                closed[current] = true;
                if (pickScore >= best) break;
                for (int n = 0; n < network.NextCount(current); n++)
                {
                    int next = network.Next(current, n);
                    if (next == goalLink)
                    {
                        float total = cost[current] + Partial(goalLink, 0, goalIndex);
                        if (total < best) { best = total; goalParent = current; }
                    }
                    if (closed[next]) continue;
                    float reach = cost[current] + lengths[next];
                    if (reach >= cost[next]) continue;
                    cost[next] = reach;
                    parent[next] = current;
                    open.Add(next);
                }
            }
            if (goalParent < 0) return false;
            chain.Clear();
            chain.Add(goalLink);
            // El carril del destino puede ser también un paso anterior (vuelta a la manzana): se sigue la cadena de padres.
            for (int link = goalParent; link >= 0 && chain.Count <= count; link = link == startLink ? -1 : parent[link]) chain.Add(link);
            return chain[chain.Count - 1] == startLink;
        }

        private void Prepare()
        {
            int count = network.LinkCount;
            if (lengths != null && lengths.Length == count) return;
            lengths = new float[count];
            cost = new float[count];
            parent = new int[count];
            closed = new bool[count];
            for (int i = 0; i < count; i++) lengths[i] = Partial(i, 0, network.PointCount(i) - 1);
        }

        private float Partial(int link, int from, int to)
        {
            float length = 0;
            for (int i = from; i < to; i++) length += Vector3.Distance(network.Point(link, i), network.Point(link, i + 1));
            return length;
        }

        private Vector3 End(int link) => network.Point(link, network.PointCount(link) - 1);

        private (int link, int index) Nearest(Vector3 position)
        {
            int bestLink = 0, bestIndex = 0;
            float best = float.PositiveInfinity;
            for (int link = 0; link < network.LinkCount; link++)
                for (int i = 0; i < network.PointCount(link); i++)
                {
                    Vector3 p = network.Point(link, i);
                    float dx = p.x - position.x, dz = p.z - position.z, d = dx * dx + dz * dz;
                    if (d < best) { best = d; bestLink = link; bestIndex = i; }
                }
            return (bestLink, bestIndex);
        }

        private void AddPoints(int link, int from, int to)
        {
            for (int i = from; i <= to; i++) raw.Add(network.Point(link, i));
        }

        private static void Simplify(List<Vector3> points, List<Vector3> result)
        {
            result.Add(points[0]);
            for (int i = 1; i < points.Count - 1; i++)
            {
                Vector3 last = result[result.Count - 1], here = points[i], after = points[i + 1];
                Vector3 a = here - last, b = after - here;
                a.y = b.y = 0;
                if (a.sqrMagnitude < .01f) continue;
                if (b.sqrMagnitude > .01f && Vector3.Angle(a, b) < StraightDegrees) continue;
                result.Add(here);
            }
            result.Add(points[points.Count - 1]);
        }
    }
}
