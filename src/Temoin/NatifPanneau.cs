using System.IO;
using System.Runtime.InteropServices;

namespace Temoin;

/// <summary>Appels Windows du panneau complet et des alertes.</summary>
internal static partial class Natif
{
    public const int WM_HOTKEY = 0x0312;
    public const uint MOD_ALT = 0x1;
    public const uint MOD_NOREPEAT = 0x4000;
    public const uint VK_Z = 0x5A;

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint touche);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnregisterHotKey(nint hwnd, int id);

    [LibraryImport("user32.dll")]
    public static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindow(nint hwnd);

    [LibraryImport("user32.dll")]
    public static partial uint GetWindowThreadProcessId(nint hwnd, out uint pid);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW")]
    private static unsafe partial int GetWindowText(nint hwnd, char* texte, int max);

    [LibraryImport("kernel32.dll")]
    private static partial nint OpenProcess(uint acces, [MarshalAs(UnmanagedType.Bool)] bool heriter, uint pid);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool QueryFullProcessImageName(nint processus, uint options, char* nom, ref uint taille);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint h);

    [LibraryImport("kernel32.dll", EntryPoint = "GetDiskFreeSpaceExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetDiskFreeSpaceEx(string dossier, out ulong libresPourMoi, out ulong total, out ulong libres);

    /// <summary>Exécutable et titre d'une fenêtre, comme le script OBS les lit.</summary>
    public static unsafe (string Exe, string Titre) InfosFenetre(nint hwnd)
    {
        if (hwnd == 0) return ("", "");
        var tampon = stackalloc char[512];
        var titre = new string(tampon, 0, Math.Max(0, GetWindowText(hwnd, tampon, 512)));
        GetWindowThreadProcessId(hwnd, out var pid);
        var exe = "";
        var h = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
        if (h != 0)
        {
            var nom = stackalloc char[1024];
            var taille = 1024u;
            if (QueryFullProcessImageName(h, 0, nom, ref taille)) exe = Path.GetFileName(new string(nom, 0, (int)taille));
            CloseHandle(h);
        }
        return (exe, titre);
    }

    /// <summary>Place libre pour l'utilisateur, ou null et le code d'erreur Windows si le dossier est injoignable.</summary>
    public static (long? Libres, int Erreur) PlaceLibre(string dossier) =>
        GetDiskFreeSpaceEx(dossier.EndsWith('\\') ? dossier : dossier + "\\", out var libres, out _, out _)
            ? ((long)libres, 0) : (null, Marshal.GetLastPInvokeError());

    // Flou derrière la fenêtre (API non documentée mais stable depuis Windows 10).
    private enum Accent { Desactive = 0, FlouDerriere = 3 }

    [StructLayout(LayoutKind.Sequential)]
    private struct EtatAccent
    {
        public Accent Etat;
        public int Drapeaux;
        public uint Couleur;
        public int Animation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DonneesComposition
    {
        public int Attribut;
        public nint Donnees;
        public int Taille;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(nint hwnd, ref DonneesComposition donnees);

    /// <summary>Floute ce qui est derrière la fenêtre (le jeu, derrière le panneau).</summary>
    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteObject(nint objet);

    public static void FlouterDerriere(nint hwnd)
    {
        var accent = new EtatAccent { Etat = Accent.FlouDerriere };
        var taille = Marshal.SizeOf(accent);
        var ptr = Marshal.AllocHGlobal(taille);
        try
        {
            Marshal.StructureToPtr(accent, ptr, false);
            var donnees = new DonneesComposition { Attribut = 19, Donnees = ptr, Taille = taille }; // WCA_ACCENT_POLICY
            SetWindowCompositionAttribute(hwnd, ref donnees);
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }
}
