using System;
using UnityEngine;
using Alarma.Heist.Alert;
using Alarma.Heist.Loot;

namespace Alarma.Heist
{
    // Local robable: su tipo (minimarket, joyeria, banco…) y si el golpe actual hizo sonar la alarma. El botín que sale
    // de aquí lleva ese dato hasta el reducidor (bono por golpe limpio). Con red, corre solo en el host.
    public sealed class HeistPlace : MonoBehaviour
    {
        [SerializeField] private string kind = "minimarket";
        [SerializeField] private ShopAlert alert;
        private readonly HeistRecord record = new HeistRecord();

        public string Kind => kind;

        public void Configure(string placeKind, ShopAlert shopAlert) { kind = placeKind; alert = shopAlert; }

        // Pregunta atada al golpe de este momento: una reposición posterior no la limpia.
        public Func<bool> Probe() => record.Probe();

        // La llama ShopRestock al reponer: empieza un golpe nuevo, limpio.
        public void BeginNextHeist() => record.BeginNextHeist();

        private void Update()
        {
            if (alert != null && alert.Level >= Alarma.Core.Events.AlertLevel.Alarm) record.MarkAlarm();
        }
    }
}
