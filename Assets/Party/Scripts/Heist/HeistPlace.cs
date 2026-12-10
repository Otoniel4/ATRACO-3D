using System;
using UnityEngine;
using Alarma.Heist.Alert;
using Alarma.Heist.Loot;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Core.Settings;

namespace Alarma.Heist
{
    // Local robable: su tipo (minimarket, joyeria, banco…) y si el golpe actual hizo sonar la alarma. El botín que sale
    // de aquí lleva ese dato hasta el reducidor (bono por golpe limpio). Con red, corre solo en el host.
    // Cuánto pesa el golpe: si sonó la alarma y se llevaron algo, la búsqueda sube a «heat» estrellas (un minimarket 1:
    // se puede pasar desapercibido; un banco 4: salir con el dinero es difícil). Una denuncia sola da 1 (WantedTracker).
    public sealed class HeistPlace : MonoBehaviour
    {
        [SerializeField] private string kind = "minimarket";
        [SerializeField] private ShopAlert alert;
        [SerializeField, Range(1, 5)] private int heat = 1;
        [SerializeField] private WantedLevelChannel wanted;
        [SerializeField, Tooltip("Con más notoriedad de la banda, cada golpe suma estrellas extra.")] private Notoriety notoriety;
        [SerializeField, Tooltip("Asalto a mano armada (joyería): al encañonar a un empleado, todo el personal del local se agacha.")]
        private IntimidationChannel holdUps;
        private static readonly Collider[] Near = new Collider[512];
        private readonly HeistRecord record = new HeistRecord();
        private Bounds? footprint;
        private bool robbed, raised;

        public string Kind => kind;
        public int Heat => heat;
        // Estrellas que da hoy: las del local más las de la notoriedad de la banda.
        // La notoriedad suma como mucho una: un local chico (1) nunca pasa de 2.
        public int Stars => Mathf.Min(WantedLevelChannel.MaxStars, heat + Mathf.Min(1, notoriety != null ? notoriety.ExtraStars : 0));

        public void Configure(string placeKind, ShopAlert shopAlert) { kind = placeKind; alert = shopAlert; }
        public void Configure(string placeKind, ShopAlert shopAlert, int stars, WantedLevelChannel wantedLevel, Notoriety bandNotoriety)
        {
            notoriety = bandNotoriety;
            Configure(placeKind, shopAlert);
            heat = Mathf.Clamp(stars, 1, WantedLevelChannel.MaxStars);
            wanted = wantedLevel;
        }

        // Asalto: encañonar a uno del personal hace agacharse a todos los del local (como un «¡todos al suelo!»).
        public void UseHoldUp(IntimidationChannel channel) => holdUps = channel;

        private void OnEnable() { if (holdUps != null) holdUps.Raised += OnHoldUp; }
        private void OnDisable() { if (holdUps != null) holdUps.Raised -= OnHoldUp; }

        private void OnHoldUp(Intimidation holdUp)
        {
            if (holdUp.Victim == null || holdUp.Instigator == null) return;
            var area = Footprint();
            Vector3 at = holdUp.Victim.transform.position;
            if (at.x < area.min.x || at.x > area.max.x || at.z < area.min.z || at.z > area.max.z) return; // fue en otro local
            int count = Physics.OverlapBoxNonAlloc(new Vector3(area.center.x, at.y + 1f, area.center.z),
                new Vector3(area.extents.x, 1.6f, area.extents.z), Near, Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var person = Near[i].GetComponentInParent<IVigilant>();
                if (person == null || !person.Watching) continue;
                (person as Component)?.GetComponent<IProvokable>()?.Provoke(holdUp.Instigator);
            }
        }

        // ¿Alguien del personal sigue tranquilo y mirando dentro del local, en la planta de «floorY»? Al amenazarlo lo reemplaza su
        // doble asustado (NpcReactionTrigger) y deja de vigilar. Sirve para lo que solo se roba encañonando (vitrinas de la joyería).
        public bool StaffWatching(float floorY)
        {
            var area = Footprint();
            var center = new Vector3(area.center.x, floorY + 1f, area.center.z);
            var extents = new Vector3(area.extents.x, 1.6f, area.extents.z);
            int count = Physics.OverlapBoxNonAlloc(center, extents, Near, Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var person = Near[i].GetComponentInParent<IVigilant>();
                if (person != null && person.Watching) return true;
            }
            return false;
        }

        // Planta del local (de sus modelos), calculada una vez.
        private Bounds Footprint()
        {
            if (footprint.HasValue) return footprint.Value;
            var area = new Bounds(transform.position, Vector3.zero);
            foreach (var part in GetComponentsInChildren<Renderer>(true)) area.Encapsulate(part.bounds);
            area.Expand(new Vector3(-.4f, 0f, -.4f)); // sin la fachada: el que pasa por la vereda no cuenta
            footprint = area;
            return area;
        }

        // Salió botín de aquí (LootBag): el golpe ya cuenta para las estrellas si suena la alarma.
        public void Robbed() => robbed = true;

        // Pregunta atada al golpe de este momento: una reposición posterior no la limpia.
        public Func<bool> Probe() => record.Probe();

        // La llama ShopRestock al reponer: empieza un golpe nuevo, limpio.
        public void BeginNextHeist() { record.BeginNextHeist(); robbed = raised = false; }

        private void Update()
        {
            if (alert == null || alert.Level < AlertLevel.Alarm) return;
            record.MarkAlarm();
            if (!robbed || raised || wanted == null) return;
            raised = true;
            wanted.RaiseHeist(Stars);
        }
    }
}
