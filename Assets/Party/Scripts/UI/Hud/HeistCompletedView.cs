using UnityEngine;
using Alarma.Core.Events;
using Alarma.Core.Settings;

namespace Alarma.UI.Hud
{
    // Convierte el atraco exitoso (llegó a la guarida con el botín y sin policía) en un aviso grande del panel de avisos.
    // Solo escucha el canal: no conoce al reducidor ni a la banda.
    public sealed class HeistCompletedView : MonoBehaviour
    {
        private const float Seconds = 8f;
        private static readonly Color Money = new Color32(120, 220, 130, 255);
        [SerializeField] private HeistCompletedChannel completed;
        [SerializeField] private NotificationFeed feed;
        [SerializeField] private Notoriety notoriety;

        public void Configure(HeistCompletedChannel channel, NotificationFeed notifications, Notoriety bandNotoriety = null)
        {
            completed = channel; feed = notifications; notoriety = bandNotoriety;
        }

        private void OnEnable() { if (completed != null) completed.Completed += OnCompleted; }
        private void OnDisable() { if (completed != null) completed.Completed -= OnCompleted; }

        private void OnCompleted(int total, int bonus)
        {
            if (feed == null) return;
            string body = bonus > 0 ? $"La banda cobró ${total:N0}, con ${bonus:N0} de bono por golpe limpio." : $"La banda cobró ${total:N0}.";
            if (notoriety != null) body += Next();
            feed.Post("atraco-exitoso", "¡ATRACO EXITOSO!", body, Money, Seconds);
        }

        // El reducidor ya sumó este atraco a la notoriedad: qué cambia en el próximo.
        private string Next()
        {
            int level = notoriety.Level;
            if (level <= 0)
                return notoriety.HeistsToNext == 1 ? "\nUn atraco más sube la notoriedad." : $"\nFaltan {notoriety.HeistsToNext} atracos para subir la notoriedad.";
            string reto = $"\nNotoriedad {level}/{Notoriety.MaxLevel}: más policía (x{notoriety.OfficerScale:0.##})";
            if (notoriety.ExtraStars > 0) reto += $", +{notoriety.ExtraStars} estrella{(notoriety.ExtraStars > 1 ? "s" : "")} por golpe";
            return reto + $" y paga x{notoriety.RewardScale:0.##}.";
        }
    }
}
