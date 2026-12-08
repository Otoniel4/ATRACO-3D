using UnityEngine;
using Alarma.AI.CityLife;
using Alarma.Core.Events;

namespace Alarma.AI.Reactions
{
    // Personal de un local (IShopWorker) tranquilo en su puesto: si una cámara cercana ve el delito, a los pocos segundos
    // activa la alarma silenciosa y la policía recibe el aviso (CrimeReportChannel, fuente Alarm). Si antes se asusta,
    // lo reemplaza su doble de reacción y este componente se apaga con el original: el doble llama por su cuenta si puede.
    // En los civiles que no trabajan en un local no hace nada. Con red, corre solo en el host.
    public sealed class StaffAlarm : MonoBehaviour
    {
        [SerializeField] private CameraSightingChannel sightings;
        [SerializeField] private CrimeReportChannel reports;
        [SerializeField, Tooltip("Hasta qué distancia de la cámara (m) la vigila este empleado.")] private float reach = 25f;
        [SerializeField, Tooltip("Segundos que tarda en ver la imagen y apretar la alarma.")] private float seconds = 4f;
        private float due = -1f;
        private Vector3 suspect;

        public void Configure(CameraSightingChannel cameras, CrimeReportChannel crimeReports) { sightings = cameras; reports = crimeReports; }

        private void OnEnable() { due = -1f; if (sightings != null) sightings.Raised += OnSighting; }
        private void OnDisable() { due = -1f; if (sightings != null) sightings.Raised -= OnSighting; }

        private void OnSighting(CameraSighting sighting)
        {
            if (due >= 0f || GetComponent<IShopWorker>() == null) return;
            if ((sighting.Camera - transform.position).sqrMagnitude > reach * reach) return;
            suspect = sighting.Suspect;
            due = Time.time + seconds;
        }

        private void Update()
        {
            if (due < 0f || Time.time < due) return;
            due = -1f;
            if (sightings.TryAnswer(suspect) && reports != null) reports.Raise(suspect, gameObject, CrimeReportSource.Alarm);
        }
    }
}
