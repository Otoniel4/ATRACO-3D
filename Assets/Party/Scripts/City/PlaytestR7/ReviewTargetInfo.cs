using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Player.Items;
using Alarma.UI.Hud;

namespace Alarma.City.Playtest
{
    // Explica lo que el jugador tiene delante: lo que está en la mira (IDescribable) va a la tarjeta de información, y al
    // sacar un objeto de la barra aparece para qué sirve. Mira unas pocas veces por segundo y conserva la tarjeta un
    // instante para que no parpadee al mover la cámara. Oculto con menús abiertos o manejando.
    public sealed class ReviewTargetInfo : MonoBehaviour
    {
        private const float Reach = 14f, Radius = .18f, LookInterval = .12f, KeepSeconds = .45f;
        private const int Mask = ~((1 << 30) | (1 << 31)); // sin el jugador ni la interfaz
        [SerializeField] private ReviewInput input;
        [SerializeField] private ReviewPlayerMotor motor;
        [SerializeField] private Transform view;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private TargetInfoView info;
        [SerializeField] private ItemHintView hint;
        private readonly RaycastHit[] hits = new RaycastHit[12];
        private ItemDefinition lastItem;
        private float nextLook, seenUntil;

        public void Configure(ReviewInput controls, ReviewPlayerMotor body, Transform camera, PlayerInventory items, TargetInfoView card, ItemHintView itemHint)
        {
            input = controls; motor = body; view = camera; inventory = items; info = card; hint = itemHint;
        }

        private void Update()
        {
            bool playing = input != null && input.Active && motor != null && !motor.Seated;
            if (info != null) info.SetVisible(playing);
            if (hint != null) hint.SetVisible(playing);
            if (!playing) return;
            WatchHands();
            if (Time.time < nextLook) return;
            nextLook = Time.time + LookInterval;
            var target = Look();
            if (target != null) { info.Show(target.DescribeTitle, target.Describe(gameObject)); seenUntil = Time.time + KeepSeconds; }
            else if (Time.time > seenUntil) info.Hide();
        }

        // Al cambiar lo que tiene en la mano, recuerda para qué sirve.
        private void WatchHands()
        {
            var items = inventory != null ? inventory.Inventory : null;
            var item = items != null ? items.ActiveStack.Item : null;
            if (item == lastItem) return;
            lastItem = item;
            if (item != null && hint != null) hint.Show(item.DisplayName, item.WorksOn);
        }

        // Lo más cercano en la mira que se explique a sí mismo (los vidrios y lo que no se explica no lo tapan).
        private IDescribable Look()
        {
            if (view == null || info == null) return null;
            int count = Physics.SphereCastNonAlloc(view.position, Radius, view.forward, hits, Reach, Mask, QueryTriggerInteraction.Collide);
            IDescribable best = null;
            float closest = float.PositiveInfinity, wall = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider.transform.root == transform.root || hit.distance <= 0f) continue;
                var found = hit.collider.GetComponentInParent<IDescribable>();
                if (found == null) { if (!hit.collider.isTrigger) wall = Mathf.Min(wall, hit.distance); continue; }
                if (hit.distance >= closest) continue;
                best = found;
                closest = hit.distance;
            }
            // Una pared delante tapa lo que hay detrás.
            return closest <= wall + .05f ? best : null;
        }
    }
}
