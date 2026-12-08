using System;
using UnityEngine;
using Alarma.Core.Contracts;

namespace Alarma.Economy
{
    // Cuenta de la banda: un solo saldo que nunca queda negativo.
    public sealed class BandAccount : IBandAccount
    {
        public int Balance { get; private set; }
        public event Action<int> Changed;

        public BandAccount(int start = 0) => Balance = Mathf.Max(0, start);

        public void Deposit(int amount)
        {
            if (amount <= 0) return;
            Set(Balance + amount);
        }

        public bool TrySpend(int amount)
        {
            if (amount <= 0 || amount > Balance) return false;
            Set(Balance - amount);
            return true;
        }

        public int PayUpTo(int amount)
        {
            int paid = Mathf.Clamp(amount, 0, Balance);
            if (paid > 0) Set(Balance - paid);
            return paid;
        }

        private void Set(int value) { Balance = value; Changed?.Invoke(Balance); }
    }
}
