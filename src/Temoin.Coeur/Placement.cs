namespace Temoin.Coeur;

/// <summary>Bord de l'écran auquel le témoin est collé : ses coins de ce côté restent carrés.</summary>
public enum Bord { Aucun, Haut, Bas }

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
}
