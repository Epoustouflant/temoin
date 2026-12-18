namespace Temoin.Coeur;

/// <summary>Bord de l'écran auquel le témoin est collé : ses coins de ce côté restent carrés.</summary>
public enum Bord { Aucun, Haut, Bas }

/// <summary>
/// Ancrage du témoin (0 à 1 sur chaque axe), et l'aimant qui le retient sur chaque axe
/// (0, 0,5 ou 1 ; null si la position est libre) pour tracer le guide. Tout en bas, il est collé
/// au bas de l'écran, sur la barre des tâches, au lieu du bas de la zone de travail (Y vaut 1).
/// </summary>
public readonly record struct Position(
    double X, double Y, double? AimantX = null, double? AimantY = null, bool ToutEnBas = false);

/// <summary>Position du témoin à l'écran à partir de son ancrage (0 à 1 sur chaque axe).</summary>
public static class Placement
{
    /// <summary>
    /// Coin haut gauche du témoin : l'ancrage 0 le colle au bord gauche (ou haut), 1 au bord
    /// droit (ou bas), 0,5 le centre. Le témoin reste toujours entier à l'écran.
    /// </summary>
    public static (double Gauche, double Haut) CoinHautGauche(
        double x, double y, double largeurEcran, double hauteurEcran, double largeur, double hauteur) =>
        (Math.Clamp(x, 0, 1) * Math.Max(0, largeurEcran - largeur),
         Math.Clamp(y, 0, 1) * Math.Max(0, hauteurEcran - hauteur));

    public static Bord BordColle(double y) => y <= 0 ? Bord.Haut : y >= 1 ? Bord.Bas : Bord.Aucun;

    /// <summary>Distance, en pixels, sous laquelle le témoin saute sur un aimant.</summary>
    public const double Seuil = 24;

    /// <summary>Position par défaut, et celle de la touche R : en haut au milieu.</summary>
    public static Position EnHaut => new(0.5, 0, 0.5, 0);

    /// <summary>
    /// Ancrage du témoin posé à ce coin haut gauche pendant le glisser : sur chaque axe il
    /// s'aimante au bord de départ, au milieu ou au bord d'arrivée s'il en est assez près, ce qui
    /// donne les coins, le milieu des bords et le centre. Il reste toujours entier à l'écran.
    /// S'il reste de l'écran sous la zone (la barre des tâches, haute de sousLaZone), une rangée
    /// d'aimants de plus le colle tout en bas, par-dessus la barre.
    /// </summary>
    public static Position Aimanter(
        double gauche, double haut, double largeurEcran, double hauteurEcran, double largeur, double hauteur,
        double sousLaZone = 0)
    {
        var (x, aimantX) = AimanterAxe(gauche, largeurEcran - largeur);
        var basEcran = hauteurEcran + sousLaZone - hauteur;
        if (sousLaZone > 0 && basEcran > 0 && haut >= basEcran - Seuil)
            return new Position(x, 1, aimantX, 1, ToutEnBas: true);
        var (y, aimantY) = AimanterAxe(haut, hauteurEcran - hauteur);
        return new Position(x, y, aimantX, aimantY);
    }

    private static (double Ancrage, double? Aimant) AimanterAxe(double debut, double libre)
    {
        if (libre <= 0) return (0.5, null);
        // Poussé contre un bord, il y reste collé.
        debut = Math.Clamp(debut, 0, libre);
        foreach (var aimant in new[] { 0, 0.5, 1 })
            if (Math.Abs(debut - aimant * libre) <= Seuil) return (aimant, aimant);
        return (debut / libre, null);
    }
}
