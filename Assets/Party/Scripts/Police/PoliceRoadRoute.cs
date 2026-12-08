using System;
using System.Collections.Generic;
using Alarma.Traffic;
using UnityEngine;

namespace Alarma.Police
{
    internal sealed class PoliceRoadRoute
    {
        public readonly int[] Links;
        public readonly int Start, Stop;
        public readonly float Seconds;

        private PoliceRoadRoute(int[] links, int start, int stop, float seconds)
        {
            Links = links;
            Start = start;
            Stop = stop;
            Seconds = seconds;
        }

        // Ruta de una patrulla que ya circula: sale desde el punto «point» del carril «link» en que va.
        public static PoliceRoadRoute FromLane(RoadNetwork roads, int link, int point, Vector3 incident)
            => Find(roads, roads.Point(link, point), incident, null, link, point);

        // Ruta de una patrulla nueva: aparece en el carril libre más cercano a «station» y va al lugar.
        public static PoliceRoadRoute Find(RoadNetwork roads, Vector3 station, Vector3 incident, Func<Vector3, Quaternion, bool> canSpawn)
            => Find(roads, station, incident, canSpawn, -1, -1);

        private static PoliceRoadRoute Find(RoadNetwork roads, Vector3 station, Vector3 incident, Func<Vector3, Quaternion, bool> canSpawn,
            int fixedLink, int fixedPoint)
        {
            station.y = incident.y = RoadNetwork.Height;
            int count = roads.LinkCount;
            var arrivals = new List<(int link, int point, float proximity)>();
            int startLink = -1, startPoint = -1;
            float bestStart = 62f * 62f;
            var length = new float[count];
            for (int link = 0; link < count; link++)
            {
                int last = roads.PointCount(link) - 1;
                Vector3 first = roads.Point(link, 0), end = roads.Point(link, last);
                int arrival = -1;
                float nearest = 125f;
                for (int point = 1; point <= last; point++)
                {
                    Vector3 node = roads.Point(link, point);
                    length[link] += Vector3.Distance(roads.Point(link, point - 1), node);
                    if (point >= last || (node - first).sqrMagnitude < 36f || (node - end).sqrMagnitude < 81f) continue;
                    Vector3 forward = (roads.Point(link, point + 1) - node).normalized;
                    if (forward.sqrMagnitude < .5f) continue;
                    float spawnDistance = (node - station).sqrMagnitude;
                    if (fixedLink < 0 && spawnDistance < bestStart && canSpawn(node, Quaternion.LookRotation(forward)))
                    {
                        startLink = link; startPoint = point; bestStart = spawnDistance;
                    }
                    Vector3 difference = incident - node;
                    float proximity = difference.magnitude;
                    // Favorece quedar con la salida del acompañante del lado del incidente.
                    if (Vector3.Dot(Vector3.Cross(Vector3.up, forward), difference) < 0f) proximity += 8f;
                    if (proximity < nearest) { nearest = proximity; arrival = point; }
                }
                if (arrival >= 0) arrivals.Add((link, arrival, nearest));
            }
            if (fixedLink >= 0) { startLink = fixedLink; startPoint = fixedPoint; }
            if (startLink < 0 || arrivals.Count == 0) return null;

            var cost = new float[count];
            var previous = new int[count];
            Array.Fill(cost, float.PositiveInfinity);
            Array.Fill(previous, -1);
            cost[startLink] = 0f;
            var open = new SortedSet<(float time, int link)> { (0f, startLink) };
            while (open.Count > 0)
            {
                var item = open.Min;
                open.Remove(item);
                if (item.time > cost[item.link]) continue;
                float distance = item.link == startLink ? FromPoint(roads, startLink, startPoint) : length[item.link];
                float time = item.time + distance / Mathf.Max(3f, roads.Speed(item.link)) + 1.2f;
                for (int i = 0; i < roads.NextCount(item.link); i++)
                {
                    int next = roads.Next(item.link, i);
                    if (time >= cost[next]) continue;
                    cost[next] = time;
                    previous[next] = item.link;
                    open.Add((time, next));
                }
            }

            int finish = -1, stop = -1;
            float score = float.PositiveInfinity, drive = 0f;
            foreach (var option in arrivals)
            {
                if (float.IsPositiveInfinity(cost[option.link]) || option.link == startLink && option.point <= startPoint + 1) continue;
                float along = option.link == startLink ? FromPoint(roads, startLink, startPoint) : length[option.link];
                along -= FromPoint(roads, option.link, option.point);
                float eta = cost[option.link] + along / Mathf.Max(3f, roads.Speed(option.link));
                float value = eta + option.proximity * .65f;
                if (value >= score) continue;
                finish = option.link; stop = option.point; drive = eta; score = value;
            }
            if (finish < 0) return null;
            var route = new List<int>();
            for (int link = finish; link >= 0; link = previous[link]) route.Add(link);
            route.Reverse();
            return new PoliceRoadRoute(route.ToArray(), startPoint, stop, drive);
        }

        private static float FromPoint(RoadNetwork roads, int link, int start)
        {
            float length = 0f;
            for (int i = start; i < roads.PointCount(link) - 1; i++)
                length += Vector3.Distance(roads.Point(link, i), roads.Point(link, i + 1));
            return length;
        }
    }
}
