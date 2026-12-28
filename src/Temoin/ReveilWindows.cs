using System.Windows.Interop;

namespace Temoin;

/// <summary>
/// Sortie de veille du PC, annoncée par Windows (WM_POWERBROADCAST) aux fenêtres de premier niveau :
/// celle-ci reste invisible. PBT_APMRESUMEAUTOMATIC vient à chaque réveil, même sans personne devant
/// l'écran, ce que SystemEvents.PowerModeChanged ne garantit pas.
/// </summary>
internal sealed class ReveilWindows : IDisposable
{
    private const int WM_POWERBROADCAST = 0x0218;
    private const int PBT_APMRESUMEAUTOMATIC = 0x12;
    private readonly HwndSource _source;

    public event Action? Reveille;

    public ReveilWindows()
    {
        // Pas HWND_MESSAGE, comme pour les raccourcis : ces fenêtres-là ne reçoivent pas les diffusions.
        _source = new HwndSource(new HwndSourceParameters("Témoin : réveil") { WindowStyle = 0, Width = 0, Height = 0 });
        _source.AddHook(Recevoir);
    }

    private nint Recevoir(nint hwnd, int message, nint wParam, nint lParam, ref bool traite)
    {
        if (message == WM_POWERBROADCAST && wParam == PBT_APMRESUMEAUTOMATIC) Reveille?.Invoke();
        return 0;
    }

    public void Dispose() => _source.Dispose();
}
