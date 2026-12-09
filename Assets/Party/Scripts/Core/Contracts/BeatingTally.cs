namespace Alarma.Core.Contracts
{
    // Golpes acumulados que no se recuperan: muchos puñetazos matan. Tirado en el piso, cada golpe vale el doble.
    // «lethal» se mide en la misma fuerza que manda el golpe (un jab ≈ 0,8; un cross ≈ 1,1).
    public struct BeatingTally
    {
        private float taken;

        public bool Hit(float force, float lethal, bool down)
        {
            taken += down ? force * 2f : force;
            return taken >= lethal;
        }

        public void Reset() => taken = 0f;
    }
}
