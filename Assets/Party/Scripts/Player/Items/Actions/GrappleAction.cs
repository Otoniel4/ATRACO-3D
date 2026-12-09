using UnityEngine;

namespace Alarma.Player.Items
{
    // Gancho para azoteas: busca, hacia donde se apunta, el borde de un techo o azotea al que se pueda subir (piso casi
    // plano, más alto que el jugador y con lugar para pararse). Si lo encuentra, lanza la cuerda y pide subir al usuario
    // hasta ahí (ItemActionContext.Climb); quien mueve al jugador hace el recorrido. Sin borde no empieza la animación.
    [CreateAssetMenu(menuName = "Alarma/Inventario/Acción: gancho", fileName = "Action_Grapple")]
    public sealed class GrappleAction : ItemAction
    {
        private const int Solids = ~((1 << 28) | (1 << 29) | (1 << 30) | (1 << 31)); // sin autos, personas ni interfaz
        private const float MinRise = 1.2f, Headroom = 1.7f, Radius = .26f, Inset = .6f;
        [SerializeField, Min(2f), Tooltip("Hasta dónde llega el gancho, en metros.")] private float range = 18f;
        [SerializeField] private string nothingMessage = "No hay dónde enganchar el gancho";
        private Pose ledge;

        public void Configure(float reach, string emptyMessage) { range = reach; nothingMessage = emptyMessage; }
        private Vector3 hook;

        public override bool CanBegin(ItemActionContext context)
        {
            if (FindLedge(context, out ledge, out hook)) return true;
            context.Feedback?.Invoke(nothingMessage);
            return false;
        }

        public override void Trigger(ItemActionContext context)
        {
            if (!FindLedge(context, out ledge, out hook)) { context.Feedback?.Invoke(nothingMessage); return; }
            ItemEffects.Tracer(context.Model.position, hook, new Color(.69f, .54f, .35f), .015f, 1.2f);
            context.Climb?.Invoke(ledge);
            Alarma.Core.Events.GameSounds.Play(Alarma.Core.Events.SoundCue.Grapple, context.User.transform.position);
        }

        // El punto donde pararse arriba: si se apunta a una pared, se busca el techo justo detrás de su borde.
        private bool FindLedge(ItemActionContext context, out Pose standAt, out Vector3 anchor)
        {
            standAt = default; anchor = default;
            if (!Physics.Raycast(context.Aim, out var hit, range + 6f, Solids, QueryTriggerInteraction.Ignore)) return false;
            Vector3 feet = context.User.transform.position;
            if (Vector3.Distance(hit.point, feet) > range) return false;
            Vector3 top = hit.point;
            if (hit.normal.y < .7f)
            {
                Vector3 inward = -Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                Vector3 probe = hit.point + inward * Inset + Vector3.up * 4f;
                if (!Physics.Raycast(probe, Vector3.down, out var roof, 4.5f, Solids, QueryTriggerInteraction.Ignore) || roof.normal.y < .7f) return false;
                top = roof.point;
            }
            if (top.y < feet.y + MinRise) return false;
            Vector3 low = top + Vector3.up * (Radius + .05f), high = top + Vector3.up * (Headroom - Radius);
            if (Physics.CheckCapsule(low, high, Radius, Solids, QueryTriggerInteraction.Ignore)) return false;
            Vector3 facing = Vector3.ProjectOnPlane(top - feet, Vector3.up);
            standAt = new Pose(top, facing.sqrMagnitude > .01f ? Quaternion.LookRotation(facing) : context.User.transform.rotation);
            anchor = top;
            return true;
        }
    }
}
