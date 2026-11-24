using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Alarma.AI.CityLife;

namespace Alarma.City.Playtest.Editor
{
    // Revisión con capturas (etapa 0): entra a Play, lleva al jugador frente a cada tipo de local, espera a que lleguen
    // clientes y guarda imágenes de la caja, la vista general y la fachada, más los avisos y errores de la Console.
    // Sirve para ver el juego real sin depender de capturas a mano. Se lanza con Alarma > Capturar revisión o dejando
    // un archivo de pedido en Library/Alarma/capture.request (así se puede pedir desde fuera del editor).
    // Es una herramienta del editor: busca objetos en la escena porque no forma parte del juego.
    [InitializeOnLoad]
    public static class ReviewCapture
    {
        private const string Request = "Library/Alarma/capture.request";
        private const string Output = "Assets/Party/docs/Capturas/Revision~";
        private const string PhaseKey = "Alarma.ReviewCapture.Phase", FolderKey = "Alarma.ReviewCapture.Folder", OptionsKey = "Alarma.ReviewCapture.Options";
        private const int Idle = 0, Entering = 1, Running = 2;
        private const int Width = 1280, Height = 720;
        private static double nextPoll;
        private static Run run;

        static ReviewCapture() { EditorApplication.update += Tick; }

        [MenuItem("Alarma/Capturar revisión", false, 20)]
        private static void Menu() => Begin("");

        [MenuItem("Alarma/Capturar revisión", true)]
        private static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        private static void Begin(string options)
        {
            string folder = Output + "/" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            Directory.CreateDirectory(folder);
            SessionState.SetString(FolderKey, folder);
            SessionState.SetString(OptionsKey, options ?? "");
            SessionState.SetInt(PhaseKey, Entering);
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            int phase = SessionState.GetInt(PhaseKey, Idle);
            if (phase == Idle)
            {
                if (EditorApplication.timeSinceStartup < nextPoll) return;
                nextPoll = EditorApplication.timeSinceStartup + 1.0;
                if (!File.Exists(Request) || !CanRun()) return;
                // Primero compila lo que haya cambiado: si Unity recompila ya dentro de Play, el juego pierde su estado
                // y la revisión se llena de errores falsos. El pedido queda en espera hasta que termine.
                AssetDatabase.Refresh();
                if (EditorApplication.isCompiling) return;
                string options = File.ReadAllText(Request);
                File.Delete(Request);
                Begin(options);
                return;
            }
            if (phase == Entering)
            {
                if (EditorApplication.isPlaying) SessionState.SetInt(PhaseKey, Running);
                // Si no llegó a entrar (errores de compilación, por ejemplo), no queda esperando para siempre.
                else if (!EditorApplication.isPlayingOrWillChangePlaymode) SessionState.SetInt(PhaseKey, Idle);
                return;
            }
            if (!EditorApplication.isPlaying) { Close("Se salió de Play antes de terminar."); return; }
            if (run == null) run = new Run(SessionState.GetString(FolderKey, Output), SessionState.GetString(OptionsKey, ""));
            if (!run.Step()) return;
            Close(null);
            EditorApplication.ExitPlaymode();
        }

        private static void Close(string problem)
        {
            if (run != null) run.Finish(problem);
            else if (problem != null) File.WriteAllText(Path.Combine(SessionState.GetString(FolderKey, Output), "LISTO.txt"), problem);
            run = null;
            SessionState.SetInt(PhaseKey, Idle);
        }

        // Una pasada de revisión: lista de pasos con su espera, ejecutados de a uno desde el bucle del editor.
        private sealed class Run
        {
            private readonly string folder;
            // Cada paso se ejecuta cuando pasa su espera o, si trae condición, apenas se cumple (lo que ocurra primero).
            private readonly List<(float wait, Func<bool> ready, Action act)> steps = new List<(float, Func<bool>, Action)>();
            private readonly Dictionary<string, int> messages = new Dictionary<string, int>();
            private readonly List<string> order = new List<string>(), taken = new List<string>();
            private readonly float warm = 90f, pace = 1.2f;
            private readonly int frames = 10;
            private readonly string[] wanted = Array.Empty<string>();
            // "" recorre los locales; "agarres" corre el banco de agarres (con locales= se filtran los objetos por nombre).
            private readonly string mode = "";
            private int index;
            private float readyAt;
            private int shot;

            public Run(string output, string options)
            {
                folder = output;
                foreach (string line in options.Split(new[] { '\n', '\r', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] pair = line.Split('=');
                    if (pair.Length != 2) continue;
                    string key = pair[0].Trim().ToLowerInvariant(), value = pair[1].Trim();
                    if (key == "locales") wanted = value.Split(',').Select(v => v.Trim().ToLowerInvariant()).Where(v => v.Length > 0).ToArray();
                    else if (key == "espera" && float.TryParse(value, out float seconds)) warm = Mathf.Clamp(seconds, 0f, 300f);
                    else if (key == "cuadros" && int.TryParse(value, out int count)) frames = Mathf.Clamp(count, 1, 40);
                    else if (key == "ritmo" && float.TryParse(value, out float gap)) pace = Mathf.Clamp(gap, .2f, 20f);
                    else if (key == "modo") mode = value.ToLowerInvariant();
                }
                Application.logMessageReceived += Log;
                // Además de contar los avisos, se fotografía a quien quedó bloqueado en el momento del aviso.
                previous = Debug.unityLogger.logHandler;
                Debug.unityLogger.logHandler = new Tap(previous, Blocked);
                Plan();
                readyAt = Time.realtimeSinceStartup + steps[0].wait;
            }

            private void Plan()
            {
                var player = UnityEngine.Object.FindFirstObjectByType<ReviewPlayerMotor>();
                if (mode == "agarres") { PlanGrips(player); return; }
                steps.Add((3f, null, () => Shot("inicio_jugador", null, default, default)));
                // Un local de cada tipo de negocio (el primero que aparece); con filtro, todos los que coincidan.
                var all = UnityEngine.Object.FindObjectsByType<ShopActivity>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(s => s.IsConfigured && s.Tasks != null);
                var shops = (wanted.Length == 0 ? all.GroupBy(s => (UnityEngine.Object)s.Tasks.Animation).Select(g => g.First())
                    : all.Where(s => wanted.Any(w => s.Tasks.ShopId.ToLowerInvariant().Contains(w) || s.name.ToLowerInvariant().Contains(w)))).ToArray();
                if (shops.Length == 0) Note("No hay locales para revisar con ese filtro.");
                foreach (var shop in shops)
                {
                    var current = shop;
                    string id = Safe(shop.Tasks.ShopId);
                    Vector3 centre = shop.Checkout(0).scan.position;
                    Vector3 street = shop.WalkRoute.Length > 0 ? shop.WalkRoute[0].position : shop.Checkout(0).counter.position;
                    Vector3 away = Flat(street - centre);
                    // El jugador espera en la vereda: activa el sector del local sin estorbar la fila.
                    steps.Add((.5f, null, () => { if (player != null) player.Teleport(street + Vector3.up * .3f); Time.timeScale = 2f; }));
                    steps.Add((4f, null, () => Shot(id + "_fachada", null, street + away * 8f + Vector3.up * 3.5f, street + Vector3.up * 1.5f)));
                    // Espera a que una caja esté atendiendo (o al tiempo máximo) y recién ahí toma la secuencia.
                    steps.Add((warm, () => BusyLane(current) >= 0, () =>
                    {
                        Time.timeScale = 1f;
                        if (BusyLane(current) < 0) Note(current.Tasks.ShopId + ": ninguna caja atendió en " + warm + " s; se captura la caja 1 vacía.");
                    }));
                    for (int i = 0; i < frames; i++)
                    {
                        string tag = id + "_" + i.ToString("00");
                        steps.Add((i == 0 ? .3f : pace, null, () =>
                        {
                            var station = current.Checkout(Mathf.Max(0, BusyLane(current)));
                            Vector3 scan = station.scan.position;
                            Vector3 toCustomer = Flat(station.counter.position - scan);
                            Vector3 side = Vector3.Cross(Vector3.up, toCustomer);
                            Shot(tag + "_caja", null, scan + side * 2.6f + Vector3.up * .9f, scan + Vector3.up * .15f);
                            Shot(tag + "_general", null, scan + toCustomer * 4.2f + side * 1.6f + Vector3.up * 2.4f, scan + Vector3.up * .2f);
                            Hands(tag, scan);
                        }));
                    }
                }
            }

            // Primer plano de cada mano que está guiada hacia un objeto cerca de la caja: ahí se ve si el agarre
            // coincide con el objeto, si lo atraviesa o si la mano se mete en un mueble.
            private void Hands(string tag, Vector3 around)
            {
                int count = 0;
                foreach (var reach in UnityEngine.Object.FindObjectsByType<PedestrianReach>(FindObjectsSortMode.None))
                {
                    if (count >= 3 || !reach.Reaching || (reach.transform.position - around).sqrMagnitude > 12f * 12f) continue;
                    Vector3 palm = reach.PalmPosition;
                    Transform body = reach.transform;
                    Shot(tag + "_mano" + (count++), null, palm + body.right * .5f + Vector3.up * .28f - body.forward * .12f, palm, 34f);
                }
            }

            // Primera caja que está atendiendo a un cliente; -1 si ninguna.
            private static int BusyLane(ShopActivity shop)
            {
                for (int lane = 0; lane < shop.CheckoutCount; lane++)
                    if (shop.ExchangeFor(lane).CashierBusy) return lane;
                return -1;
            }

            // Banco de agarres: un cajero toma, uno por uno, cada objeto del catálogo de los negocios, puesto frente a su
            // mano derecha a la altura de un mostrador. De cada uno quedan tres primeros planos (costado, arriba y
            // frente). Usa las mismas llamadas que el juego (PedestrianReach y CommerceSupportHand), así que lo que se
            // ve es el agarre real de ese objeto, sin esperar a que un cliente lo compre.
            private const string BenchPrefix = "BancoAgarre_";

            private void PlanGrips(ReviewPlayerMotor player)
            {
                var shops = UnityEngine.Object.FindObjectsByType<ShopActivity>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(s => s.IsConfigured && s.Tasks != null).ToArray();
                var products = shops.Where(s => s.Tasks.Products != null).SelectMany(s => s.Tasks.Products)
                    .Where(d => d != null && d.Model != null).GroupBy(d => d.Id).Select(g => g.First())
                    .Where(d => wanted.Length == 0 || wanted.Any(w => d.Id.ToLowerInvariant().Contains(w))).OrderBy(d => d.Id).ToArray();
                // El local con más cajas: se usa la última, la menos concurrida.
                var host = shops.OrderByDescending(s => s.CheckoutCount).FirstOrDefault();
                if (host == null || products.Length == 0) { Note("No hay local u objetos para el banco de agarres."); steps.Add((.1f, null, () => { })); return; }
                Vector3 street = host.WalkRoute.Length > 0 ? host.WalkRoute[0].position : host.Checkout(0).counter.position;
                steps.Add((.5f, null, () => { if (player != null) player.Teleport(street + Vector3.up * .3f); }));
                PedestrianReach hand = null;
                GameObject item = null, mark = null;
                // El local se activa cuando el jugador llega; el cajero registra su brazo recién entonces.
                Func<bool> found = () =>
                {
                    for (int lane = host.CheckoutCount - 1; lane >= 0 && hand == null; lane--)
                        if (host.gameObject.activeInHierarchy) hand = host.ExchangeFor(lane).CashierHand;
                    // El cajero puede activarse después que el local: hasta entonces su brazo no responde.
                    if (hand != null && !hand.isActiveAndEnabled) hand = null;
                    return hand != null;
                };
                steps.Add((40f, found, () =>
                {
                    if (!found()) Note("El cajero del banco de agarres no tiene brazo configurado (" + host.Tasks.ShopId + ").");
                }));
                steps.Add((2f, null, () => { }));
                foreach (var product in products)
                {
                    var data = product;
                    steps.Add((.4f, null, () =>
                    {
                        if (hand == null) return;
                        Transform body = hand.transform;
                        // Mismo criterio que el juego: el lado del agarre queda hacia la mano derecha.
                        Quaternion facing = body.rotation * Quaternion.AngleAxis(data.RightGrip.x < data.Support.x - .001f ? 180f : 0f, Vector3.up);
                        Vector3 grip = body.position + body.forward * .42f + body.right * .17f + Vector3.up * 1.12f;
                        // Nada del objeto anterior debe quedar en la toma.
                        int stale = 0;
                        foreach (var old in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                            if (old != null && old.parent == null && old.name.StartsWith(BenchPrefix, StringComparison.Ordinal)) { UnityEngine.Object.DestroyImmediate(old.gameObject); stale++; }
                        if (stale > 0) Note("Quedaban " + stale + " objetos del banco antes de " + data.Id + ".");
                        item = UnityEngine.Object.Instantiate(data.Model);
                        item.name = BenchPrefix + data.Id;
                        Quaternion basis = item.transform.localRotation;
                        item.transform.SetPositionAndRotation(grip - facing * data.RightGrip, facing * basis);
                        mark = new GameObject(BenchPrefix + "marca");
                        mark.transform.position = grip;
                        float[] angles = data.Hand != null ? data.Hand.Angles : null;
                        Vector3 fingers = facing * data.Fingers;
                        if (Vector3.Dot(fingers, body.forward) < 0f) fingers = -fingers;
                        Vector3 leftFingers = facing * data.LeftFingers;
                        if (Vector3.Dot(leftFingers, body.forward) < 0f) leftFingers = -leftFingers;
                        var support = data.TwoHands ? (hand.GetComponent<CommerceSupportHand>() ?? hand.gameObject.AddComponent<CommerceSupportHand>()) : null;
                        // Estas llamadas vencen en décimas de segundo: un ayudante las repite en cada cuadro del juego.
                        var driver = hand.GetComponent<ReviewFrameDriver>() ?? hand.gameObject.AddComponent<ReviewFrameDriver>();
                        driver.Each = () =>
                        {
                            hand.SetObjectPose(fingers, facing * data.PalmNormal, data.FingerCurl, angles, data.Id);
                            hand.ReachObject(mark.transform, true);
                            if (support != null) support.Follow(grip + facing * (data.LeftGrip - data.RightGrip), leftFingers, facing * data.LeftNormal, data.FingerCurl, angles);
                        };
                    }));
                    steps.Add((1.6f, null, () =>
                    {
                        if (hand == null) return;
                        Vector3 palm = hand.PalmPosition;
                        Transform body = hand.transform;
                        string tag = "agarre_" + Safe(data.Id) + (data.TwoHands ? "_2manos" : "");
                        // Tres vistas desde el lado libre (el cuerpo no tapa): de frente, en diagonal desde arriba y desde abajo.
                        Shot(tag + "_frente", null, palm + body.forward * .55f + Vector3.up * .1f, palm, 30f);
                        Shot(tag + "_diagonal", null, palm + body.forward * .38f + body.right * .34f + Vector3.up * .3f, palm, 30f);
                        Shot(tag + "_abajo", null, palm + body.forward * .4f - body.right * .2f - Vector3.up * .22f, palm, 30f);
                        Note(data.Id + ": palma a " + Vector3.Distance(palm, mark.transform.position).ToString("F3") + " m del agarre, brazo corto por "
                            + hand.Shortfall.ToString("F3") + " m, pose " + (data.Hand != null ? data.Hand.Id : "sin pose") + (data.TwoHands ? ", dos manos" : ""));
                        var driver = hand.GetComponent<ReviewFrameDriver>();
                        if (driver != null) driver.Each = null;
                        UnityEngine.Object.DestroyImmediate(item);
                        UnityEngine.Object.DestroyImmediate(mark);
                        item = null; mark = null;
                    }));
                }
            }

            // Devuelve true cuando terminó todos los pasos.
            public bool Step()
            {
                if (index >= steps.Count) return true;
                if (Time.realtimeSinceStartup < readyAt && (steps[index].ready == null || !steps[index].ready())) return false;
                try { steps[index].act(); }
                catch (Exception error) { Note("Paso " + index + " falló: " + error.Message); }
                index++;
                if (index < steps.Count) readyAt = Time.realtimeSinceStartup + steps[index].wait;
                File.WriteAllText(Path.Combine(folder, "progreso.txt"), index + " de " + steps.Count);
                return index >= steps.Count;
            }

            public void Finish(string problem)
            {
                Application.logMessageReceived -= Log;
                if (previous != null) Debug.unityLogger.logHandler = previous;
                Time.timeScale = 1f;
                var text = new StringBuilder();
                text.AppendLine(problem ?? "Revisión completa.");
                text.AppendLine("Capturas: " + taken.Count);
                text.AppendLine("Avisos y errores distintos: " + order.Count);
                foreach (string message in order) text.AppendLine("[" + messages[message] + " veces] " + message);
                File.WriteAllText(Path.Combine(folder, "consola.txt"), text.ToString());
                File.WriteAllText(Path.Combine(folder, "LISTO.txt"), (problem ?? "ok") + "\n" + string.Join("\n", taken));
                Debug.Log("Alarma: revisión guardada en " + folder + " (" + taken.Count + " capturas, " + order.Count + " avisos distintos).");
            }

            private void Log(string condition, string stack, LogType type)
            {
                if (type == LogType.Log) return;
                string first = stack != null ? stack.Split('\n').FirstOrDefault(l => l.Trim().Length > 0) : null;
                Count(type + ": " + condition + (first != null ? "  @ " + first.Trim() : ""));
            }

            private void Note(string message) => Count("Revisión: " + message);

            private ILogHandler previous;
            private int blocked;

            // Un aviso de contacto bloqueado trae a la persona como contexto: se la retrata de costado con lo que intentaba tomar.
            private void Blocked(UnityEngine.Object context, string message)
            {
                var person = context as Component;
                if (person == null || !message.Contains("Contacto bloqueado") || blocked >= 12) return;
                Transform body = person.transform;
                string what = message.Contains(": ") ? Safe(message.Substring(message.IndexOf(": ", StringComparison.Ordinal) + 2).Split(',')[0]) : "aviso";
                Vector3 focus = body.position + Vector3.up * 1f + body.forward * .35f;
                Shot("bloqueo_" + (blocked++).ToString("00") + "_" + what + "_costado", null, focus + body.right * 2.4f + Vector3.up * .4f, focus);
                Shot("bloqueo_" + (blocked - 1).ToString("00") + "_" + what + "_arriba", null, focus - body.forward * 1.2f + Vector3.up * 2.6f, focus);
            }

            private void Count(string message)
            {
                if (messages.TryGetValue(message, out int seen)) { messages[message] = seen + 1; return; }
                messages[message] = 1;
                order.Add(message);
            }

            // Dibuja una vista en un archivo PNG. Sin posición usa la cámara del jugador tal como está.
            private void Shot(string name, Camera source, Vector3 position, Vector3 target, float view = 55f)
            {
                var main = source != null ? source : Camera.main;
                var holder = new GameObject("Cámara de revisión");
                var camera = holder.AddComponent<Camera>();
                RenderTexture texture = null;
                Texture2D image = null;
                try
                {
                    if (main != null) camera.CopyFrom(main);
                    if (position == default && target == default)
                    {
                        if (main == null) { Note("No hay cámara principal para " + name + "."); return; }
                        camera.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
                    }
                    else
                    {
                        camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
                        camera.fieldOfView = view;
                    }
                    camera.nearClipPlane = .05f;
                    texture = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
                    camera.targetTexture = texture;
                    camera.Render();
                    var previous = RenderTexture.active;
                    RenderTexture.active = texture;
                    image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                    image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    image.Apply();
                    RenderTexture.active = previous;
                    string file = (shot++).ToString("000") + "_" + name + ".png";
                    File.WriteAllBytes(Path.Combine(folder, file), image.EncodeToPNG());
                    taken.Add(file);
                }
                finally
                {
                    camera.targetTexture = null;
                    if (texture != null) RenderTexture.ReleaseTemporary(texture);
                    if (image != null) UnityEngine.Object.DestroyImmediate(image);
                    UnityEngine.Object.DestroyImmediate(holder);
                }
            }

            // Intercepta los avisos para conocer el objeto que los emite (el canal normal de la Console no lo entrega).
            private sealed class Tap : ILogHandler
            {
                private readonly ILogHandler inner;
                private readonly Action<UnityEngine.Object, string> seen;

                public Tap(ILogHandler handler, Action<UnityEngine.Object, string> onWarning) { inner = handler; seen = onWarning; }

                public void LogFormat(LogType type, UnityEngine.Object context, string format, params object[] args)
                {
                    if (type == LogType.Warning && context != null)
                    {
                        try { seen(context, args != null && args.Length > 0 ? string.Format(format, args) : format); }
                        catch (Exception) { /* una captura fallida no debe cortar el aviso original */ }
                    }
                    inner.LogFormat(type, context, format, args);
                }

                public void LogException(Exception exception, UnityEngine.Object context) => inner.LogException(exception, context);
            }

            private static Vector3 Flat(Vector3 direction)
            {
                direction.y = 0f;
                return direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
            }

            private static string Safe(string name)
            {
                var text = new StringBuilder();
                foreach (char letter in name) text.Append(char.IsLetterOrDigit(letter) ? letter : '_');
                return text.ToString();
            }
        }
    }
}
