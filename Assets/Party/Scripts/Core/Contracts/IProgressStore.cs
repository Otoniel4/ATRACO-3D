namespace Alarma.Core.Contracts
{
    // Dónde vive el guardado de la banda (archivo local ahora; Cloud Save en Task 31). Solo mueve texto JSON.
    public interface IProgressStore
    {
        bool TryLoad(out string json);
        void Save(string json);
        void Delete();
    }
}
