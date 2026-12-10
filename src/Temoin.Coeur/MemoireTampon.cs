namespace Temoin.Coeur;

/// <summary>
/// Mémoire vive prise par le tampon de relecture. OBS ne la donne pas (outputBytes reste à 0 pour
/// le tampon) : elle s'estime par le débit de l'encodeur et la durée en mémoire, plafonnée par la
/// limite réglée dans OBS (RecRBSize, en Mo).
/// </summary>
public sealed record MemoireTampon(int DebitKbps, int LimiteMo)
{
    private long Limite => LimiteMo * 1024L * 1024;

    public long Estimer(TimeSpan enMemoire)
    {
        var octets = (long)(DebitKbps * 1000L * enMemoire.TotalSeconds / 8);
        return LimiteMo > 0 ? Math.Min(octets, Limite) : octets;
    }

    public string Texte(TimeSpan enMemoire) =>
        DebitKbps <= 0
            ? $"{Format.Taille(Limite)} au plus"
            : $"{Format.Taille(Estimer(enMemoire))} sur {Format.Taille(Limite)}";
}
