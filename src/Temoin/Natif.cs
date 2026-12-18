using System.Runtime.InteropServices;

namespace Temoin;

internal static partial class Natif
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TRANSPARENT = 0x20;
    private const long WS_EX_TOOLWINDOW = 0x80;
    private const long WS_EX_LAYERED = 0x80000;
    private const long WS_EX_NOACTIVATE = 0x08000000;

    private static readonly nint HWND_TOPMOST = -1;
    private const uint SWP_NOSIZE = 0x1;
    private const uint SWP_NOMOVE = 0x2;
    private const uint SWP_NOACTIVATE = 0x10;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint hwnd, nint apres, int x, int y, int cx, int cy, uint options);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(nint hwnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static partial nint SetWindowLongPtr(nint hwnd, int index, nint valeur);

    /// <summary>
    /// Clics traversants, jamais de focus, absente d'Alt+Tab : le jeu garde la main.
    /// </summary>
    public static void RendreTraversante(nint hwnd)
    {
        var style = (long)GetWindowLongPtr(hwnd, GWL_EXSTYLE);
        style |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, (nint)style);
    }

    /// <summary>Remonte la fenêtre en tête des fenêtres toujours au-dessus, sans l'activer.</summary>
    public static void MettreAuDessus(nint hwnd) =>
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;

    public delegate void RappelEvenement(nint crochet, uint evenement, nint hwnd, int objet, int enfant,
        uint fil, uint instant);

    [LibraryImport("user32.dll")]
    private static partial nint SetWinEventHook(uint min, uint max, nint module, RappelEvenement rappel,
        uint processus, uint fil, uint options);

    /// <summary>
    /// Appelle <paramref name="rappel"/> à chaque changement de fenêtre au premier plan, sur le fil
    /// qui l'enregistre (il faut une boucle de messages). Garder le délégué en vie.
    /// </summary>
    public static nint SuivrePremierPlan(RappelEvenement rappel) =>
        SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, rappel, 0, 0, WINEVENT_OUTOFCONTEXT);
}
