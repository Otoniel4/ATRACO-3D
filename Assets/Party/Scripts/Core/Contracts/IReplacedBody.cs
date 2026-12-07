namespace Alarma.Core.Contracts
{
    // Cuerpo oculto mientras otro objeto actúa en su lugar (el doble de reacción de un civil). Mientras Replaced sea
    // true, la población no lo recicla: reaparece en otro lado recién cuando el reemplazo terminó (por ejemplo, cuando
    // desapareció su cadáver), y nunca hay dos copias de la misma persona a la vez.
    public interface IReplacedBody
    {
        bool Replaced { get; }
    }
}
