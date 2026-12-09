using UnityEngine;
using UnityEngine.SceneManagement;
using Alarma.Core.Contracts;
using Alarma.Economy;
using Alarma.UI.Hud;
using Alarma.UI.MainMenu;
using Alarma.UI.Map;
using Alarma.UI.Pause;
using Alarma.UI.Store;
namespace Alarma.City.Playtest
{
    // Interfaz de la prueba: menú de inicio con la ciudad de fondo, menú de pausa (Esc), mapa (M), inventario (Tab), tienda de la banda (E en la pizarra), minimapa, barra rápida, aviso de carga y la indicación para abrir puertas.
    [DefaultExecutionOrder(120)]
    public sealed class ReviewInterface:MonoBehaviour
    {
        private static readonly string[] RoleLabels =
        {
            "[F1] Ladrón",
            "[F2] Hacker",
            "[F3] Distractora",
            "[F4] Músculo"
        };

        [SerializeField] private ReviewInput input;
        [SerializeField] private ReviewPlayerMotor player;
        [SerializeField] private MonoBehaviour worldSource; // implementa IPlayableWorld
        private IPlayableWorld world;
        [SerializeField] private ReviewDoorInteraction doors;
        [SerializeField] private CityMapScreen map;
        [SerializeField] private CityMinimap minimap;
        [SerializeField] private PauseMenuScreen pause;
        [SerializeField] private InventoryScreen inventory;
        [SerializeField] private HotbarView hotbar;
        [SerializeField] private ReviewInteraction objects;
        [SerializeField] private LootView loot;
        [SerializeField] private StoreScreen store;
        [SerializeField] private BandMoneyView bandMoney;
        [SerializeField] private BandEconomy band;
        [SerializeField] private MainMenuScreen front;
        [SerializeField] private MenuFlyover flyover;
        [SerializeField] private ReviewCamera cameraRig;
        [SerializeField, Tooltip("HUD que se esconde mientras está el menú de inicio.")] private GameObject[] hud = System.Array.Empty<GameObject>();
        [SerializeField] private ReviewTutorial tutorial;
        [SerializeField] private TutorialPanel tutorialPanel;
        [SerializeField] private ObjectiveView objective;
        [SerializeField] private ControlsHelpView help;
        private GUIStyle hint;
        private DoorKeyPrompt doorKey;
        private InteractionPrompt objectKey;
        private Camera gameplayCamera;
        public void Configure(ReviewInput controls,ReviewPlayerMotor motor,IPlayableWorld playable,ReviewDoorInteraction access,CityMapScreen screen,CityMinimap corner,PauseMenuScreen menu,InventoryScreen backpack,HotbarView quick)
        {input=controls;player=motor;world=playable;worldSource=playable as MonoBehaviour;doors=access;map=screen;minimap=corner;pause=menu;inventory=backpack;hotbar=quick;}
        // Tecla E sobre objetos y valor de la bolsa de botín.
        public void ConfigureLoot(ReviewInteraction interaction, LootView bagView) { objects = interaction; loot = bagView; }
        // Tienda de la guarida, dinero de la banda en pantalla y «Nueva partida».
        public void ConfigureEconomy(StoreScreen storeScreen, BandMoneyView bandView, BandEconomy economy) { store = storeScreen; bandMoney = bandView; band = economy; }
        // Menú de inicio, su fondo animado (la cámara del juego recorre la ciudad) y el HUD que se esconde mientras tanto.
        public void ConfigureMenu(MainMenuScreen startMenu, MenuFlyover background, ReviewCamera gameplayRig, GameObject[] hudRoots)
        { front = startMenu; flyover = background; cameraRig = gameplayRig; hud = hudRoots; }
        // Tutorial, misión actual y ayuda de controles (H).
        public void ConfigureGuide(ReviewTutorial steps, TutorialPanel panel, ObjectiveView mission, ControlsHelpView controls)
        { tutorial = steps; tutorialPanel = panel; objective = mission; help = controls; }
        private bool AtStart => front != null && front.IsOpen;
        private void OnEnable()
        {
            world??=worldSource as IPlayableWorld;
            if(map==null || pause==null || inventory==null)return;
            map.PlaceSelected+=Travel;map.Toggled+=OnMenuToggled;pause.Toggled+=OnMenuToggled;inventory.Toggled+=OnMenuToggled;inventory.Toggled+=SaveLayout;pause.QuitRequested+=Quit;
            pause.NewGameRequested+=NewGame;
            if(store!=null)store.Toggled+=OnMenuToggled;
            if(front!=null)
            {
                front.Toggled+=OnMenuToggled;front.PlayRequested+=Play;front.OptionsRequested+=pause.OpenOptions;front.QuitRequested+=Quit;
                front.HostRequested+=OnlineUnavailable;front.JoinRequested+=OnJoin;front.TutorialRequested+=PlayTutorial;
            }
        }
        private void Start()
        {
            doorKey = new DoorKeyPrompt(transform);
            objectKey = new InteractionPrompt(transform);
            gameplayCamera = Camera.main;
            if (pause != null && player != null && player.TryGetComponent<ReviewCharacterView>(out var character))
                pause.AddCharacterPage(RoleLabels, character.HasRole, character.SelectRole);
            if (front != null) { front.Open(); if (flyover != null) flyover.Play(); }
        }
        private void OnDisable()
        {
            doorKey?.Hide();objectKey?.Hide();
            if(map==null || pause==null || inventory==null)return;
            map.PlaceSelected-=Travel;map.Toggled-=OnMenuToggled;pause.Toggled-=OnMenuToggled;inventory.Toggled-=OnMenuToggled;inventory.Toggled-=SaveLayout;pause.QuitRequested-=Quit;
            pause.NewGameRequested-=NewGame;
            if(store!=null)store.Toggled-=OnMenuToggled;
            if(front!=null)
            {
                front.Toggled-=OnMenuToggled;front.PlayRequested-=Play;front.OptionsRequested-=pause.OpenOptions;front.QuitRequested-=Quit;
                front.HostRequested-=OnlineUnavailable;front.JoinRequested-=OnJoin;front.TutorialRequested-=PlayTutorial;
            }
        }
        private void Update()
        {
            if(input==null)return;
            // En el menú de inicio, Esc solo cierra las opciones abiertas desde él.
            if(AtStart){if(input.PausePressed && pause.IsOpen)pause.Close();return;}
            // Esc cierra primero la tienda, el mapa o el inventario; si no hay nada abierto, abre o cierra el menú de pausa.
            bool shopping=store!=null && store.IsOpen;
            if(input.HelpPressed && help!=null){help.Toggle();OnMenuToggled(false);}
            if(input.PausePressed && help!=null && help.IsOpen){help.Close();OnMenuToggled(false);return;}
            if(input.PausePressed){if(shopping)store.Close();else if(map.IsOpen)map.Close();else if(inventory.IsOpen)inventory.Close();else pause.Toggle();}
            else if(input.MapPressed && !pause.IsOpen && !inventory.IsOpen && !shopping)map.Toggle();
            else if(input.InventoryPressed && !pause.IsOpen && !map.IsOpen && !shopping)inventory.Toggle();
        }
        private void LateUpdate()
        {
            bool active = input != null && input.Active;
            var focus = active && objects != null ? objects.Focus : null;
            // «Sacar la bolsa» se ve encendido: la E la saca (ReviewLootBagItem) aunque la acción todavía no esté lista.
            if (focus != null) objectKey?.Show(gameplayCamera, focus.PromptPoint, objects.Prompt,
                objects.Ready || objects.Prompt == Alarma.Heist.Loot.LootBag.NeedBag, objects.Progress);
            else objectKey?.Hide();
            if (active && focus == null && doors != null)
                doorKey?.Show(gameplayCamera, doors.PromptWorldPosition, doors.PromptPressed, Time.unscaledDeltaTime);
            else doorKey?.Hide();
        }
        // Al cerrar el inventario se guarda dónde quedó cada objeto: la barra rápida vuelve igual al reabrir el juego.
        private void SaveLayout(bool open){if(!open && band!=null)band.SaveNow();}
        private void OnMenuToggled(bool _)
        {
            bool open=map.IsOpen || pause.IsOpen || inventory.IsOpen || (store!=null && store.IsOpen) || AtStart;
            foreach(var part in hud)if(part!=null)part.SetActive(!AtStart);
            input.SetMenu(open);minimap.SetVisible(!open);hotbar.SetVisible(!open);
            if(loot!=null)loot.SetVisible(!open);
            if(bandMoney!=null)bandMoney.SetVisible(!open);
            // La tarjeta de controles (H) ocupa el centro: la misión se oculta para que no queden textos encimados.
            if(objective!=null)objective.SetVisible(!open && !(help!=null && help.IsOpen));
            // El tutorial se oculta mientras hay una pantalla encima (mapa, inventario, controles): no la tapa ni se superpone.
            if(tutorialPanel!=null)tutorialPanel.SetVisible(!open && !(help!=null && help.IsOpen));
            if(open && help!=null)help.Close();
        }
        // «Jugar»: se cierra el menú, la cámara vuelve detrás del jugador y aparece el HUD.
        private void Play()
        {
            front.Close();
            if(flyover!=null)flyover.Stop();
            if(cameraRig!=null)cameraRig.ResetView(player.transform.eulerAngles.y);
            if(tutorial!=null)tutorial.Begin(force:false); // la primera partida empieza con el tutorial
        }
        // «Cómo jugar»: empieza la partida con el tutorial desde el primer paso.
        private void PlayTutorial()
        {
            Play();
            if(tutorial!=null)tutorial.Begin(force:true);
        }
        // La conexión online llega con el prototipo de red (Task 02).
        private void OnlineUnavailable()=>front.ShowOnlineMessage("El juego online todavía no está disponible. Llega con la próxima actualización.");
        private void OnJoin(string code)=>OnlineUnavailable();
        // Borra el guardado de la banda y vuelve a cargar la escena desde cero.
        private void NewGame()
        {
            if(band!=null)band.ResetProgress();
            Time.timeScale=1f;
            var scene=SceneManager.GetActiveScene();
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.buildIndex);
#endif
        }
        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
        private void Travel(MapPlace place){player.Teleport(place.Position);map.Close();}
        private void OnGUI()
        {
            if(world==null || map.IsOpen || pause.IsOpen || inventory.IsOpen || (store!=null && store.IsOpen) || AtStart)return;
            hint??=new GUIStyle(GUI.skin.box){fontSize=20,alignment=TextAnchor.MiddleCenter};
            if(!world.ReadyAt(player.transform.position))
                GUI.Box(new Rect(Screen.width*.5f-210,Screen.height*.5f-35,420,70),world.LoadFailed?"No se pudo cargar una parte. Revisa Console.":"Preparando la zona...\nLa primera carga puede tardar.",hint);
        }
    }
}
