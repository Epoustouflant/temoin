using System.Runtime.InteropServices;

namespace Temoin;

/// <summary>Appels Windows pour fermer OBS proprement.</summary>
internal static partial class Natif
{
    private const uint WM_CLOSE = 0x0010;
    private const uint GW_OWNER = 4;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool EnumWindows(delegate* unmanaged<nint, nint, int> rappel, nint parametre);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindow(nint hwnd, uint lien);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint hwnd, uint message, nint wParam, nint lParam);

    [UnmanagedCallersOnly]
    private static int Ajouter(nint hwnd, nint liste)
    {
        ((List<nint>)GCHandle.FromIntPtr(liste).Target!).Add(hwnd);
        return 1;
    }

    /// <summary>
    /// Ferme la fenêtre principale d'OBS, cachée quand il vit dans la zone de notification
    /// (Process.CloseMainWindow ne la voit pas alors) : sans propriétaire, titrée « OBS 33.0.3 - … ».
    /// </summary>
    public static unsafe void FermerFenetrePrincipaleObs(uint pid)
    {
        var fenetres = new List<nint>();
        var poignee = GCHandle.Alloc(fenetres);
        try { EnumWindows(&Ajouter, GCHandle.ToIntPtr(poignee)); }
        finally { poignee.Free(); }
        foreach (var hwnd in fenetres)
        {
            GetWindowThreadProcessId(hwnd, out var proprietaire);
            if (proprietaire != pid || GetWindow(hwnd, GW_OWNER) != 0) continue;
            if (InfosFenetre(hwnd).Titre.StartsWith("OBS ", StringComparison.Ordinal)) PostMessage(hwnd, WM_CLOSE, 0, 0);
        }
    }
}
