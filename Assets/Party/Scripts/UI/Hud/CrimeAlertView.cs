using UnityEngine;
using Alarma.Core.Events;

namespace Alarma.UI.Hud
{
    // Convierte cada denuncia (testigo, cámara, guardia o alarma) en un aviso del panel de avisos. Solo escucha el canal
    // de denuncias: no conoce a quien avisa ni a la policía.
    public sealed class CrimeAlertView : MonoBehaviour
    {
        private const float Seconds = 6f;
        private static readonly Color Danger = new Color(1f, .36f, .3f);
        [SerializeField] private CrimeReportChannel reports;
        [SerializeField] private NotificationFeed feed;

        [SerializeField] private CameraSightingChannel cameras;

        public void Configure(CrimeReportChannel channel, CameraSightingChannel sightings, NotificationFeed notifications)
        {
            reports = channel; cameras = sightings; feed = notifications;
        }

        private void OnEnable()
        {
            if (reports != null) reports.Raised += OnReport;
            if (cameras != null) cameras.Raised += OnCamera;
        }

        private void OnDisable()
        {
            if (reports != null) reports.Raised -= OnReport;
            if (cameras != null) cameras.Raised -= OnCamera;
        }

        // Todavía no hay policía: el personal puede dar la alarma si no lo impides.
        private void OnCamera(CameraSighting sighting)
        {
            if (feed != null) feed.Post("camara", "Cámara de seguridad", "Te grabó una cámara: el personal puede dar la alarma.", Danger, Seconds);
        }

        private void OnReport(CrimeReport report)
        {
            if (feed == null) return;
            switch (report.Source)
            {
                case CrimeReportSource.Alarm: feed.Post("denuncia-alarma", "Alarma del local", "Sonó la alarma. La policía ya lo sabe.", Danger, Seconds); break;
                default: feed.Post("denuncia-testigo", "Testigo", "Un ciudadano llamó a la policía.", Danger, Seconds); break;
            }
        }
    }
}
