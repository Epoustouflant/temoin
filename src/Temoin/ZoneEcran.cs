using System.Windows;

namespace Temoin;

/// <summary>
/// Zone où vivent le témoin et le bandeau : l'écran principal sans la barre des tâches, ou
/// jusqu'au bas de l'écran quand le témoin est collé tout en bas, par-dessus la barre.
/// </summary>
internal static class ZoneEcran
{
    public static Rect De(bool toutEnBas)
    {
        var zone = SystemParameters.WorkArea;
        if (toutEnBas) zone.Height += SousLaZone;
        return zone;
    }

    /// <summary>Hauteur de l'écran sous la zone de travail : la barre des tâches quand elle est en bas.</summary>
    public static double SousLaZone =>
        Math.Max(0, SystemParameters.PrimaryScreenHeight - SystemParameters.WorkArea.Bottom);
}
