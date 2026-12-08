using UnityEngine;

namespace Alarma.Economy
{
    // Volumen dentro de la guarida: al entrar el jugador (capa 30) se guarda el progreso de la banda.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class HideoutSaveZone : MonoBehaviour
    {
        private const int PlayerLayer = 30;
        [SerializeField] private BandEconomy band;

        public void Configure(BandEconomy economy, Vector3 size)
        {
            band = economy;
            var box = GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (band != null && other.gameObject.layer == PlayerLayer) band.SaveNow();
        }
    }
}
