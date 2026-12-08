using Alarma.Core.Contracts;
using Alarma.Core.Sets;
using UnityEngine;

namespace Alarma.Heist.Loot
{
    // En cada local robable: cuando todos los jugadores llevan un rato lejos, repone lo que se robó o rompió y devuelve
    // el personal a sus puestos (IRestockable), para que el local se pueda robar otra vez. Nunca repone a la vista de un
    // jugador. Si el sector del local estuvo apagado por la distancia, se repone al volver a encenderse.
    public sealed class ShopRestock : MonoBehaviour
    {
        private const float CheckInterval = 1f;
        [SerializeField] private LootSettings settings;
        [SerializeField] private SuspectSet players;
        private IRestockable[] parts = System.Array.Empty<IRestockable>();
        private float lastNear, nextCheck;

        public void Configure(LootSettings lootSettings, SuspectSet set) { settings = lootSettings; players = set; }

        private void Awake()
        {
            parts = GetComponentsInChildren<IRestockable>(true); // también el personal oculto por su doble
            lastNear = Time.time;
        }

        // El sector se apagó con los jugadores lejos: si pasó el tiempo, se repone antes de que alguien llegue a verlo.
        private void OnEnable()
        {
            nextCheck = 0f;
            if (settings != null && Time.time - lastNear >= settings.RestockSeconds) RestockAll();
        }

        private void Update()
        {
            if (Time.time < nextCheck || settings == null || players == null) return;
            nextCheck = Time.time + CheckInterval;
            if (AnyoneNear()) { lastNear = Time.time; return; }
            if (Time.time - lastNear < settings.RestockSeconds) return;
            RestockAll();
        }

        private void RestockAll()
        {
            foreach (var part in parts) if (part != null && part.NeedsRestock) part.Restock();
            if (TryGetComponent(out HeistPlace place)) place.BeginNextHeist();
            lastNear = Time.time;
        }

        private bool AnyoneNear()
        {
            float range = settings.RestockDistance * settings.RestockDistance;
            foreach (var player in players.Items)
                if (player != null && (player.transform.position - transform.position).sqrMagnitude <= range) return true;
            return false;
        }
    }
}
