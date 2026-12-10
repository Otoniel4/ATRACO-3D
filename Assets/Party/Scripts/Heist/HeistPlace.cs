using System;
using UnityEngine;
using Alarma.Heist.Alert;
using Alarma.Heist.Loot;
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
        private readonly HeistRecord record = new HeistRecord();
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
