using System.Windows.Interop;

namespace Temoin;

/// <summary>
/// Raccourci clavier valable partout, même en jeu (RegisterHotKey). Reçu par une fenêtre
/// message invisible : aucune boucle, rien ne tourne entre deux appuis.
/// </summary>
internal sealed class RaccourciGlobal : IDisposable
{
    private const int Id = 0x7E09;
    private readonly HwndSource _source;

    public bool Enregistre { get; }
    public event Action? Appuye;

    public RaccourciGlobal(uint modificateurs, uint touche)
    {
        _source = new HwndSource(new HwndSourceParameters("Témoin : raccourcis") { ParentWindow = new nint(-3), WindowStyle = 0 }); // HWND_MESSAGE
        _source.AddHook(Recevoir);
        Enregistre = Natif.RegisterHotKey(_source.Handle, Id, modificateurs | Natif.MOD_NOREPEAT, touche);
    }

    private nint Recevoir(nint hwnd, int message, nint wParam, nint lParam, ref bool traite)
    {
        if (message == Natif.WM_HOTKEY && wParam == Id)
        {
            traite = true;
            Appuye?.Invoke();
        }
        return 0;
    }

    public void Dispose()
    {
        Natif.UnregisterHotKey(_source.Handle, Id);
        _source.Dispose();
    }
}
