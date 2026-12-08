using System;

namespace Alarma.Core.Contracts
{
    // Dinero compartido de la banda (GDD 7). Con red, lo decide solo el host.
    public interface IBandAccount
    {
        int Balance { get; }
        event Action<int> Changed;
        void Deposit(int amount);
        // Cobra todo o nada: false si no alcanza.
        bool TrySpend(int amount);
        // Cobra lo que alcance (la fianza, sin deuda) y devuelve lo cobrado.
        int PayUpTo(int amount);
    }
}
