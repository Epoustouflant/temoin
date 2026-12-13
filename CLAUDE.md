# Témoin : règles du code

- Tout en français : interface, commentaires, messages de commit, noms de fonctions et de variables
  quand c'est naturel.
- Interface : textes courts, au ton de l'app (« Clip enregistré », « Serveur injoignable »). Une
  erreur dit ce qui se passe et quoi faire. Les maquettes de `docs/maquette/` font référence ; un écart
  se valide avec Léo par une nouvelle planche.
- L'overlay ne doit jamais gêner le jeu : pas de vol du focus, clics traversants hors panneau,
  consommation CPU et GPU négligeable (pas de boucle de rendu continue ; redessiner sur événement).
- Rien ne sort du PC : connexion à obs-websocket sur `localhost` seulement, pas de télémétrie ni
  d'appel réseau hors du partage des clips et de la mise à jour.
- Décision du 2026-12-10 (Léo) : la vérification de mise à jour est le seul appel réseau permis.
  Une requête par jour (et à la demande) à l'API publique de GitHub, sans authentification (le dépôt
  est public), et l'exe téléchargé seulement quand Léo choisit de l'installer.
- `obs/` est la source du script OBS : le modifier ici, puis le recopier dans
  `%APPDATA%\obs-studio\scripts\` sur le PC.
- Tests automatiques pour la logique (nom du jeu, état, formatage) ; l'affichage se vérifie sur le PC
  par une capture d'écran.
- Commits petits, message à l'impératif qui dit ce qui change.

## Essayer l'app sur le PC : une place, une file d'attente

Un seul fil essaie une app sur le PC à la fois (overlay, Alt+F10, raccourcis, captures). La place
est commune à Témoin et Vitrine : un clavier et un écran pour les deux.
Avant d'essayer l'app sur le PC, prends la place ; libère-la à la fin, même en cas d'échec.

- Script : `%USERPROFILE%\Temoin-essais\place-pc.ps1` (source `outils/place-pc.ps1` ; s'il manque
  sur le PC ou diffère du dépôt, le recopier par `mcp__pc__copier_vers_pc`). Par `mcp__pc__powershell` :
  - `& "$env:USERPROFILE\Temoin-essais\place-pc.ps1" prendre <fil>` : prend la place, ou attend
    son tour jusqu'à 90 s. Sortie « Pas encore ton tour » (code 2) : relancer la même commande (ou
    `-Attente 550` avec `delai_s` 600), sans rien lancer sur le PC en attendant.
  - `... liberer <fil>` : arrête la copie d'essai du fil (par son chemin), efface
    `%USERPROFILE%\Temoin-<fil>` et les clips apparus dans `C:\GeForceVideos\Desktop` depuis que le
    fil tient la place, puis rend la place.
  - `... etat` : qui tient la place, depuis quand, qui attend ; journal dans
    `%USERPROFILE%\Vitrine-essais\journal.txt` (état et verrou partagés avec le script de Vitrine).
- Prendre la place juste avant de copier l'exe sur le PC (construire avant), et la relancer
  (`prendre`) au moins toutes les 20 min pendant un long essai : une place non prolongée est
  reprise par le fil suivant, qui arrête et efface la copie du fil en retard.
- Conventions de la copie d'essai, que `liberer` nettoie : exe publié avec le verrou
  `Local\Temoin-<fil>-essai` (jamais commité) dans `%USERPROFILE%\Temoin-<fil>\`. L'exe installé
  et `%APPDATA%\Temoin` ne sont jamais touchés.
- Un geste à demander à Léo se fait place tenue ; libérer après sa réponse.
