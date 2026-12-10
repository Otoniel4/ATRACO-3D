namespace Alarma.Core.Contracts
{
    // Si una persona todavía puede hacer algo por su cuenta (no está muerta, atada ni aturdida).
    public interface IAbleToAct
    {
        bool CanAct { get; }
    }
}
