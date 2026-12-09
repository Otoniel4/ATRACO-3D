using UnityEngine;

namespace Alarma.Core.Sensing
{
    // Línea de vista que no se corta con la carrocería que rodea al objetivo: a alguien sentado en un auto se lo ve por
    // los vidrios aunque la caja de colisión del auto lo envuelva. Un collider cuenta como «envoltorio» si el objetivo
    // está adentro o a menos de Shell metros (el pecho de quien maneja queda justo bajo el techo).
    public static class SightLine
    {
        private const float Shell = .35f;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        public static bool Clear(Vector3 from, Vector3 to, int mask)
        {
            Vector3 gap = to - from;
            float distance = gap.magnitude;
            if (distance < .001f) return true;
            if (SmokeScreens.Blocks(from, to)) return false; // el humo tapa aunque no haya paredes
            int count = Physics.RaycastNonAlloc(from, gap / distance, Hits, distance, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Encloses(Hits[i].collider, to)) return false;
            return true;
        }

        // ¿«shell» envuelve a «target»? Solo cajas, esferas, cápsulas y mallas convexas (las paredes de malla siempre tapan).
        public static bool Encloses(Collider shell, Vector3 target)
        {
            if (shell == null || shell is MeshCollider { convex: false } || shell is TerrainCollider) return false;
            return (shell.ClosestPoint(target) - target).sqrMagnitude <= Shell * Shell;
        }
    }
}
