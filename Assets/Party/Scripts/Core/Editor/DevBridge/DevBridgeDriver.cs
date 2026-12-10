using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Alarma.DevBridge.Editor
{
    // Guion de prueba en Play: teclas y ratón simulados, esperas, capturas e invocaciones por reflexión.
    // Cada línea es un paso; "wait:s" detiene el guion esos segundos mientras las teclas siguen sostenidas.
    public static class DevBridgeDriver
    {
        private static readonly Queue<string> script = new Queue<string>();
        private static readonly Dictionary<Key, double> held = new Dictionary<Key, double>();
        private static readonly Dictionary<int, double> buttons = new Dictionary<int, double>();
        private static Vector2 look;
        private static double lookUntil, resumeAt;
        private static Action<string> write;
        private static bool driving;
        // "drag": arrastre con el botón izquierdo entre dos puntos de la vista Game (0–1, y desde arriba).
        private static Vector2 dragFrom, dragTo;
        private static double dragStart, dragEnd;

        public static void Init(Action<string> log)
        {
            write = log;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        public static bool Handles(string line) =>
            new[] { "key:", "click:", "look:", "wait:", "shot:", "invoke:", "get:", "scale:", "input:", "find:", "all:", "view:", "face:", "drag:", "pointer", "uidrag:", "drive:", "aim:", "targets:", "tp:", "ray:", "meet:", "button:", "near:", "set:", "report", "place:", "stretch:", "sinfoco:" }.Any(line.StartsWith);

        public static void Enqueue(string line) => script.Enqueue(line);

        private static double Now => EditorApplication.timeSinceStartup;

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) { held.Clear(); buttons.Clear(); script.Clear(); driving = false; return; }
            // Solo se reemplaza el teclado real cuando el guion lo pidió con "input:on".
            if (driving) Feed();
            // Con «sinfoco:on» el juego sigue avanzando aunque Unity esté detrás de otra ventana.
            if (savedBackground.HasValue) EditorApplication.QueuePlayerLoopUpdate();
            while (script.Count > 0 && Now >= resumeAt)
            {
                string line = script.Dequeue();
                try { Step(line); }
                catch (Exception error) { write("fallo " + line + ": " + (error.InnerException ?? error).Message); }
            }
        }

        // Envía al Input System el estado actual de teclado y ratón en cada cuadro del editor.
        private static void Feed()
        {
            foreach (var key in held.Where(p => Now >= p.Value).Select(p => p.Key).ToList()) held.Remove(key);
            foreach (var b in buttons.Where(p => Now >= p.Value).Select(p => p.Key).ToList()) buttons.Remove(b);
            if (Keyboard.current != null) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(held.Keys.ToArray()));
            if (Mouse.current != null)
            {
                var size = UnityEditor.Handles.GetMainGameViewSize();
                Vector2 position = new Vector2(size.x / 2f, size.y / 2f);
                if (Now < dragEnd + .2)
                {
                    float k = Mathf.Clamp01((float)((Now - dragStart - .15) / (dragEnd - dragStart - .3)));
                    Vector2 at = Vector2.Lerp(dragFrom, dragTo, k);
                    position = new Vector2(at.x * size.x, (1f - at.y) * size.y);
                }
                var state = new MouseState { delta = Now < lookUntil ? look : Vector2.zero, position = position };
                foreach (int b in buttons.Keys) state = state.WithButton((MouseButton)b);
                InputState.Change(Mouse.current, state); // directo: en el editor la cola descarta eventos de puntero
            }
        }

        private static InputSettings.BackgroundBehavior? savedBackground;
        private static InputSettings.EditorInputBehaviorInPlayMode? savedEditor;

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static void Step(string line)
        {
            string[] part = line.Split(new[] { ':' }, 3);
            string verb = part[0], a = part.Length > 1 ? part[1] : "", b = part.Length > 2 ? part[2] : "";
            switch (verb)
            {
                case "wait": resumeAt = Now + F(a); break;
                case "key":
                    double until = Now + (b.Length > 0 ? F(b) : .12);
                    foreach (string name in a.Split(',')) held[(Key)Enum.Parse(typeof(Key), name.Trim(), true)] = until;
                    break;
                case "click": buttons[a == "right" ? (int)MouseButton.Right : (int)MouseButton.Left] = Now + (b.Length > 0 ? F(b) : .12); break;
                case "button":
                {
                    // "button:texto": pulsa el botón de la fila (o el propio botón) cuyo texto visible es ése.
                    var label = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                        .FirstOrDefault(t => t.text.Trim() == a) ?? throw new InvalidOperationException("sin texto «" + a + "» en pantalla");
                    UnityEngine.UI.Button found = label.GetComponentInParent<UnityEngine.UI.Button>();
                    // En la misma fila: el botón más cercano en altura al texto.
                    for (var row = label.transform.parent; found == null && row != null; row = row.parent)
                        found = row.GetComponentsInChildren<UnityEngine.UI.Button>()
                            .OrderBy(x => Mathf.Abs(x.transform.position.y - label.transform.position.y)).FirstOrDefault();
                    if (found == null) throw new InvalidOperationException("sin botón junto a «" + a + "»");
                    found.onClick.Invoke();
                    write("botón " + found.name + " junto a «" + a + "»");
                    break;
                }
                case "look":
                    var xy = a.Split(',');
                    look = new Vector2(F(xy[0]), F(xy[1]));
                    lookUntil = Now + (b.Length > 0 ? F(b) : .5);
                    break;
                case "scale": Time.timeScale = F(a); break;
                case "drive":
                {
                    // "drive:x,z": el jugador aparece junto al auto robable más cercano a ese punto y se sube (E).
                    var motor = (Component)Pick("ReviewPlayerMotor");
                    var car = (Component)Pick("DrivableCar@" + a);
                    var stand = (Vector3)car.GetType().GetProperty("StandPoint").GetValue(car);
                    motor.GetType().GetMethod("Stand").Invoke(motor, new object[] { stand, Quaternion.LookRotation(Vector3.ProjectOnPlane(car.transform.position - stand, Vector3.up)) });
                    var jack = motor.GetComponent(FindType("ReviewCarjack"));
                    jack.GetType().GetMethod("Enter").Invoke(jack, new object[] { car });
                    write("drive " + car.name + " " + car.transform.position.ToString("F0"));
                    break;
                }
                case "tp":
                {
                    // "tp:x,y,z:rumbo": el jugador aparece de pie ahí, mirando a ese rumbo (la cámara también).
                    var motor = (Component)Pick("ReviewPlayerMotor");
                    var xyz = a.Split(',');
                    var spot = new Vector3(F(xyz[0]), F(xyz[1]), F(xyz[2]));
                    float heading = b.Length > 0 ? F(b) : 0f;
                    motor.GetType().GetMethod("Stand").Invoke(motor, new object[] { spot, Quaternion.Euler(0f, heading, 0f) });
                    var cam = (Component)Pick("ReviewCamera");
                    cam.GetType().GetMethod("ResetView").Invoke(cam, new object[] { heading });
                    write("tp " + spot + " rumbo " + heading);
                    break;
                }
                case "near":
                {
                    // "near:Tipo~texto:metros": el jugador aparece a esos metros delante de la instancia más cercana de Tipo
                    // cuyo nombre contiene «texto» (opcional), mirándola (para probar golpes y diálogos de cerca).
                    string[] who = a.Split('~');
                    var motor = (Component)Pick("ReviewPlayerMotor");
                    var other = UnityEngine.Object.FindObjectsByType(FindType(who[0]), FindObjectsInactive.Exclude, FindObjectsSortMode.None).OfType<Component>()
                        .Where(c => who.Length < 2 || c.name.Contains(who[1]))
                        .OrderBy(c => (c.transform.position - motor.transform.position).sqrMagnitude).First();
                    var spot = other.transform.position + other.transform.forward * F(b) + Vector3.up * .2f;
                    float heading = Quaternion.LookRotation(-other.transform.forward).eulerAngles.y;
                    motor.GetType().GetMethod("Stand").Invoke(motor, new object[] { spot, Quaternion.Euler(0f, heading, 0f) });
                    var cam = (Component)Pick("ReviewCamera");
                    cam.GetType().GetMethod("ResetView").Invoke(cam, new object[] { heading });
                    write("near " + other.name + " " + other.transform.position.ToString("F1") + " -> " + spot.ToString("F1"));
                    break;
                }
                case "place":
                {
                    // "place:Tipo@x,z|Otro@x,z|metros": pone al primero esos metros delante del segundo (con NavMeshAgent, Warp).
                    var spec3 = (b.Length > 0 ? a + ":" + b : a).Split('|');
                    var who = (Component)Pick(spec3[0]);
                    var anchor3 = (Component)Pick(spec3[1]);
                    Vector3 spot = anchor3.transform.position + anchor3.transform.forward * F(spec3[2]);
                    var agent = who.GetComponentInParent<UnityEngine.AI.NavMeshAgent>();
                    if (agent != null && agent.isOnNavMesh) agent.Warp(spot); else who.transform.position = spot;
                    write("place " + who.name + " -> " + spot.ToString("F1"));
                    break;
                }
                case "report":
                {
                    // "report": un testigo denuncia al jugador donde está (como la llamada de un civil): trae a la policía.
                    var motor = (Component)Pick("ReviewPlayerMotor");
                    var channel = Resources.FindObjectsOfTypeAll(FindType("CrimeReportChannel")).First();
                    var raise = channel.GetType().GetMethod("Raise");
                    raise.Invoke(channel, new object[] { motor.transform.position, null, raise.GetParameters()[2].DefaultValue });
                    write("denuncia en " + motor.transform.position.ToString("F0"));
                    break;
                }
                case "meet":
                {
                    // "meet:metros": el jugador aparece a pie en el carril, esos metros delante del auto del tráfico con
                    // conductor más cercano, mirándolo (para probar el robo con conductor).
                    var motor = (Component)Pick("ReviewPlayerMotor");
                    var trafficType = FindType("TrafficCar");
                    var car = UnityEngine.Object.FindObjectsByType(trafficType, FindObjectsInactive.Exclude, FindObjectsSortMode.None).OfType<Behaviour>()
                        .Where(c => c.enabled && c.GetComponent(FindType("PolicePatrolCrew")) == null)
                        .OrderBy(c => (c.transform.position - motor.transform.position).sqrMagnitude).First();
                    var spot = car.transform.position + car.transform.forward * F(a) + Vector3.up * .2f;
                    float heading = Quaternion.LookRotation(-car.transform.forward).eulerAngles.y;
                    motor.GetType().GetMethod("Stand").Invoke(motor, new object[] { spot, Quaternion.Euler(0f, heading, 0f) });
                    var cam = (Component)Pick("ReviewCamera");
                    cam.GetType().GetMethod("ResetView").Invoke(cam, new object[] { heading });
                    write("meet " + car.name + " " + car.transform.position.ToString("F1") + " -> " + spot.ToString("F1"));
                    break;
                }
                case "ray":
                {
                    // "ray:x,y,z:x,y,z": todo lo que cruza la línea entre los dos puntos (nombre, capa, altura máxima).
                    var p0 = a.Split(','); var p1 = b.Split(',');
                    Vector3 o = new Vector3(F(p0[0]), F(p0[1]), F(p0[2])), e = new Vector3(F(p1[0]), F(p1[1]), F(p1[2]));
                    foreach (var h in Physics.RaycastAll(o, (e - o).normalized, (e - o).magnitude, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
                        write("  " + h.collider.name + " capa " + h.collider.gameObject.layer + " trigger " + h.collider.isTrigger + " a " + h.distance.ToString("F2") + " m, tope " + h.collider.bounds.max.y.ToString("F2"));
                    break;
                }
                case "targets":
                {
                    // "targets:id1,id2": cuántos objetivos de la escena aceptan cada objeto (IItemTarget.Accepts) y de qué tipo.
                    var contract = FindType("IItemTarget");
                    var accepts = contract.GetMethod("Accepts");
                    var found = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                        .Where(contract.IsInstanceOfType).ToList();
                    foreach (string id in a.Split(','))
                    {
                        var hits = found.Where(t => (bool)accepts.Invoke(t, new object[] { id })).ToList();
                        write("  " + id + ": " + hits.Count + " " + string.Join(", ", hits.GroupBy(t => t.GetType().Name).Select(g => g.Key + "×" + g.Count())));
                    }
                    break;
                }
                case "aim":
                {
                    // "aim:velocidad|lado": el auto que maneja el jugador queda a 9 m del auto del tráfico más cercano
                    // (lado 0: de frente a su cola; 1: contra su costado) y sale a esa velocidad hacia él.
                    var cars = UnityEngine.Object.FindObjectsByType(FindType("DrivableCar"), FindObjectsInactive.Exclude, FindObjectsSortMode.None).OfType<Component>();
                    var mine = cars.First(c => (bool)c.GetType().GetProperty("Driven").GetValue(c));
                    var shoveType = FindType("CarShove");
                    var other = UnityEngine.Object.FindObjectsByType(shoveType, FindObjectsInactive.Exclude, FindObjectsSortMode.None).OfType<Component>()
                        .Where(c => c.transform != mine.transform && (bool)shoveType.GetProperty("CanMove").GetValue(c)
                            && c.GetComponent(FindType("PolicePatrolCrew")) == null)
                        // Prefiere un auto del tráfico que esté circulando (conductor automático encendido).
                        .OrderBy(c => c.GetComponent(FindType("TrafficCar")) is Behaviour d && d.enabled ? 0 : 1)
                        .ThenBy(c => (c.transform.position - mine.transform.position).sqrMagnitude).First();
                    Vector3 along = b == "1" ? other.transform.right : other.transform.forward;
                    // Lado 2: 9 m por delante de ese auto, en su carril (calle libre para manejar).
                    Vector3 start = other.transform.position + along * (b == "2" ? 9f : -9f) + Vector3.up * .3f;
                    var rb = mine.GetComponent<Rigidbody>();
                    rb.position = start; rb.rotation = Quaternion.LookRotation(along);
                    mine.transform.SetPositionAndRotation(start, Quaternion.LookRotation(along));
                    rb.linearVelocity = along * F(a); rb.angularVelocity = Vector3.zero;
                    write("aim -> " + other.name + " " + other.transform.position.ToString("F1") + " rumbo " + other.transform.eulerAngles.y.ToString("F0"));
                    break;
                }
                case "uidrag":
                {
                    // "uidrag:Origen,Destino": arrastre por el EventSystem entre dos objetos de interfaz (por nombre),
                    // con los mismos eventos que manda el ratón real.
                    var pair = a.Split(',');
                    var source = GameObject.Find(pair[0]);
                    var target = GameObject.Find(pair[1]);
                    if (source == null || target == null) { write("uidrag: no encontré " + (source == null ? pair[0] : pair[1])); break; }
                    // Como el ratón: lo que recibe cada evento es lo que el raycast de la interfaz encuentra en ese punto.
                    var ui = UnityEngine.EventSystems.EventSystem.current;
                    Vector2 fromAt = RectTransformUtility.WorldToScreenPoint(null, source.transform.position);
                    Vector2 toAt = RectTransformUtility.WorldToScreenPoint(null, target.transform.position);
                    GameObject Under(Vector2 at)
                    {
                        var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                        ui.RaycastAll(new UnityEngine.EventSystems.PointerEventData(ui) { position = at }, hits);
                        return hits.Count > 0 ? hits[0].gameObject : null;
                    }
                    var pressed = Under(fromAt);
                    var dragged = UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IBeginDragHandler>(pressed);
                    var data = new UnityEngine.EventSystems.PointerEventData(ui) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left,
                        position = fromAt, pointerDrag = dragged };
                    UnityEngine.EventSystems.ExecuteEvents.Execute(dragged, data, UnityEngine.EventSystems.ExecuteEvents.beginDragHandler);
                    data.position = toAt;
                    UnityEngine.EventSystems.ExecuteEvents.Execute(dragged, data, UnityEngine.EventSystems.ExecuteEvents.dragHandler);
                    var released = Under(toAt);
                    UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(released, data, UnityEngine.EventSystems.ExecuteEvents.dropHandler);
                    UnityEngine.EventSystems.ExecuteEvents.Execute(dragged, data, UnityEngine.EventSystems.ExecuteEvents.endDragHandler);
                    write("uidrag " + pair[0] + " -> " + pair[1] + " | pulsado " + (pressed ? pressed.name : "nada") + " arrastra "
                        + (dragged ? dragged.name : "nada") + " | suelta sobre " + (released ? released.name : "nada"));
                    break;
                }
                case "pointer":
                    // Diagnóstico de la interfaz: dónde está el ratón y qué hay debajo.
                    var system = UnityEngine.EventSystems.EventSystem.current;
                    var at = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
                    string under = "";
                    if (system != null)
                    {
                        var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                        system.RaycastAll(new UnityEngine.EventSystems.PointerEventData(system) { position = at }, hits);
                        under = string.Join(", ", hits.Take(4).Select(h => h.gameObject.name));
                    }
                    write($"ratón {at} crudo {(Mouse.current != null ? Mouse.current.position.ReadUnprocessedValue() : Vector2.zero)} pulsado {Mouse.current?.leftButton.isPressed} foco {Application.isFocused} vista {UnityEditor.Handles.GetMainGameViewSize()} " +
                          $"módulo {(system != null && system.currentInputModule != null ? system.currentInputModule.GetType().Name : "ninguno")} debajo [{under}]");
                    break;
                case "drag":
                    var p = a.Split(',');
                    dragFrom = new Vector2(F(p[0]), F(p[1]));
                    dragTo = new Vector2(F(p[2]), F(p[3]));
                    dragStart = Now;
                    dragEnd = Now + (b.Length > 0 ? F(b) : .8);
                    buttons[(int)MouseButton.Left] = dragEnd;
                    break;
                case "input":
                    // Sin esto, el Input System ignora eventos cuando la ventana Game no tiene el foco.
                    InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    driving = true;
                    write("entrada simulada activa");
                    break;
                case "shot":
                    Directory.CreateDirectory("Library/Alarma/shots");
                    string path = "Library/Alarma/shots/" + a + ".png";
                    ScreenCapture.CaptureScreenshot(path);
                    write("captura " + path);
                    break;
                case "invoke": write(a + " -> " + Describe(Invoke(a, b))); break;
                case "get": write(a + " = " + Describe(Invoke(a, null))); break;
                case "set":
                {
                    // "set:Tipo.Propiedad:valor": cambia un número, bool o Vector2 («x,y») del primer objeto del tipo (también ScriptableObjects,
                    // incluso con setter privado), para forzar casos en las pruebas. Solo dura la sesión de juego.
                    string[] parts = a.Split(new[] { '.' }, 2);
                    var target = Pick(parts[0]);
                    const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                    var property = target.GetType().GetProperty(parts[1], any);
                    var memberType = property?.PropertyType ?? target.GetType().GetField(parts[1], any)?.FieldType
                        ?? throw new MissingMemberException(parts[0], parts[1]);
                    object value = memberType == typeof(bool) ? bool.Parse(b) : memberType == typeof(int) ? int.Parse(b, CultureInfo.InvariantCulture)
                        : memberType == typeof(Vector2) ? new Vector2(F(b.Split(',')[0]), F(b.Split(',')[1])) : (object)F(b);
                    if (property != null) property.SetValue(target, value);
                    else target.GetType().GetField(parts[1], any).SetValue(target, value);
                    write(a + " <- " + b);
                    break;
                }
                case "all":
                    // "all:Tipo.miembro": el valor de ese miembro en cada objeto del tipo.
                    string[] names = a.Split(new[] { '.' }, 2);
                    foreach (var o in UnityEngine.Object.FindObjectsByType(FindType(names[0]), FindObjectsInactive.Exclude, FindObjectsSortMode.None).Take(20))
                        write("  " + o.name + ": " + Describe(Invoke(names[0] + "." + names[1], null, o)));
                    break;
                case "view":
                    // "view:nombre:Tipo|derecha,arriba,adelante": cámara relativa al primer objeto del tipo, mirando a su pecho.
                    string[] spec = b.Split('|');
                    var anchor = (Component)Pick(spec[0]);
                    var o3 = spec[1].Split(',');
                    Transform t0 = anchor.transform;
                    Vector3 eye = t0.position + t0.right * F(o3[0]) + Vector3.up * F(o3[1]) + t0.forward * F(o3[2]);
                    Render(a, eye, t0.position + Vector3.up * (o3.Length > 3 ? F(o3[3]) : 1f));
                    break;
                case "face":
                    // "face:Tipo.Metodo|Desde|Hacia": llama Metodo(yaw) con el rumbo de Desde hacia Hacia (p. ej. la cámara del jugador).
                    string[] f3 = a.Split('|');
                    Vector3 from = ((Component)Pick(f3[1])).transform.position, to = ((Component)Pick(f3[2])).transform.position;
                    float yaw = Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
                    write("rumbo " + yaw.ToString("F0") + " -> " + Describe(Invoke(f3[0], yaw.ToString(CultureInfo.InvariantCulture))));
                    break;
                case "sinfoco":
                    // "sinfoco:on" deja que el juego reciba teclas y siga corriendo aunque Unity no tenga el foco; "sinfoco:off" lo devuelve.
                    var input = InputSystem.settings;
                    if (a == "on")
                    {
                        savedBackground = input.backgroundBehavior; savedEditor = input.editorInputBehaviorInPlayMode;
                        input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                        input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                        Application.runInBackground = true;
                    }
                    else if (savedBackground.HasValue)
                    {
                        input.backgroundBehavior = savedBackground.Value; input.editorInputBehaviorInPlayMode = savedEditor.Value;
                        savedBackground = null;
                    }
                    write("entrada sin foco " + a);
                    break;
                case "stretch":
                    // "stretch:start" guarda el largo de los segmentos de cada humanoide; "stretch:report" da los peores.
                    if (a == "start") StretchMonitor.Start(); else write(StretchMonitor.Report());
                    break;
                case "find":
                    var type = FindType(a);
                    var all = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None);
                    write(a + ": " + all.Length + " -> " + string.Join(", ", all.Take(12).Select(o => o.name + (o is Component c ? " " + c.transform.position.ToString("F0") + (c.gameObject.activeInHierarchy ? "" : " (inactivo)") : ""))));
                    break;
            }
        }

        // Dibuja la vista con una cámara propia (sin interfaz) y la guarda en PNG.
        private static void Render(string name, Vector3 eye, Vector3 target)
        {
            var holder = new GameObject("Cámara del puente");
            var camera = holder.AddComponent<Camera>();
            if (Camera.main != null) camera.CopyFrom(Camera.main);
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
            camera.fieldOfView = 40f; camera.nearClipPlane = .05f;
            var texture = RenderTexture.GetTemporary(960, 720, 24);
            camera.targetTexture = texture;
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(960, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 960, 720), 0, 0);
            RenderTexture.active = previous;
            Directory.CreateDirectory("Library/Alarma/shots");
            File.WriteAllBytes("Library/Alarma/shots/" + name + ".png", image.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(texture);
            UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(holder);
        }

        // "Tipo" es el primero de la escena; "Tipo@x,z" el más cercano a ese punto.
        private static UnityEngine.Object Pick(string spec)
        {
            string[] part = spec.Split('@');
            var type = FindType(part[0]);
            // Canales y ajustes (ScriptableObject) no están en la escena: se buscan entre los cargados.
            if (typeof(ScriptableObject).IsAssignableFrom(type)) return Resources.FindObjectsOfTypeAll(type).FirstOrDefault();
            if (part.Length == 1) return UnityEngine.Object.FindFirstObjectByType(type, FindObjectsInactive.Include);
            var xz = part[1].Split(',');
            var point = new Vector3(F(xz[0]), 0f, F(xz[1]));
            return UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Exclude, FindObjectsSortMode.None).OfType<Component>()
                .OrderBy(c => Vector3.ProjectOnPlane(c.transform.position - point, Vector3.up).sqrMagnitude).FirstOrDefault();
        }

        private static Type FindType(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().Where(x => x.FullName.StartsWith("Alarma") || x.FullName.StartsWith("UnityEngine"))
                .SelectMany(x => { try { return x.GetTypes(); } catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null); } })
                .FirstOrDefault(t => t.Name == name || t.FullName == name) ?? throw new Exception("tipo no encontrado: " + name);

        // "Tipo.Miembro": usa el primer objeto de ese tipo en la escena (o el miembro estático). Encadena con puntos.
        private static object Invoke(string path, string arg, object start = null)
        {
            string[] names = path.Split('.');
            var type = FindType(names[0].Split('@')[0]);
            object target = start ?? (typeof(UnityEngine.Object).IsAssignableFrom(type) ? Pick(names[0]) : null);
            for (int i = 1; i < names.Length; i++)
            {
                var t = target?.GetType() ?? type;
                const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
                bool last = i == names.Length - 1;
                var method = t.GetMethods(all).FirstOrDefault(m => m.Name == names[i] && m.GetParameters().Length == (last && !string.IsNullOrEmpty(arg) ? arg.Split('|').Length : 0));
                if (method != null)
                {
                    var ps = method.GetParameters();
                    var args = ps.Select((p, k) => Convert(arg.Split('|')[k], p.ParameterType)).ToArray();
                    target = method.Invoke(method.IsStatic ? null : target, args);
                    continue;
                }
                var prop = t.GetProperty(names[i], all);
                if (prop != null) { target = prop.GetValue(prop.GetMethod.IsStatic ? null : target); continue; }
                var field = t.GetField(names[i], all) ?? throw new Exception("sin miembro " + names[i] + " en " + t.Name);
                target = field.GetValue(field.IsStatic ? null : target);
            }
            return target;
        }

        private static object Convert(string s, Type type)
        {
            if (type == typeof(string)) return s;
            if (s == "null" && !type.IsValueType) return null;
            if (type == typeof(bool)) return bool.Parse(s);
            if (type == typeof(int)) return int.Parse(s);
            if (type == typeof(float)) return F(s);
            if (type == typeof(Vector3)) { var v = s.Split(','); return new Vector3(F(v[0]), F(v[1]), F(v[2])); }
            if (type == typeof(Vector2)) { var v = s.Split(','); return new Vector2(F(v[0]), F(v[1])); }
            // Un objeto de la escena por tipo (y posición): "ReviewPlayerMotor" o "Tipo@x,z".
            if (type == typeof(GameObject)) return ((Component)Pick(s)).gameObject;
            if (type.IsEnum) return Enum.Parse(type, s, true);
            // Un asset del proyecto por su ruta (p. ej. un objeto para el inventario): "Assets/...".
            if (typeof(UnityEngine.Object).IsAssignableFrom(type) && s.StartsWith("Assets/")) return UnityEditor.AssetDatabase.LoadAssetAtPath(s, type);
            throw new Exception("argumento no soportado: " + type.Name);
        }

        private static string Describe(object value)
        {
            if (value == null) return "null";
            if (value is Component c) return c.name + " @ " + c.transform.position.ToString("F1");
            if (value is System.Collections.IEnumerable list && !(value is string)) return "[" + string.Join(", ", list.Cast<object>().Take(20).Select(o => o?.ToString())) + "]";
            return value.ToString();
        }
    }
}
