using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Aguante a los puñetazos: cada golpe suma y el total se recupera con el tiempo. Al llegar a «toughness» queda
    // noqueado y el conteo vuelve a cero. Así un guardia aguanta tres golpes seguidos pero no tres golpes en un minuto.
    [System.Serializable]
    public struct StrikeTally
    {
        private const float RecoverPerSecond = .35f;
        private float total, lastTime;

        public bool Hit(float force, float toughness)
        {
            float now = Time.time;
            total = Mathf.Max(0f, total - (now - lastTime) * RecoverPerSecond) + force;
            lastTime = now;
            if (total < toughness) return false;
            total = 0f;
            return true;
        }
    }
}
