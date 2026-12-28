# Témoin

Overlay Windows du replay instantané d'OBS : un témoin discret par-dessus le jeu qui montre que le
tampon tourne, la confirmation de chaque clip, et un panneau complet sur demande. Il remplace
l'overlay de ShadowPlay. Rien ne sort du PC : Témoin ne parle qu'à OBS, en local, sans télémétrie ;
seule exception, une vérification par jour des mises à jour sur GitHub.

![Le témoin détaillé](docs/maquette/temoinA.png)

## Ce que fait l'app

### Un témoin permanent

Une petite encoche collée à un bord de l'écran, qui ne prend jamais les clics ni le focus. Trois
affichages au choix, dans le panneau (Alt+Z) :

- **Détaillé** : point rouge, durée en mémoire (`18:42`, jusqu'à 20:00) avec une ligne qui se
  remplit, icône du micro.
- **Minimal** : un point rouge seul.
- **Masqué**.

Micro coupé sur le casque : l'icône est barrée, en orange.

### Un bandeau après chaque clip

À **Alt+F10**, le bandeau prend la place du témoin : envoi vers le serveur avec avancement, puis
« Clip enregistré » avec miniature, durée, taille et dossier du jeu, pendant 4 s. En orange quand
quelque chose cloche : « Pas de clip » (replay arrêté), « Clip enregistré, pas rangé », « Clip non
enregistré » (envoi bloqué depuis 1 min).

![Clip enregistré](docs/maquette/clip.png)

### Un panneau complet

**Alt+Z** ouvre le panneau au centre de l'écran, jeu assombri derrière, en direct (sans flou) :

- jeu détecté, tampon en mémoire et sa RAM, niveau du micro, images perdues par l'encodeur,
  serveur joignable et place libre ;
- réglages du témoin (affichage, position) ;
- les 5 derniers clips, tous jeux confondus, et un bouton pour ouvrir le dossier des clips ;
- la version de Témoin, avec « Vérifier » ou « Installer » quand une nouvelle version est publiée.

Alt+Z, Échap, un clic hors du panneau ou Alt+Tab le ferment, et la main revient au jeu. Un clic sur
l'icône de la zone de notification l'ouvre aussi ; son menu ne garde que « Ouvrir le panneau » et
« Quitter ».

![Le panneau](docs/maquette/panneau2.png)

### Des alertes, seulement quand il le faut

Une alerte s'affiche 10 s quand le problème apparaît, et ne revient que s'il disparaît puis
réapparaît :

- **Serveur injoignable** : les clips ne pourront pas être rangés. Partage vérifié toutes les 30 s ;
  un échec isolé ne compte pas, seulement des échecs qui durent 15 s (revérifiés toutes les 5 s).
  Chaque échec est noté avec son code Windows dans `%APPDATA%\Temoin\serveur.log`.
- **Images perdues** : l'encodeur ne suit pas (au moins 1 % sur 5 min).
- **Replay arrêté** : OBS est fermé, ou n'enregistre plus depuis 3 s (le tampon s'arrête un instant
  après chaque clip, pour se vider).

### OBS remis d'aplomb après une veille

Au réveil du PC, OBS garde un tampon rempli de noir pour la durée de la veille, un son en retard et
un faux compte d'images perdues. Témoin le ferme proprement et le relance par le raccourci
`OBS Replay` du dossier Démarrage (`shell:startup`), dont il garde les options ; le tampon repart
vide et les images perdues repartent de zéro. Le contenu d'avant la veille est perdu.

- OBS fermé avant la veille reste fermé ; un enregistrement ou un direct en cours n'est pas coupé.
- Jamais d'arrêt de force : si OBS ne se ferme pas en 30 s, ou sans ce raccourci, seul le tampon est
  relancé. Si OBS ne revient pas, l'alerte « Replay arrêté » le dit.
- Chaque réveil est noté dans `%APPDATA%\Temoin\reveil.log`.

### Placer le témoin où on veut

« Placer le témoin » dans le panneau (Alt+Z) : on fait glisser le témoin n'importe où dans la zone
de travail. Il s'aimante aux coins, au milieu des bords et au centre, et un guide vert montre
l'aimant pris. En bas, il se colle au-dessus de la barre des tâches ou, un cran plus bas, tout en
bas de l'écran, par-dessus la barre (à gauche, au milieu ou à droite). Entrée valide, Échap annule, R le remet en haut. Position et affichage sont retenus
entre deux lancements.

## Installation

Prérequis sur le PC :

- Windows 10 ou 11 et le **.NET Desktop Runtime 10** ;
- **OBS Studio** avec le tampon de relecture, et le script `obs/replay_par_jeu.lua` (ci-dessous) ;
- **obs-websocket** activé dans OBS (Outils > Paramètres du serveur WebSocket, port 4455, mot de
  passe). Il écoute sur toutes les interfaces : une règle de pare-feu bloquant le 4455 en entrée
  depuis le réseau garde l'accès local seulement.

Témoin lit lui-même le mot de passe dans la configuration d'OBS à chaque connexion : rien à saisir,
rien de recopié.

### Le script OBS

`obs/replay_par_jeu.lua` est chargé dans OBS (Outils > Scripts) : **Alt+F10** sauvegarde le tampon
et range le clip comme ShadowPlay, dans `C:\GeForceVideos\<Jeu>\<Jeu> AAAA.MM.JJ - HH.MM.SS.DVR.mp4`.
Le nom du jeu vient de l'exécutable capté par la source `Jeu` d'OBS, traduit par `obs/jeux.txt`.
Les deux fichiers vont dans `%APPDATA%\obs-studio\scripts\` ; OBS doit être relancé (ou le script
rechargé) après une modification.

Une fois le clip rangé, le script vide le tampon (OBS ne sait que l'arrêter et le relancer) : le clip
suivant ne reprend rien du précédent, et le témoin repart de `0:00`. Ce qui se passe entre l'appui et
la relance n'est dans aucun clip. Clip raté ou pas rangé : le tampon est gardé. Un second appui
pendant la sauvegarde ou le vidage est ignoré.

Le script annonce chaque clip à Témoin dans `clip-en-cours.txt`, à côté de lui : `quand` et `jeu`
dès Alt+F10, puis `source` et `fichier` une fois rangé, ou `erreur` (`tampon arrêté`, `rangement`).

### L'application

Avec l'installeur, construit par la CI GitHub à chaque version :

1. Télécharger et lancer `Temoin-installation.exe` :
   <https://github.com/Epoustouflant/temoin/releases/latest/download/Temoin-installation.exe>
2. C'est tout. Sans droits administrateur, il pose `Temoin.exe` dans
   `%LOCALAPPDATA%\Programs\Temoin\`, le lance au démarrage de Windows (raccourci « Témoin » de
   `shell:startup`), ajoute Témoin au menu Démarrer et à « Applications installées » pour le
   désinstaller. Un Témoin déjà lancé est fermé avant d'être remplacé, puis relancé à la fin.

Sans installeur, à la main : télécharger
<https://github.com/Epoustouflant/temoin/releases/latest/download/Temoin.exe>, le poser dans
`%LOCALAPPDATA%\Programs\Temoin\Temoin.exe` (Témoin quitté s'il tournait), et créer le raccourci de
démarrage en PowerShell :

```powershell
$raccourci = (New-Object -ComObject WScript.Shell).CreateShortcut(
    "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Startup\Témoin.lnk")
$raccourci.TargetPath = "$env:LOCALAPPDATA\Programs\Temoin\Temoin.exe"
$raccourci.Save()
```

Les réglages sont dans `%APPDATA%\Temoin\reglages.json` ; la désinstallation les laisse.

### La CI GitHub

À chaque push sur main (hors `docs/`, `obs/` et Markdown), `.github/workflows/publier.yml` lance
les tests, construit `Temoin.exe` (sous Linux) puis `Temoin-installation.exe` (Inno Setup, sous
Windows, script `installeur/Temoin.iss`), et publie les deux dans une version GitHub `v0.1.N`, avec
la liste des commits depuis la précédente. N est le numéro du run ; majeure et mineure viennent de
`src/Temoin/Temoin.csproj`. Une pull request construit les deux sans les publier (artefacts du run).

### Mises à jour

Témoin cherche une nouvelle version une minute après le lancement, puis chaque jour, et à la demande
depuis le panneau (Alt+Z), qui montre la version de Témoin et un bouton « Vérifier ». Une version
plus récente s'annonce une fois par une bulle, et le panneau propose « Installer ». Rien ne s'installe
seul : au
clic, l'exe est téléchargé, vérifié (taille et empreinte SHA-256 données par GitHub), mis à la place
de l'ancien dans `%LOCALAPPDATA%\Programs\Temoin\`, et Témoin se relance dans la foulée. L'installeur
n'est utile qu'à la première installation (relancé plus tard, il remplace l'exe de la même façon).

La vérification interroge l'API publique de GitHub, sans compte ni jeton : le dépôt est public.

## Utilisation

| Pour… | Faire |
| --- | --- |
| Sauver les dernières minutes | **Alt+F10** |
| Ouvrir ou fermer le panneau | **Alt+Z** |
| Changer l'affichage du témoin, le placer, mettre à jour | dans le panneau (**Alt+Z**, ou clic sur l'icône de la zone de notification) |
| Quitter | clic droit sur l'icône > Quitter |

## Limites

- Invisible au-dessus d'un jeu en **plein écran exclusif** ; visible en plein écran fenêtré, le mode
  par défaut de la plupart des jeux récents.
- La RAM du tampon est une estimation (débit du profil OBS sur la limite `RecRBSize`) : obs-websocket
  ne la donne pas.

## Pour développer

App Windows en C# (.NET 10), un seul `.exe` : fenêtre transparente, toujours au-dessus, qui ne prend
pas les clics (sauf panneau et placement ouverts). Branchée sur OBS par obs-websocket, sur
`localhost` : état du tampon, clip enregistré, niveau du micro, statistiques de l'encodeur.

- `src/Temoin.Coeur` : logique sans interface (protocole et liaison obs-websocket, tampon, micro,
  réglages, formatage, placement), testée sous Linux, y compris contre un faux OBS local.
- `src/Temoin` : app WPF Windows (témoin, bandeau du clip, panneau, alertes, placement, icône de la
  zone de notification).
- `obs/` : source du script OBS, à recopier sur le PC.
- `.github/workflows/publier.yml` : la CI qui publie `Temoin.exe` et l'installeur (voir « La CI
  GitHub ») ; `installeur/Temoin.iss` : le script de l'installeur.
- `docs/maquette/` : les maquettes qui font référence (`maquette.html` produit les PNG ; la police
  Bahnschrift de Windows n'est pas versionnée). `temoinAmuet.png` montre encore le mot
  « silencieux », retiré depuis : l'icône barrée suffit.

Depuis leo-server (SDK .NET 10 dans `~/.dotnet`, sans root) :

```sh
dotnet test                                    # logique : src/Temoin.Coeur, tests/
dotnet publish src/Temoin -c Release -o publi  # publi/Temoin.exe pour le PC
```
