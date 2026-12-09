using System.Collections.Generic;
using System.Linq;
using Alarma.City.Playtest;
using Alarma.City.Playtest.Editor;
using Alarma.UI.MainMenu;
using Alarma.UI.Map;
using UnityEngine;
using Alarma.Core.Editor;

namespace Alarma.City.Editor
{
    // Menú de inicio de la ciudad: la pantalla y los planos del fondo. Los planos se eligen entre los lugares del mapa cerca
    // de la guarida, porque la ciudad solo carga los sectores a la redonda del jugador (que espera en la guarida).
    internal static class City25MainMenu
    {
        private const float Reach = 320f; // menor que el radio de sectores activos (420 m)
        private const int Places = 4;

        public static int Place(ReviewInterface ui, ReviewPlayerRig.Parts rig, CityMapDefinition map, GameObject hideout)
        {
            var shots = Shots(map, hideout.transform);
            var screen = new GameObject("Menú de inicio").AddComponent<MainMenuScreen>();
            screen.UseDifficulty(EventAssets.Difficulty());
            var flyover = rig.Camera.gameObject.AddComponent<MenuFlyover>();
            flyover.Configure(shots, rig.Camera);
            ui.ConfigureMenu(screen, flyover, rig.Camera, new[] { rig.Hud });
            Debug.Log($"Alarma: menú de inicio con {shots.Length} planos de fondo (alturas {string.Join(", ", shots.Select(s => s.Height.ToString("0")))} m).");
            return shots.Length;
        }

        private static FlyoverShot[] Shots(CityMapDefinition map, Transform hideout)
        {
            Vector3 home = hideout.position;
            var shots = new List<FlyoverShot>
            {
                // Vista amplia del barrio para abrir.
                new FlyoverShot { Center = home, Radius = 110f, Height = 55f, StartAngle = 200f, Sweep = 35f },
            };
            var nearby = map.Places
                .Where(p => p.Category != "escondite" && p.Category != "reducidor")
                .Select(p => (place: p, distance: Vector3.Distance(Flat(p.Position), Flat(home))))
                .Where(p => p.distance > 40f && p.distance < Reach)
                .OrderBy(p => p.distance).Take(Places).ToArray();
            Physics.SyncTransforms();
            foreach (var (place, _) in nearby)
                if (TryClear(place.Position, out var shot)) shots.Add(shot);
            // Cierra frente a la puerta de la guarida, a la altura de la calle.
            Vector3 front = hideout.forward;
            float facing = Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg;
            shots.Add(new FlyoverShot { Center = home, Radius = 24f, Height = 7f, StartAngle = facing - 20f, Sweep = 40f });
            return shots.ToArray();
        }

        // Busca un giro sin paredes ni techos entre la cámara y el local: prueba ángulos y, si no hay, más altura.
        private static bool TryClear(Vector3 center, out FlyoverShot shot)
        {
            foreach (float height in new[] { 16f, 26f, 38f })
                for (int step = 0; step < 12; step++)
                {
                    shot = new FlyoverShot { Center = center, Radius = 36f, Height = height, StartAngle = step * 30f, Sweep = 28f };
                    if (Clear(shot)) return true;
                }
            shot = default;
            return false;
        }

        private static bool Clear(FlyoverShot shot)
        {
            Vector3 target = shot.Center + Vector3.up * FlyoverShot.LookHeight;
            for (int i = 0; i <= 4; i++)
            {
                Vector3 eye = shot.Pose(i / 4f).position;
                if (Physics.CheckSphere(eye, 2f, ~0, QueryTriggerInteraction.Ignore)) return false;
                // Hasta 6 m antes del local: su propia fachada no cuenta como estorbo.
                Vector3 toward = target - eye;
                if (Physics.SphereCast(eye, .6f, toward.normalized, out _, Mathf.Max(0f, toward.magnitude - 6f), ~0, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }

        private static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);
    }
}
