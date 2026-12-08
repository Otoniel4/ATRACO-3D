namespace Alarma.UI.MainMenu
{
    // Código de sala para unirse online: seis letras o números (formato de Unity Relay), sin espacios y en mayúsculas.
    public static class JoinCode
    {
        public const int Length = 6;

        public static bool TryNormalize(string typed, out string code)
        {
            code = (typed ?? "").Trim().ToUpperInvariant();
            if (code.Length != Length) return false;
            foreach (char c in code)
                if (!(c >= 'A' && c <= 'Z' || c >= '0' && c <= '9')) return false;
            return true;
        }
    }
}
