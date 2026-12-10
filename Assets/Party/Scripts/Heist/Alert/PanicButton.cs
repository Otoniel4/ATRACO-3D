using Alarma.Core.Contracts;
using Alarma.Core.Events;
using UnityEngine;

namespace Alarma.Heist.Alert
{
    // Botón de pánico bajo el mostrador del banco. Si alguien encañona a un empleado, a los pocos segundos lo aprieta:
    // se encienden las luces rojas, suena la alarma, la policía recibe el aviso y llega directo con las estrellas del
    // local (banco: 4). Se evita si antes lo atan, lo aturden o lo matan. Con red, corre solo en el host.
    public sealed class PanicButton : MonoBehaviour, IRestockable
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor");
        private static readonly Color Off = new Color(.35f, .08f, .07f), On = new Color(1f, .15f, .1f);
        [SerializeField] private IntimidationChannel intimidations;
        [SerializeField] private CrimeReportChannel reports;
        [SerializeField] private WantedLevelChannel wanted;
        [SerializeField] private HeistPlace place;
        [SerializeField, Tooltip("Luces que se encienden al apretarlo (botones y baliza).")] private Renderer[] lamps = System.Array.Empty<Renderer>();
        [SerializeField, Tooltip("Radio del local (m) en que escucha a su personal.")] private float radius = 14f;
        [SerializeField, Min(0f), Tooltip("Segundos que tarda el empleado en apretarlo.")] private float pressSeconds = 2.5f;
        private GameObject victim;
        private float due = -1f;
        private MaterialPropertyBlock block;

        public bool Pressed { get; private set; }

        public void Configure(IntimidationChannel intimidationChannel, CrimeReportChannel crimeReports, WantedLevelChannel wantedLevel,
            Renderer[] alarmLamps, float shopRadius)
        {
            intimidations = intimidationChannel; reports = crimeReports; wanted = wantedLevel; lamps = alarmLamps; radius = shopRadius;
        }

        // El local robable (HeistPlace) da las estrellas: se busca en el banco que lo contiene.
        private void Awake()
        {
            if (place == null) place = GetComponentInParent<HeistPlace>();
            Light(false);
        }
        private void OnEnable() { if (intimidations != null) intimidations.Raised += OnIntimidation; }
        private void OnDisable() { if (intimidations != null) intimidations.Raised -= OnIntimidation; }

        private void OnIntimidation(Intimidation threat)
        {
            if (Pressed || due >= 0f || threat.Victim == null) return;
            Vector3 to = threat.Victim.transform.position - transform.position;
            if (Mathf.Abs(to.y) > 3f || new Vector2(to.x, to.z).sqrMagnitude > radius * radius) return;
            victim = threat.Victim;
            due = Time.time + pressSeconds;
        }

        private void Update()
        {
            if (due < 0f) return;
            // Atado, aturdido, muerto o desaparecido antes de alcanzar el botón: no llega a apretarlo.
            if (victim == null || !victim.activeInHierarchy || (victim.TryGetComponent(out IAbleToAct able) && !able.CanAct)) { due = -1f; victim = null; return; }
            if (Time.time < due) return;
            due = -1f;
            Press();
        }

        private void Press()
        {
            Pressed = true;
            Light(true);
            Vector3 at = victim.transform.position;
            GameSounds.Play(SoundCue.Alarm, at);
            reports?.Raise(at, victim, CrimeReportSource.Alarm);
            if (wanted != null && place != null && !wanted.Pardoned) wanted.RaiseHeist(place.Heat);
            victim = null;
        }

        private void Light(bool on)
        {
            block ??= new MaterialPropertyBlock();
            foreach (var lamp in lamps)
            {
                if (lamp == null) continue;
                lamp.GetPropertyBlock(block);
                block.SetColor(BaseColor, on ? On : Off);
                block.SetColor(Emission, on ? On * 3f : Color.black);
                lamp.SetPropertyBlock(block);
            }
        }

        public bool NeedsRestock => Pressed;
        public void Restock() { Pressed = false; due = -1f; victim = null; Light(false); }
    }
}
