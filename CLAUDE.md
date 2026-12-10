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
