namespace Alarma.Vehicles
{
    // Un conductor automático que alguien saca de su carril por unos segundos (un choque lo empuja, una patrulla embiste):
    // mientras dure no maneja, solo hace rodar las ruedas a «rolling» m/s; al terminar vuelve solo a su carril.
    public interface IVehicleStun
    {
        void Stun(float seconds, float rolling);
    }
}
