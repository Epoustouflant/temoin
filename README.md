# Témoin

Overlay Windows du replay instantané d'OBS sur le PC fixe de Léo : un témoin discret par-dessus le
jeu, la confirmation de chaque clip, et un panneau complet. Remplace l'overlay de ShadowPlay, sans
rien envoyer hors de la maison.

## Ce qui existe déjà (dossier `obs/`)

OBS Studio tourne sur le PC avec le tampon de relecture (20 min, NVENC HEVC 1440p60, 15 Mbit/s).
`obs/replay_par_jeu.lua` est chargé dans OBS : **Alt+F10** sauvegarde le tampon et range le clip
comme ShadowPlay, dans `C:\GeForceVideos\<Jeu>\<Jeu> AAAA.MM.JJ - HH.MM.SS.DVR.mp4`.
`C:\GeForceVideos` est un lien vers le partage Samba de leo-server
(`/storage/Médias/Audiovisuel/Autres vidéos/GeForce`). Le nom du jeu vient de l'exécutable capté
par la source `Jeu` d'OBS, traduit par `obs/jeux.txt`.

Sur le PC, les deux fichiers sont dans `%APPDATA%\obs-studio\scripts\`. Cette copie fait foi :
toute modification passe par le dépôt, puis est recopiée sur le PC (et OBS relancé, ou le script
rechargé dans Outils > Scripts).

Pour l'overlay, le script annonce chaque clip dans `clip-en-cours.txt`, à côté de lui (OBS ne
signale ni le début d'une sauvegarde ni le dossier du jeu) : `quand` et `jeu` dès Alt+F10, puis
`source` (fichier écrit par OBS) et `fichier` (sa place une fois rangé), ou `erreur` (`tampon
arrêté`, `rangement`).

## L'overlay à construire

Maquettes : `docs/maquette/` (captures PNG, et `maquette.html` qui les produit ; la police
Bahnschrift de Windows n'est pas versionnée).

1. **Témoin permanent**, en trois affichages au choix :
   - *Détaillé* (`temoinA.png`) : encoche collée à un bord, point rouge, durée en mémoire
     (`18:42`, jusqu'à 20:00) avec une ligne qui se remplit, icône du micro.
   - *Minimal* (`temoinB.png`) : un point rouge seul.
   - *Masqué*.
   - Micro coupé sur le casque : icône barrée en orange, sans texte (décidé le 2026-12-10 ;
     `temoinAmuet.png` montre encore le mot « silencieux »).
2. **Placer le témoin** (`placement.png`), par « Placer le témoin… » dans le menu de l'icône : on le
   fait glisser n'importe où (un clic ailleurs l'y amène) dans la zone de travail, au-dessus de la barre des tâches ; à moins de 24 px, il s'aimante aux
   coins, au milieu des bords et au centre, axe par axe, si bien qu'il reste collé à un bord le long
   duquel on le fait glisser. Un guide vert montre l'aimant pris. Entrée valide, Échap ou quitter la
   fenêtre annule, R le remet en haut. Position et affichage retenus entre deux lancements.
3. **Après Alt+F10** : bandeau d'envoi vers le serveur avec avancement (`clipcours.png`), puis « Clip
   enregistré » avec miniature, durée, taille et dossier du jeu (`clip.png`), 4 s. Le bandeau prend
   la place du témoin. Miniature : capture de la scène d'OBS à Alt+F10 ; avancement : taille du
   fichier sur le partage face aux octets déjà donnés par le tampon. En orange : « Pas de clip »
   (replay arrêté), « Clip enregistré, pas rangé », « Clip non enregistré » (envoi bloqué 1 min).
4. **Panneau complet** (Alt+F9, `panneau2.png`) : au centre, jeu assombri et flouté derrière, souris
   active tant qu'il est ouvert. Jeu détecté, tampon en mémoire, niveau du micro, images perdues,
   serveur joignable et place libre, RAM du tampon ; réglages du témoin (affichage, position) ; 5
   derniers clips ; bouton pour ouvrir le dossier des clips.
   Alt+F9, Échap, un clic hors du panneau ou Alt+Tab le ferment ; la main revient au jeu. Jeu : nom
   de jeux.txt, comme le script OBS (« détecté par la capture de jeu » si la source `Jeu` capte une
   image, sinon fenêtre au premier plan si c'est un jeu connu, sinon « Desktop »). Mémoire vive :
   estimée par le débit du profil OBS (obs-websocket ne la donne pas), sur la limite `RecRBSize`.
5. **Alertes** (`alertes.png`), seulement quand quelque chose cloche : serveur injoignable (clips
   impossibles), images perdues (encodeur qui ne suit pas), replay arrêté (OBS fermé).
   Chacune s'affiche 10 s quand le problème apparaît et ne revient que s'il disparaît puis
   réapparaît. Images perdues : au moins 1 % sur 5 min (après 1 min d'observation). Replay arrêté :
   seulement s'il tournait, ou si OBS n'enregistre toujours pas une minute après le lancement.
   Serveur : `C:\GeForceVideos` vérifié toutes les 30 s (5 s pour répondre).

## Construire et tester

Depuis leo-server (SDK .NET 10 dans `~/.dotnet`, sans root) :

```sh
dotnet test                                    # logique : src/Temoin.Coeur, tests/
dotnet publish src/Temoin -c Release -o publi  # publi/Temoin.exe pour le PC (.NET Desktop 10 requis)
```

- `src/Temoin.Coeur` : logique sans interface (protocole et liaison obs-websocket, tampon, micro,
  réglages, formatage, placement), testée sous Linux, y compris contre un faux OBS local.
- `src/Temoin` : app WPF Windows (fenêtre du témoin, bandeau du clip, icône de la zone de
  notification).
- Sur le PC : `%LOCALAPPDATA%\Programs\Temoin\Temoin.exe`. obs-websocket activé (port 4455, mot
  de passe d'OBS) ; il écoute sur toutes les interfaces, donc la règle de pare-feu « Témoin :
  obs-websocket local seulement » bloque le 4455 en entrée depuis le réseau.
- Réglages du témoin : `%APPDATA%\Temoin\reglages.json`. Mot de passe d'obs-websocket : lu dans la
  config d'OBS du PC à chaque connexion, jamais recopié.

## Choix techniques

- App Windows en C# (.NET), un seul `.exe` : fenêtre transparente, toujours au-dessus, qui ne prend
  pas les clics (sauf panneau et placement ouverts).
- Branchée sur OBS par **obs-websocket** (intégré à OBS, port 4455), en local uniquement :
  état du tampon, événement de clip enregistré, niveaux du micro, statistiques de l'encodeur.
- Limite connue : invisible au-dessus d'un jeu en plein écran exclusif ; visible en plein écran
  fenêtré, le mode par défaut de la plupart des jeux récents.
