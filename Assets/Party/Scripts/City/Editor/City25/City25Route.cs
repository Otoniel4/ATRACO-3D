using System.IO;
using Alarma.City.Playtest.Editor;
using Alarma.Core.Editor;
using Alarma.Traffic;
using Alarma.UI.Map;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    // Guía del mapa (GPS): el mapa grande marca el destino con doble clic, RoadRoutePlanner calcula el recorrido por los
    // carriles del tráfico y RouteGuide lo actualiza desde donde está el jugador; el minimapa y el mapa lo dibujan.
    internal static class City25Route
    {
        public static void Place(string folder, ReviewPlayerRig.Parts rig)
        {
            string path = folder + "/Data/RoadNetwork.asset";
            var network = AssetDatabase.LoadAssetAtPath<RoadNetwork>(path)
                ?? throw new FileNotFoundException("Falta la red de calles para la guía del mapa (City25Traffic).", path);
            var route = EventAssets.Route(); // el mapa y el minimapa ya lo usan (ReviewPlayerRig.CreateInterface)
            var guide = new GameObject("Guía del mapa (GPS)");
            guide.transform.SetParent(rig.Hud.transform, false);
            var planner = guide.AddComponent<RoadRoutePlanner>();
            planner.Configure(network);
            guide.AddComponent<RouteGuide>().Configure(route, planner, rig.Player.transform);
        }
    }
}
