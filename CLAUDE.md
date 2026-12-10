# Témoin : règles du code

- Tout en français : interface, commentaires, messages de commit, noms de fonctions et de variables
  quand c'est naturel.
- Interface : textes courts, au ton de l'app (« Clip enregistré », « Serveur injoignable »). Une
  erreur dit ce qui se passe et quoi faire. Les maquettes de `docs/maquette/` font référence ; un écart
  se valide avec Léo par une nouvelle planche.
- L'overlay ne doit jamais gêner le jeu : pas de vol du focus, clics traversants hors panneau,
  consommation CPU et GPU négligeable (pas de boucle de rendu continue ; redessiner sur événement).
- Rien ne sort du PC : connexion à obs-websocket sur `localhost` seulement, pas de télémétrie ni
  d'appel réseau hors du partage des clips et de la mise à jour (api.github.com : une vérification
  par jour, l'exe téléchargé seulement quand Léo l'installe).
- `obs/` est la source du script OBS : le modifier ici, puis le recopier dans
  `%APPDATA%\obs-studio\scripts\` sur le PC.
- Tests automatiques pour la logique (nom du jeu, état, formatage) ; l'affichage se vérifie sur le PC
  par une capture d'écran.
- Commits petits, message à l'impératif qui dit ce qui change.
