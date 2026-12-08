namespace Alarma.Core.Contracts
{
    // Algo de un local que vuelve a su estado inicial cuando nadie lo ve por un rato: el botín se repone y el personal
    // vuelve a su puesto, para poder robar el local otra vez más tarde.
    public interface IRestockable
    {
        bool NeedsRestock { get; }
        void Restock();
    }
}
