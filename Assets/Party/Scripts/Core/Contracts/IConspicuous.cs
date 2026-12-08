using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Quien lleva a la vista algo que delata un robo, además de un arma (la bolsa de botín). Cámaras y guardias lo ven.
    public interface IConspicuous
    {
        bool Conspicuous { get; }
    }

    // Una sola regla para todos los que vigilan: es sospechoso quien tiene el arma en la mano o lleva algo que delata.
    public static class Suspicious
    {
        private static readonly System.Collections.Generic.List<IConspicuous> Signs = new System.Collections.Generic.List<IConspicuous>(4);

        public static bool Looks(GameObject candidate)
        {
            var armed = candidate.GetComponent<IArmed>();
            if (armed != null && armed.WeaponDrawn) return true;
            // Puede haber varias cosas que lo delatan (la bolsa, estar robando): basta con una.
            candidate.GetComponents(Signs);
            foreach (var sign in Signs) if (sign.Conspicuous) return true;
            return false;
        }
    }
}
