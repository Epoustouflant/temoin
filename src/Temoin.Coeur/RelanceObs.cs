namespace Temoin.Coeur;

/// <summary>L'OBS de Léo vu comme un programme : fermé et relancé par Windows, pas par obs-websocket.</summary>
public interface IProcessusObs
{
    bool EnMarche { get; }
    /// <summary>Le raccourci qui lance OBS avec son tampon existe.</summary>
    bool PeutRelancer { get; }
    /// <summary>Demande à OBS de se fermer comme par sa croix, jamais de force : un OBS tué laisse
    /// .sentinel\run_* et ouvre « Détection d'un crash » au lancement suivant.</summary>
    void DemanderFermeture();
    void Lancer();
}

/// <summary>
/// Remet OBS d'aplomb après une veille du PC. OBS y survit, mais comble la veille par des images
/// noires, la compte en images perdues et garde un son en retard : on le ferme proprement, on le
/// relance, et le compteur d'images perdues repart de zéro. Le tampon d'avant la veille est perdu.
/// À appeler sur le fil de l'interface.
/// </summary>
public sealed class RelanceObs(LiaisonObs liaison, IProcessusObs processus, Action<string> noter)
{
    private bool _encore;

    /// <summary>Le temps que l'écran et la carte graphique reviennent.</summary>
    public TimeSpan Repos { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan DelaiLiaison { get; init; } = TimeSpan.FromSeconds(20);
    public TimeSpan DelaiArretTampon { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan DelaiFermeture { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan DelaiLancement { get; init; } = TimeSpan.FromSeconds(60);
    public TimeSpan Pas { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Relance en cours : un replay arrêté est alors normal.</summary>
    public bool EnCours { get; private set; }
    /// <summary><see cref="EnCours"/> a changé.</summary>
    public event Action? Change;

    /// <summary>Le PC sort de veille. Un second réveil pendant la relance la fait recommencer ensuite.</summary>
    public async Task Reveil(CancellationToken arret)
    {
        _encore = true;
        if (EnCours) return;
        EnCours = true;
        liaison.SuspendrePertes();
        Change?.Invoke();
        try
        {
            while (_encore)
            {
                _encore = false;
                await Task.Delay(Repos, arret);
                noter(await Relancer(arret));
            }
        }
        catch (OperationCanceledException)
        {
            // Témoin se ferme.
        }
        finally
        {
            EnCours = false;
            liaison.ReprendrePertes();
            Change?.Invoke();
        }
    }

    /// <summary>Rend ce qui s'est passé, pour le journal.</summary>
    private async Task<string> Relancer(CancellationToken arret)
    {
        if (!processus.EnMarche) return "OBS n'était pas lancé : rien à faire";
        if (!await Attendre(() => liaison.Suivi.Etat != EtatObs.Deconnecte, DelaiLiaison, arret))
            return "OBS ne répond pas : laissé tel quel";
        // Fermer OBS couperait un enregistrement ou un direct.
        if (await liaison.AutreSortieActive(arret) is not false)
            return "enregistrement ou direct en cours, ou état inconnu : OBS laissé tel quel";

        // Tampon en marche, OBS demanderait confirmation avant de se fermer.
        await liaison.ArreterTampon(arret);
        // Pas l'état affiché : il n'annonce un arrêt qu'après SuiviObs.DelaiRelance.
        if (!await Attendre(() => !liaison.Suivi.Tampon.Actif, DelaiArretTampon, arret))
            return "le tampon ne s'arrête pas : OBS laissé tel quel";
        if (!processus.PeutRelancer)
        {
            await liaison.DemarrerTampon(arret);
            return "raccourci d'OBS introuvable : seul le tampon est relancé";
        }

        processus.DemanderFermeture();
        if (!await Attendre(() => !processus.EnMarche, DelaiFermeture, arret))
        {
            await liaison.DemarrerTampon(arret);
            return "OBS ne se ferme pas : seul le tampon est relancé";
        }
        // La liaison peut mettre un instant à voir qu'OBS est parti.
        await Attendre(() => liaison.Suivi.Etat == EtatObs.Deconnecte, DelaiLiaison, arret);

        processus.Lancer();
        if (!await Attendre(() => liaison.Suivi.Etat != EtatObs.Deconnecte, DelaiLancement, arret))
            return "OBS relancé, mais injoignable";
        if (await Attendre(() => liaison.Suivi.Etat == EtatObs.Enregistre, DelaiArretTampon, arret))
            return "OBS relancé, tampon reparti";
        await liaison.DemarrerTampon(arret);
        return await Attendre(() => liaison.Suivi.Etat == EtatObs.Enregistre, DelaiArretTampon, arret)
            ? "OBS relancé, tampon reparti au second essai"
            : "OBS relancé, mais son tampon ne démarre pas";
    }

    private async Task<bool> Attendre(Func<bool> condition, TimeSpan delai, CancellationToken arret)
    {
        var limite = DateTimeOffset.Now + delai;
        while (!condition())
        {
            if (DateTimeOffset.Now >= limite) return false;
            await Task.Delay(Pas, arret);
        }
        return true;
    }
}
