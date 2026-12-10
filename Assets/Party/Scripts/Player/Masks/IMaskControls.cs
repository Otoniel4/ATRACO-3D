namespace Alarma.Player.Masks
{
    // Tecla para ponerse o quitarse la máscara (Q en la prueba).
    public interface IMaskControls
    {
        bool Active { get; }
        bool MaskPressed { get; }
    }
}
