using UnityEngine;

namespace Alarma.Core.Contracts
{
    // Lugar cerrado del que no sale el ruido (la guarida de la banda): un disparo hecho adentro solo lo oye quien esté
    // adentro. Lo busca el canal de ruido en el punto del ruido (con un collider disparador que lo encierre).
    public interface ISoundproofArea
    {
        bool Contains(Vector3 point);
    }
}
