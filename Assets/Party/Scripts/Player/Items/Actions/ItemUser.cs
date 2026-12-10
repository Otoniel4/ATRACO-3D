using System;
using UnityEngine;
using Alarma.Core.Contracts;

namespace Alarma.Player.Items
{
    // Usa el objeto que se tiene en la mano: clic derecho apunta las armas (y apuntarle a alguien lo intimida, GDD 8.1),
    // clic izquierdo dispara o usa la herramienta. Reproduce la acción del objeto (ItemAction) cuadro a cuadro: su
    // animación se suma a la pose de HeldItemView y su efecto ocurre en el momento indicado. Corre antes que HeldItemView.
    // Las armas con cargador (IMagazine) gastan una bala por disparo; vacías no disparan y R (o intentar disparar sin
    // balas) recarga desde la reserva. Las balas las guarda AmmoPouch.
    [DefaultExecutionOrder(80)]
    public sealed class ItemUser : MonoBehaviour, IArmed, IWeaponPosture
    {
        private const float AimSpeed = 7f;
        private const float DrawSeconds = .6f; // dura «sacar el arma» después de que llega a la mano
        [SerializeField] private PlayerInventory owner;
        [SerializeField] private HeldItemView view;
        [SerializeField, Tooltip("Componente que implementa IItemControls.")] private MonoBehaviour controlsSource;
        [SerializeField, Tooltip("Cámara: de ahí sale la mira.")] private Transform aimSource;
        [SerializeField, Tooltip("Capas que reciben disparos y herramientas: todo menos el jugador (30) y la interfaz (31). Los NPC (29) sí.")]
        private LayerMask hitMask = ~((1 << 30) | (1 << 31));
        private IItemControls controls;
        private ItemActionContext context;
        private GameObject contextModel;
        private ItemAction running;
        private float time, aim;
        private bool triggered;
        private IIntimidatable intimidated;
        private IMagazine reloading; // arma que se está recargando (null si ninguna)
        private ItemDefinition reloadingItem;
        private ReloadMotion reloadMotion;
        private float reloadTime;
        private ItemDefinition drawnItem; // arma de fuego que ya se sacó (para no repetir el gesto)
        private float drawTime = 1f;

        // Balas de cada arma del jugador.
        public AmmoPouch Ammo { get; } = new AmmoPouch();
        public bool Reloading => reloading != null;
        public float ReloadProgress => reloading != null ? Mathf.Clamp01(reloadTime) : 0f;

        // Balas del arma que tiene en la mano (false si no es un arma con cargador).
        public bool TryGetHeldRounds(out int loaded, out int reserve, out int magazine)
        {
            var item = view != null && view.Ready ? view.HeldItem : null;
            if (item == null || !(item.Action is IMagazine gun)) { loaded = reserve = magazine = 0; return false; }
            loaded = Ammo.Loaded(item, gun); reserve = Ammo.Reserve(item, gun); magazine = gun.Magazine;
            return true;
        }

        public float AimWeight => aim;
        // Dispersión del arma en la mano ahora mismo (grados): la usa la mira para abrirse o cerrarse.
        public float Spread => HoldingFirearm ? view.HeldItem.Action.Spread(aim, moving) : 0f;
        private float moving;
        private Vector3 lastPosition;

        // Qué tan rápido se mueve el jugador (0 quieto, 1 corriendo a 5 m/s), suavizado.
        private void TrackMovement()
        {
            Vector3 step = transform.position - lastPosition;
            step.y = 0f;
            lastPosition = transform.position;
            float speed = Time.deltaTime > 0f ? step.magnitude / Time.deltaTime : 0f;
            moving = Mathf.MoveTowards(moving, Mathf.Clamp01(speed / 5f), Time.deltaTime * 4f);
        }
        // Acción en curso (null al terminar): la escucha el componente que mueve el Animator (ItemActionAnimator).
        public event Action<ItemAction> ActionChanged;
        // Mientras dura una acción de cuerpo completo (palanca, ganzúa, termita…) el jugador no camina.
        public bool HoldsStill => running != null && running.FullBody;
        // El objetivo pidió dónde pararse antes de usarlo (bridas): lo atiende quien mueve al jugador.
        public event Action<Pose> PlacementRequested;
        // El gancho pide subir hasta un borde alto: lo atiende quien mueve al jugador.
        public event Action<Pose> ClimbRequested;
        public bool HoldingFirearm => view != null && view.Ready && view.HeldItem.Action != null && view.HeldItem.Action.CanAim;
        // Arma a la vista: los civiles rendidos esperan más para escapar mientras siga en la mano.
        public bool WeaponDrawn => HoldingFirearm;
        // Postura del cuerpo con el arma (clips de Mixamo): ninguna durante una acción de cuerpo completo; al recargar y
        // justo después de sacarla, su gesto propio.
        public WeaponPosture Posture
        {
            get
            {
                if (!HoldingFirearm || (running != null && running.FullBody)) return WeaponPosture.None;
                bool longGun = view.HeldItem.HoldStyle == HoldStyle.Long;
                if (Reloading) return longGun ? WeaponPosture.LongReload : WeaponPosture.PistolReload;
                bool aimed = aim > .5f;
                if (drawTime < 1f && !aimed) return longGun ? WeaponPosture.LongDraw : WeaponPosture.PistolDraw;
                return longGun
                    ? aimed ? WeaponPosture.LongAim : WeaponPosture.LongReady
                    : aimed ? WeaponPosture.PistolAim : WeaponPosture.PistolReady;
            }
        }
        public float PostureTime => Reloading ? ReloadProgress : drawTime < 1f ? drawTime : 0f;

        // Cada arma de fuego que llega a la mano empieza el gesto de sacarla una sola vez; se olvida al cambiar de objeto
        // o guardarlo (no cuando la mano se ocupa un momento, como al abrir una puerta: ahí no se repite el gesto).
        private void TrackDraw()
        {
            var item = view != null ? view.HeldItem : null;
            if (item == null || item.Action == null || !item.Action.CanAim) { drawnItem = null; drawTime = 1f; return; }
            if (!HoldingFirearm) return;
            if (item != drawnItem) { drawnItem = item; drawTime = 0f; }
            drawTime = Mathf.Min(1f, drawTime + Time.deltaTime / DrawSeconds);
        }
        public event Action<string> Feedback;

        public void Configure(PlayerInventory playerInventory, HeldItemView heldView, IItemControls input, Transform camera)
        {
            owner = playerInventory; view = heldView; controlsSource = input as MonoBehaviour; aimSource = camera;
        }

        private void Start()
        {
            controls = controlsSource as IItemControls;
            if (owner == null || view == null || controls == null)
            {
                Debug.LogWarning("El uso de objetos no tiene inventario, mano o controles: usa Alarma > Crear y probar juego.", this);
                enabled = false;
            }
        }

        private void OnDisable() { Stop(); SetIntimidated(null); if (reloading != null) EndReload(); }

        private void Update()
        {
            TrackDraw();
            var item = view.HeldItem;
            var action = item != null ? item.Action : null;
            bool ready = view.Ready && action != null;
            if (view.HeldModel != contextModel) { Stop(); if (reloading != null) EndReload(); contextModel = view.HeldModel; context = contextModel != null ? NewContext(item) : null; }
            if (!ready && running != null) Stop();

            if (reloading != null && (!ready || item != reloadingItem)) EndReload(); // cambió de objeto: se corta la recarga
            if (ready && reloading == null && running == null && controls.ReloadPressed && action is IMagazine magazine) StartReload(item, magazine);
            if (reloading != null) { Reload(); return; }

            TrackMovement();
            bool aiming = ready && action.CanAim && controls.AimHeld;
            aim = Mathf.MoveTowards(aim, aiming ? 1f : 0f, Time.deltaTime * AimSpeed);
            view.SetAim(aim, AimPitch());
            SetIntimidated(aiming ? Aimed() : null);

            if (running == null && ready && (controls.UsePressed || (controls.UseHeld && action.RepeatWhileHeld)))
            {
                context.Aim = AimRay();
                if (action.CanBegin(context) && HasRound(item, action)) Begin(action);
            }
            if (running == null) { view.SetAction(ActionPose.None); return; }

            time += Time.deltaTime / running.Duration;
            context.Aim = AimRay();
            context.Aiming = aim;
            context.Moving = moving;
            context.Forward = view.ItemForward;
            running.Animate(context, Mathf.Clamp01(time));
            if (!triggered && time >= running.TriggerAt) { triggered = true; running.Trigger(context); }
            view.SetAction(running.Evaluate(Mathf.Clamp01(time)), active: true);
            if (time < 1f) return;
            bool again = running.RepeatWhileHeld && controls.UseHeld && ready;
            var finished = running;
            Stop();
            if (again && HasRound(item, finished)) Begin(finished);
        }

        // Al empezar un disparo se gasta la bala. Sin balas en el cargador no dispara: recarga si hay reserva.
        private bool HasRound(ItemDefinition item, ItemAction action)
        {
            if (!(action is IMagazine gun)) return true;
            if (Ammo.Spend(item, gun)) return true;
            if (controls.UsePressed)
            {
                if (Ammo.CanReload(item, gun)) StartReload(item, gun);
                else { Feedback?.Invoke("Sin balas"); Alarma.Core.Events.GameSounds.Play(Alarma.Core.Events.SoundCue.EmptyClick, transform.position); }
            }
            return false;
        }

        private void StartReload(ItemDefinition item, IMagazine gun)
        {
            if (!Ammo.CanReload(item, gun))
            {
                Feedback?.Invoke(Ammo.Reserve(item, gun) > 0 ? "El cargador está lleno" : "Sin balas de repuesto");
                return;
            }
            reloading = gun; reloadingItem = item; reloadTime = 0f;
            reloadMotion = context != null ? new ReloadMotion(context) : null;
            Feedback?.Invoke("Recargando…");
            Alarma.Core.Events.GameSounds.Play(Alarma.Core.Events.SoundCue.Reload, transform.position);
        }

        // Cambia el cargador (ReloadMotion: lo saca, trae otro y tira de la corredera); al terminar pasan las balas.
        private void Reload()
        {
            aim = Mathf.MoveTowards(aim, 0f, Time.deltaTime * AimSpeed);
            view.SetAim(aim, AimPitch());
            SetIntimidated(null);
            reloadTime += Time.deltaTime / reloading.ReloadSeconds;
            if (context != null) context.Forward = view.ItemForward;
            view.SetAction(reloadMotion != null ? reloadMotion.Step(Mathf.Clamp01(reloadTime)) : ActionPose.None, active: true);
            if (reloadTime < 1f) return;
            Ammo.Reload(reloadingItem, reloading);
            EndReload();
        }

        private void EndReload()
        {
            reloadMotion?.Release();
            reloadMotion = null;
            reloading = null;
            view.SetAction(ActionPose.None);
        }

        private void Begin(ItemAction action) { running = action; time = 0f; triggered = false; ActionChanged?.Invoke(action); }

        private void Stop()
        {
            if (running != null && context != null) running.Release(context);
            bool wasRunning = running != null;
            running = null;
            view.HideModel(false);
            if (wasRunning) ActionChanged?.Invoke(null);
        }

        private ItemActionContext NewContext(ItemDefinition item) => new ItemActionContext
        {
            User = gameObject, Item = item, Model = contextModel.transform, HitMask = hitMask,
            Consume = () => owner.Inventory.ConsumeActive(),
            Feedback = message => { if (!string.IsNullOrEmpty(message)) Feedback?.Invoke(message); },
            HideModel = view.HideModel,
            PlaceUser = pose => PlacementRequested?.Invoke(pose),
            Climb = pose => ClimbRequested?.Invoke(pose),
        };

        private Ray AimRay()
        {
            if (aimSource != null) return new Ray(aimSource.position, aimSource.forward);
            return new Ray(transform.position + Vector3.up * 1.5f, transform.forward);
        }

        private float AimPitch()
        {
            if (aimSource == null) return 0f;
            float pitch = aimSource.eulerAngles.x;
            return pitch > 180f ? pitch - 360f : pitch;
        }

        private IIntimidatable Aimed()
        {
            return Physics.Raycast(AimRay(), out var hit, 25f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.transform.root != transform.root
                ? hit.collider.GetComponentInParent<IIntimidatable>() : null;
        }

        // Apuntarle a alguien empieza la intimidación; dejar de apuntarle la termina (GDD 8.1, Task 13).
        private void SetIntimidated(IIntimidatable target)
        {
            if (ReferenceEquals(target, intimidated)) return;
            intimidated?.EndIntimidation(gameObject);
            intimidated = target;
            intimidated?.BeginIntimidation(gameObject);
        }
    }
}
