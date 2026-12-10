using UnityEngine;
using Alarma.Player.Masks;

namespace Alarma.UI.Hud
{
    // Avisa en el panel de avisos al ponerse o quitarse la máscara, y si la pidió sin tener ninguna.
    // Solo escucha los eventos de MaskWearer.
    public sealed class MaskNoticeView : MonoBehaviour
    {
        private const string Key = "mascara";
        private static readonly Color Tint = new Color(.95f, .76f, .3f);
        [SerializeField] private MaskWearer wearer;
        [SerializeField] private NotificationFeed feed;

        public void Configure(MaskWearer maskWearer, NotificationFeed notifications) { wearer = maskWearer; feed = notifications; }

        private void OnEnable()
        {
            if (wearer == null) return;
            wearer.Toggled += OnToggled;
            wearer.MissingMask += OnMissing;
        }

        private void OnDisable()
        {
            if (wearer == null) return;
            wearer.Toggled -= OnToggled;
            wearer.MissingMask -= OnMissing;
        }

        private void OnToggled(bool on)
        {
            if (feed == null) return;
            if (on) feed.Post(Key, "Máscara puesta", "No ven tu cara, pero en la calle la policía sospecha de alguien enmascarado.", Tint, 5f);
            else feed.Post(Key, "Máscara guardada", "Si la policía solo te vio con máscara, ahora te pierde el rastro más rápido.", Tint, 5f);
        }

        private void OnMissing()
        {
            if (feed != null) feed.Post(Key, "Sin máscara", "Compra una en la tienda de la guarida.", Tint, 4f);
        }
    }
}
