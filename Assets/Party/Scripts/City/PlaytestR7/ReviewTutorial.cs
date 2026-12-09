using System;
using UnityEngine;
using Alarma.Heist.Loot;
using Alarma.Player.Health;
using Alarma.Player.Items;
using Alarma.UI.Hud;
using Alarma.UI.Map;

namespace Alarma.City.Playtest
{
    // Tutorial de la primera partida: explica de qué se trata el juego y enseña los controles paso a paso. Cada paso se
    // cumple haciendo lo que pide (caminar, abrir el mapa, sacar la pistola…) o con Enter si es solo para leer; Enter
    // también salta un paso y Retroceso sale del tutorial. Al terminar se recuerda (PlayerPrefs) y no vuelve a salir solo;
    // «Cómo jugar» en el menú de inicio lo repite. Solo lee el estado de los otros componentes: no cambia nada del juego.
    public sealed class ReviewTutorial : MonoBehaviour
    {
        private const string DoneKey = "alarma_tutorial_v1";
        private const float MinStepSeconds = 1.2f;

        private sealed class Step
        {
            public string Title, Body, Keys;
            public Func<bool> Done; // null: se sigue con Enter
        }

        [SerializeField] private ReviewInput input;
        [SerializeField] private ReviewPlayerMotor motor;
        [SerializeField] private ItemUser items;
        [SerializeField] private LootBag loot;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private CityMapScreen map;
        [SerializeField] private InventoryScreen inventory;
        [SerializeField] private TutorialPanel panel;
        private Step[] steps;
        private int index = -1;
        private float stepStarted, walked, aimed;
        private Vector3 lastPosition;
        private bool sawMap, sawInventory, crouched;

        public bool Running => index >= 0;

        public void Configure(ReviewInput controls, ReviewPlayerMotor body, ItemUser itemUser, LootBag bag, PlayerHealth life,
            CityMapScreen cityMap, InventoryScreen backpack, TutorialPanel view)
        {
            input = controls; motor = body; items = itemUser; loot = bag; health = life; map = cityMap; inventory = backpack; panel = view;
        }

        private void Awake()
        {
            // Textos cortos: el título dice qué hacer, la frase explica por qué (lo importante entre *asteriscos* se
            // resalta) y las teclas van entre corchetes para dibujarse como teclas (KeyCaps).
            steps = new[]
            {
                new Step { Title = "Bienvenido a ALARMA",
                    Body = "Eres parte de una *banda de ladrones*: roba locales, *escapa de la policía* y *vende el botín* para comprar mejor equipo.",
                    Keys = "[Enter] empezar" },
                new Step { Title = "Muévete",
                    Body = "Recorre la guarida para acostumbrarte a los controles.",
                    Keys = "[W] [A] [S] [D] caminar   [Shift] correr   [Ratón] mirar", Done = () => walked > 8f },
                new Step { Title = "Agáchate",
                    Body = "Agachado haces *menos ruido* y te escondes detrás de los mostradores.",
                    Keys = "[C] agacharse / pararse", Done = () => crouched },
                new Step { Title = "Abre el mapa",
                    Body = "Ahí están los *locales para robar*, tu *guarida* y el *reducidor*. Haz clic en un lugar para *viajar*.",
                    Keys = "[M] abrir   [Esc] cerrar", Done = () => sawMap && !map.IsOpen },
                new Step { Title = "Saca la pistola",
                    Body = "La *barra de abajo* es tu equipo a mano. La misma tecla lo *saca y lo guarda*.",
                    Keys = "[1] pistola   [1] a [5] barra   [Rueda] cambiar", Done = () => items != null && items.HoldingFirearm },
                new Step { Title = "Apunta para intimidar",
                    Body = "Apuntar a alguien lo *asusta y se rinde* sin disparar. Un disparo hace *ruido* y alguien llamará a la policía.",
                    Keys = "[Clic derecho] apuntar (mantener)", Done = () => aimed > .6f },
                new Step { Title = "Revisa el inventario",
                    Body = "Elige un objeto para ver *qué hace y con qué sirve*. *Arrástralo* a la barra para tenerlo a mano.",
                    Keys = "[Tab] inventario", Done = () => sawInventory && !inventory.IsOpen },
                new Step { Title = "Roba la caja",
                    Body = "Párate frente a la *caja registradora*. La bolsa sale sola y el dinero entra mientras *mantienes E*.",
                    Keys = "[E] robar (mantener)   [Enter] seguir sin robar", Done = () => loot != null && loot.Value > 0 },
                new Step { Title = "Si llega la policía",
                    Body = "Testigos y cámaras *te denuncian* y suben las estrellas: un local chico da pocas, un banco muchas. Si te arrestan *pierdes el botín* y pagas fianza.",
                    Keys = "[X] rendirse   [Enter] seguir" },
                new Step { Title = "Cobra el golpe",
                    Body = "*Sin estrellas*, entra a tu *guarida* con el botín: ahí se cobra y el atraco es un *éxito*. Con el dinero compra herramientas en el tablero *EL GOLPE*.",
                    Keys = "[M] mapa   [Enter] seguir" },
                new Step { Title = "¡Listo para tu primer golpe!",
                    Body = "Tu *misión actual* siempre está arriba a la izquierda. Si olvidas una tecla, mira los controles.",
                    Keys = "[H] controles   [Enter] terminar" },
            };
        }

        // Empieza el tutorial: solo la primera vez, salvo que se pida («Cómo jugar»).
        public void Begin(bool force)
        {
            if (!force && PlayerPrefs.GetInt(DoneKey, 0) == 1) return;
            Go(0);
        }

        public void Stop(bool remember)
        {
            index = -1;
            if (panel != null) panel.Hide();
            if (!remember) return;
            PlayerPrefs.SetInt(DoneKey, 1);
            PlayerPrefs.Save();
        }

        private void Go(int next)
        {
            if (next >= steps.Length) { Stop(remember: true); return; }
            index = next;
            stepStarted = Time.unscaledTime;
            walked = aimed = 0f;
            sawMap = sawInventory = crouched = false;
            if (motor != null) lastPosition = motor.transform.position;
            var step = steps[index];
            if (panel != null) panel.Show(index, steps.Length, step.Title, step.Body, step.Keys);
        }

        private void Update()
        {
            if (index < 0 || input == null) return;
            if (map != null && map.IsOpen) sawMap = true;
            if (inventory != null && inventory.IsOpen) sawInventory = true;
            if (!input.Active && !(map != null && map.IsOpen) && !(inventory != null && inventory.IsOpen)) return; // pausa o tienda
            Track();
            var step = steps[index];
            if (input.SkipTutorialPressed) { Stop(remember: true); return; }
            bool readyToMove = Time.unscaledTime - stepStarted >= MinStepSeconds;
            if (input.ConfirmPressed && readyToMove) { Go(index + 1); return; }
            if (step.Done != null && readyToMove && step.Done()) { panel?.Complete(); Go(index + 1); }
        }

        // Lo que hizo el jugador desde que empezó el paso.
        private void Track()
        {
            if (motor != null)
            {
                Vector3 now = motor.transform.position;
                Vector3 moved = now - lastPosition;
                moved.y = 0f;
                if (moved.magnitude < 5f) walked += moved.magnitude; // un viaje por el mapa no cuenta como caminar
                lastPosition = now;
                if (motor.Crouched) crouched = true;
            }
            if (items != null && items.AimWeight > .8f) aimed += Time.unscaledDeltaTime;
            if (health != null && health.State != LifeState.Alive) aimed = 0f;
        }
    }
}
