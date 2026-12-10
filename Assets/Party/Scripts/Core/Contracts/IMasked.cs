namespace Alarma.Core.Contracts
{
    // Quien puede taparse la cara. La policía lo usa para saber si vio la cara del sospechoso o solo una máscara.
    public interface IMasked
    {
        bool Masked { get; }
    }
}
