using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Alarma.Animation;
using Alarma.Core.Contracts;
using Alarma.Core.Editor;
using Alarma.Core.Settings;
using Alarma.Heist.Loot;
using Alarma.Player.Editor;
using Alarma.Player.Health;
using Alarma.Player.Items;
using Alarma.UI.Hud;
using Alarma.UI.Map;
using Alarma.UI.Pause;
namespace Alarma.City.Playtest.Editor
{
    // Arma el jugador de prueba sobre cualquier ciudad que cumpla IPlayableWorld: controles, cuerpo, cámara, roles, inventario, mapa, menú e interfaz.
    public static class ReviewPlayerRig
    {
        public sealed class Parts{public ReviewInput Input;public ReviewPlayerMotor Player;public ReviewCamera Camera;public ReviewCharacterView Character;public PlayerInventory Inventory;public ItemUser Items;public PlayerHealth Health;public LootBag Loot;public ReviewInteraction Interaction;public ReviewPlayerLife Life;public GameObject Hud;}
        public static Parts Create(IPlayableWorld world,Vector3 spawn,GameObject[] roles,float farClip,GameSettings settings)
        {
            var input=new GameObject("Controles de la prueba").AddComponent<ReviewInput>();
            var playerObject=new GameObject("Jugador de revisión");playerObject.layer=30;
            var controller=playerObject.AddComponent<CharacterController>();controller.height=1.75f;controller.center=new Vector3(0,.875f,0);controller.radius=.24f;controller.skinWidth=.025f;controller.stepOffset=.28f;controller.slopeLimit=50;controller.minMoveDistance=0;
            var player=playerObject.AddComponent<ReviewPlayerMotor>();var character=playerObject.AddComponent<ReviewCharacterView>();
            var cameraObject=new GameObject("Main Camera");cameraObject.tag="MainCamera";var camera=cameraObject.AddComponent<Camera>();cameraObject.AddComponent<AudioListener>();camera.cullingMask=~(1<<31);camera.farClipPlane=farClip;camera.nearClipPlane=.08f;camera.backgroundColor=new Color(.64f,.78f,.88f);
            var cameraRig=cameraObject.AddComponent<ReviewCamera>();
            player.Configure(input,cameraRig,world,spawn);cameraRig.Configure(input,player.transform,settings);character.Configure(input,player,roles);
            // Inventario (barra rápida 1–5, mochila con Tab) y el objeto elegido en la mano.
            var (rules,loadout,poses)=ItemAssets.Prepare();
            // Clips de cuerpo para usar objetos (capas Acciones del Animator de cada rol).
            ItemActionAnimatorAssets.AddTo(roles);
            // Clips de autos (capa Vehículo): abrir la puerta, sentarse, manejar y bajarse.
            CarRideAnimatorAssets.AddTo(roles);
            // Clips de agachado y de pelea a puño limpio (capas Agachado y Combate).
            PlayerBodyLayerAssets.AddTo(roles);
            var inventory=playerObject.AddComponent<PlayerInventory>();inventory.Configure(rules,loadout);
            var held=playerObject.AddComponent<HeldItemView>();held.Configure(inventory,character,poses);
            // Clic derecho apunta y clic izquierdo dispara o usa la herramienta (ItemUser), con la mira desde la cámara.
            var user=playerObject.AddComponent<ItemUser>();user.Configure(inventory,held,input,cameraObject.transform);
            playerObject.AddComponent<ItemActionAnimator>().Configure(user,character);
            playerObject.AddComponent<ReviewInventoryControls>().Configure(input,inventory,user,cameraRig,player);
            // Vida (Task 18 y 19): la policía lo encuentra por el conjunto de sospechosos; derribado o arrestado no se mueve.
            var chest=new GameObject("Punto de detección").transform;chest.SetParent(playerObject.transform,false);chest.localPosition=new Vector3(0,1.25f,0);
            var health=playerObject.AddComponent<PlayerHealth>();health.Configure(HealthAssets.Settings(),EventAssets.Suspects(),chest);health.UseDifficulty(EventAssets.Difficulty());
            var life=playerObject.AddComponent<ReviewPlayerLife>();life.Configure(health,player,user,character,roles.Select(DownClip).ToArray(),spawn);
            // Golpes y disparos recibidos: el torso y la cabeza se doblan hacia atrás del golpe.
            playerObject.AddComponent<ReviewHitReaction>().Configure(health,character,cameraRig);
            playerObject.AddComponent<ReviewCrouchPose>().Configure(player,cameraRig);
            // X: rendirse ante la policía (manos en alto); pasos que suenan al caminar.
            // Manos vacías: clic derecho guardia y clic izquierdo golpes (combo jab, cross, gancho, uppercut) a civiles,
            // guardias y policías (IStrikeable); también recibe los golpes de quien se defiende.
            var melee=playerObject.AddComponent<ReviewMelee>();melee.Configure(input,player,character,cameraRig,health,EventAssets.Noise(),inventory);
            playerObject.AddComponent<MeleeAnimator>().Configure(melee,character);
            playerObject.AddComponent<WeaponPostureAnimator>().Configure(user,character);
            playerObject.AddComponent<CrouchAnimator>().Configure(player,character);
            playerObject.AddComponent<ReviewSurrender>().Configure(input,health,inventory,character,player);
            // Balanceo de brazos al caminar y correr (el clip los deja quietos).
            playerObject.AddComponent<ReviewArmSwing>().Configure(character,player);
            playerObject.AddComponent<ReviewFootsteps>().Configure(player);
            // Robo: bolsa de botín (frena y delata), códigos leídos en notas y la tecla E sobre objetos (G lanza la bolsa).
            var loot=playerObject.AddComponent<LootBag>();loot.Configure(LootAssets.Settings(),LootAssets.BagModel(),owned:false);var bagItem=LootAssets.BagItem();playerObject.AddComponent<ReviewLootBagItem>().Configure(loot,inventory,bagItem);
            playerObject.AddComponent<SafeCodeBook>();
            playerObject.AddComponent<Alarma.Heist.Vault.AccessKeyring>();
            var interaction=playerObject.AddComponent<ReviewInteraction>();interaction.Configure(input,player,cameraObject.transform,loot);var bagView=playerObject.AddComponent<ReviewLootBagView>();bagView.Configure(loot,character,LootAssets.BagModel(),interaction);playerObject.AddComponent<ReviewGrabGesture>().Configure(interaction,character,bagView,player,playerObject.AddComponent<ReviewReachLean>().ConfigureAndReturn(character));
            // Autos: E sobre un auto lo roba (saca al conductor) y lo maneja; el cuerpo se sienta con ReviewCarPose.
            var carPose=playerObject.AddComponent<ReviewCarPose>();carPose.Configure(character);
            var carjack=playerObject.AddComponent<ReviewCarjack>();carjack.Configure(input,player,carPose,playerObject.GetComponent<ReviewReachLean>(),cameraRig,
                new Behaviour[]{user,interaction,playerObject.GetComponent<ReviewInventoryControls>(),melee});
            playerObject.AddComponent<CarRideAnimator>().Configure(carjack,character);
            return new Parts{Input=input,Player=player,Camera=cameraRig,Character=character,Inventory=inventory,Items=user,Health=health,Loot=loot,Interaction=interaction,Life=life};
        }
        // Clip de caída («Death») del modelo de un rol; null si no lo trae (entonces queda quieto sin caer).
        private static AnimationClip DownClip(GameObject role)
        {
            if (role == null) return null;
            var animator = role.GetComponentInChildren<Animator>(true);
            var skin = role.GetComponentInChildren<SkinnedMeshRenderer>(true);
            string model = animator != null && animator.avatar != null ? AssetDatabase.GetAssetPath(animator.avatar)
                : skin != null && skin.sharedMesh != null ? AssetDatabase.GetAssetPath(skin.sharedMesh) : null;
            return string.IsNullOrEmpty(model)?null:AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>().FirstOrDefault(c=>c.name=="Death" || c.name.EndsWith("|Death",System.StringComparison.Ordinal));
        }
        public static ReviewInterface CreateInterface(Parts rig, IPlayableWorld world, ReviewDoorInteraction doors,
            CityMapDefinition map, GameSettings settings, string artCredit = null)
        {
            new GameObject("Ajustes del juego").AddComponent<GameSettingsApplier>().Configure(settings);
            var pause=new GameObject("Menú de pausa").AddComponent<PauseMenuScreen>();pause.Configure(settings, artCredit);
            var mapObject=new GameObject("Mapa y minimapa");
            var screen=mapObject.AddComponent<CityMapScreen>();screen.Configure(map,rig.Player.transform,EventAssets.Radar());screen.UseSearch(EventAssets.PoliceSearch());
            var minimap=mapObject.AddComponent<CityMinimap>();minimap.Configure(map,rig.Player.transform,EventAssets.Radar());minimap.UseSearch(EventAssets.PoliceSearch());
            screen.UseRoute(EventAssets.Route());minimap.UseRoute(EventAssets.Route()); // guía al destino (doble clic en el mapa)
            var items=new GameObject("Inventario");rig.Hud=items;
            var hotbar=items.AddComponent<HotbarView>();hotbar.Configure(rig.Inventory,rig.Items,rig.Interaction);
            items.AddComponent<CrosshairView>().Configure(rig.Items);
            // Balas del arma en la mano, abajo a la derecha (R recarga).
            items.AddComponent<AmmoView>().Configure(rig.Items);
            // Avisos en tarjetas arriba a la derecha: denuncias (testigo, cámara, guardia, alarma) y respuesta policial.
            var feed=items.AddComponent<NotificationFeed>();
            items.AddComponent<CrimeAlertView>().Configure(EventAssets.CrimeReports(),EventAssets.CameraSightings(),feed);
            items.AddComponent<HeistCompletedView>().Configure(EventAssets.HeistCompleted(),feed,EventAssets.Notoriety());
            // Vida del jugador y avisos de la policía (cuenta regresiva, llegada y retirada).
            items.AddComponent<HealthView>().Configure(rig.Health);
            // Arresto: «Te han arrestado» en cámara lenta; con la pantalla en negro el jugador pasa a la celda.
            var arrest=items.AddComponent<ArrestScreen>();arrest.Configure(rig.Health,LootAssets.Settings().Bail);UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(arrest.Blackout,rig.Life.Imprison);
            // Vida de guardias y policías heridos, sobre sus cabezas.
            items.AddComponent<NpcHealthBars>().Configure(EventAssets.HealthBars());
            items.AddComponent<PoliceAlertView>().Configure(EventAssets.PoliceResponse(),feed);items.GetComponent<PoliceAlertView>().UseSearch(EventAssets.PoliceSearch());
            // Medidor de sospecha y nivel de alerta del local (Task 15).
            items.AddComponent<AlertView>().Configure(EventAssets.Alerts());
            var backpack=items.AddComponent<InventoryScreen>();backpack.Configure(rig.Inventory);
            var lootView=items.AddComponent<LootView>();lootView.Configure(rig.Loot);
            // Estrellas de búsqueda bajo el dinero.
            items.AddComponent<WantedView>().Configure(EventAssets.Wanted());items.GetComponent<WantedView>().UseSearch(EventAssets.PoliceSearch());
            var ui=new GameObject("Interfaz de revisión").AddComponent<ReviewInterface>();ui.Configure(rig.Input,rig.Player,world,doors,screen,minimap,pause,backpack,hotbar);
            ui.ConfigureLoot(rig.Interaction,lootView);
            // Misión actual (bajo la vida), tutorial de la primera partida y tarjeta de controles (H).
            var mission=items.AddComponent<ObjectiveView>();
            var panel=items.AddComponent<TutorialPanel>();
            var help=items.AddComponent<ControlsHelpView>();
            var tutorial=ui.gameObject.AddComponent<ReviewTutorial>();
            tutorial.Configure(rig.Input,rig.Player,rig.Items,rig.Loot,rig.Health,screen,backpack,panel);
            var objectives=ui.gameObject.AddComponent<ReviewHeistObjectives>();objectives.Configure(mission,rig.Loot,rig.Health,EventAssets.Wanted());objectives.UseSearch(EventAssets.PoliceSearch());objectives.UseGear(rig.Inventory,rig.Player.GetComponent<Alarma.Heist.Vault.AccessKeyring>());
            ui.ConfigureGuide(tutorial,panel,mission,help);
            // Qué es lo que está en la mira y para qué sirve el objeto que se acaba de sacar.
            var targetCard=items.AddComponent<TargetInfoView>();var itemHint=items.AddComponent<ItemHintView>();
            rig.Player.gameObject.AddComponent<ReviewTargetInfo>().Configure(rig.Input,rig.Player,rig.Camera.transform,rig.Inventory,targetCard,itemHint);
            if(doors!=null)doors.YieldTo(rig.Interaction);
            return ui;
        }
        // Sol, luz ambiente y niebla; la niebla oculta el borde de lo que la cámara dibuja.
        public static Light Lighting(float fogStart,float fogEnd)
        {
            var sun=new GameObject("Sol").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.25f;sun.shadows=LightShadows.Soft;sun.cullingMask=~(1<<31);sun.transform.rotation=Quaternion.Euler(48,-30,0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.58f,.64f,.69f);RenderSettings.sun=sun;RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=new Color(.65f,.76f,.83f);RenderSettings.fogStartDistance=fogStart;RenderSettings.fogEndDistance=fogEnd;
            return sun;
        }
    }
}
