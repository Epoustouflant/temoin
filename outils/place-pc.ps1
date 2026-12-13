<#
  Place d'essai sur le PC, commune à Témoin et Vitrine : un seul fil essaie une app sur le PC à la
  fois (un clavier, un écran), les autres attendent leur tour dans une file.

  Usage (depuis un fil, par mcp__pc__powershell) :
    & "$env:USERPROFILE\Temoin-essais\place-pc.ps1" prendre <fil> [-Attente <s>]
    & "$env:USERPROFILE\Temoin-essais\place-pc.ps1" liberer <fil>
    & "$env:USERPROFILE\Temoin-essais\place-pc.ps1" etat

  prendre : prend la place, ou attend son tour (au plus -Attente secondes, 90 par défaut) ; si la
            place est déjà au fil, la prolonge. Code 0 : place prise ; 2 : toujours en attente,
            relancer la même commande.
  liberer : arrête la copie d'essai du fil, efface son dossier et les clips d'essai, rend la place
            et sort de la file. À lancer à la fin, même en cas d'échec.
  etat    : qui occupe la place, depuis quand, et qui attend.

  La place est celle de Vitrine (même état %USERPROFILE%\Vitrine-essais\place.json, même verrou
  Local\Vitrine-essais-place, même format) : le script de Vitrine et celui-ci se partagent la file.
  Les numéros de fil sont uniques entre projets, d'où un nettoyage qui couvre les deux conventions.

  Une place non prolongée depuis -Duree minutes (20 par défaut) est périmée : le fil suivant la
  reprend, et la copie d'essai du fil périmé est arrêtée et effacée. Un fil en file qui n'a pas
  relancé « prendre » depuis 5 minutes en sort.

  Conventions d'un essai Témoin du fil <n> : exe dans %USERPROFILE%\Temoin-<n>\ (publié avec le
  verrou Local\Temoin-<n>-essai), arrêté par son chemin ; chaque Alt+F10 d'essai laisse un clip dans
  C:\GeForceVideos\Desktop, effacé s'il est apparu pendant que le fil tenait la place.
  Conventions Vitrine : exe dans %USERPROFILE%\Vitrine-<n>\, lancé avec --instance fil-<n>
  (dossier %APPDATA%\Vitrine-fil-<n>). Les copies installées ne sont jamais touchées.
#>
param(
    [Parameter(Position = 0)][ValidateSet('prendre', 'liberer', 'etat')][string]$Action = 'etat',
    [Parameter(Position = 1)][string]$Fil,
    [int]$Attente = 90,
    [double]$Duree = 20,
    [int]$OubliFile = 300,
    [string]$Dossier = (Join-Path $env:USERPROFILE 'Vitrine-essais'),
    [string]$NomVerrou = 'Local\Vitrine-essais-place',
    # Réglages pour les essais du script lui-même (dossiers factices).
    [string]$Racine = $env:USERPROFILE,
    [string]$DossierClips = 'C:\GeForceVideos\Desktop',
    [string]$DonneesVitrine = $env:APPDATA
)

$ErrorActionPreference = 'Stop'
$Projet = 'Témoin'
$etatFichier = Join-Path $Dossier 'place.json'
$journalFichier = Join-Path $Dossier 'journal.txt'
$utf8 = New-Object System.Text.UTF8Encoding($false)
$extensionsClip = @('.mp4', '.mkv', '.mov', '.flv', '.ts')
# Fichiers qu'un nettoyage n'a pas pu effacer, signalés à la fin de la commande.
$script:alertes = New-Object System.Collections.Generic.List[string]

function Maintenant { [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() }

function Heure([long]$s) {
    [DateTimeOffset]::FromUnixTimeSeconds($s).ToLocalTime().ToString('HH:mm:ss')
}

function Duree([long]$s) {
    $m = [math]::Floor($s / 60)
    if ($m -ge 1) { "$m min" } else { "$s s" }
}

function NomFil($x) {
    if ($x.projet) { "fil $($x.fil) ($($x.projet))" } else { "fil $($x.fil)" }
}

function Noter([string]$texte) {
    $ligne = '{0} {1}' -f (Get-Date).ToString('yyyy-MM-dd HH:mm:ss'), $texte
    [IO.File]::AppendAllText($journalFichier, $ligne + "`r`n", $utf8)
}

function Lire {
    $e = $null
    if (Test-Path $etatFichier) {
        $texte = [IO.File]::ReadAllText($etatFichier, $utf8)
        if ($texte.Trim()) { $e = $texte | ConvertFrom-Json }
    }
    $file = @()
    $occupant = $null
    if ($e) {
        $occupant = $e.occupant
        if ($null -ne $e.file) { $file = @($e.file | Where-Object { $_ }) }
    }
    [pscustomobject]@{ occupant = $occupant; file = [object[]]$file }
}

function Ecrire($e) {
    $objet = [pscustomobject]@{ occupant = $e.occupant; file = [object[]]@($e.file) }
    [IO.File]::WriteAllText($etatFichier, ($objet | ConvertTo-Json -Depth 5), $utf8)
}

# Section critique : un mutex nommé de la session, rendu même si le script plante.
function SousVerrou([scriptblock]$bloc) {
    $mutex = New-Object System.Threading.Mutex($false, $NomVerrou)
    $tenu = $false
    try {
        try { $tenu = $mutex.WaitOne(15000) } catch [System.Threading.AbandonedMutexException] { $tenu = $true }
        if (-not $tenu) { throw "Le verrou de la place ne se libère pas : relancer la commande." }
        & $bloc
    } finally {
        if ($tenu) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
}

# Clips d'essai : ceux du dossier Desktop apparus depuis que le fil tient la place.
function EffacerClips([long]$depuis) {
    if (-not (Test-Path $DossierClips)) { return @() }
    $seuil = [DateTimeOffset]::FromUnixTimeSeconds($depuis).UtcDateTime
    $clips = @(Get-ChildItem -LiteralPath $DossierClips -File -ErrorAction SilentlyContinue | Where-Object {
            $extensionsClip -contains $_.Extension.ToLowerInvariant() -and $_.CreationTimeUtc -ge $seuil
        })
    $effaces = @()
    foreach ($c in $clips) {
        Remove-Item -LiteralPath $c.FullName -Force -ErrorAction SilentlyContinue
        if (Test-Path -LiteralPath $c.FullName) { $script:alertes.Add("Impossible d'effacer le clip $($c.FullName) : il est encore ouvert. Relancer « liberer ».") }
        else { $effaces += $c.Name }
    }
    $effaces
}

# Arrête la copie d'essai du fil et efface ses dossiers (conventions de Témoin et de Vitrine), et,
# pour un fil Témoin dont on connaît le début de la place, ses clips d'essai. Ne touche jamais aux
# copies installées.
function Nettoyer([string]$f, $occupation) {
    $dossiersExe = @((Join-Path $Racine "Temoin-$f"), (Join-Path $Racine "Vitrine-$f"))
    $motif = "--instance\s+`"?(fil-)?$f`"?(\s|$)"
    $procs = @(Get-CimInstance Win32_Process | Where-Object {
            $p = $_
            ($p.ExecutablePath -and @($dossiersExe | Where-Object {
                        $p.ExecutablePath.StartsWith($_ + '\', [StringComparison]::OrdinalIgnoreCase) }).Count) -or
            ($p.Name -eq 'Vitrine.exe' -and $p.CommandLine -match $motif)
        })
    foreach ($p in $procs) {
        Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue
        Wait-Process -Id $p.ProcessId -Timeout 10 -ErrorAction SilentlyContinue
    }
    $effaces = @()
    $dossiers = $dossiersExe + @((Join-Path $DonneesVitrine "Vitrine-fil-$f"), (Join-Path $DonneesVitrine "Vitrine-$f"))
    foreach ($d in $dossiers) {
        if (Test-Path -LiteralPath $d) {
            Remove-Item -LiteralPath $d -Recurse -Force -ErrorAction SilentlyContinue
            if (Test-Path -LiteralPath $d) { $script:alertes.Add("Impossible d'effacer $d : un fichier est encore ouvert. Relancer « liberer ».") }
            else { $effaces += $d }
        }
    }
    $clips = @()
    if ($occupation -and $occupation.projet -eq $Projet -and $occupation.depuis) {
        $clips = @(EffacerClips ([long]$occupation.depuis))
    }
    $texte = "copie du fil $f : $($procs.Count) processus arrêté(s)"
    if ($effaces.Count) { $texte += ', effacé : ' + ($effaces -join ', ') }
    if ($clips.Count) { $texte += ", $($clips.Count) clip(s) d'essai effacé(s) : " + ($clips -join ', ') }
    $texte
}

# Retire de l'état la place périmée (et nettoie sa copie) et les fils oubliés de la file.
function Purger($e) {
    $t = Maintenant
    if ($e.occupant -and ($t - [long]$e.occupant.vu) -gt ($Duree * 60)) {
        $perime = $e.occupant
        $e.occupant = $null
        $bilan = Nettoyer ([string]$perime.fil) $perime
        Noter "place du $(NomFil $perime) périmée (pas prolongée depuis $Duree min) : $bilan"
        Write-Output "La place du $(NomFil $perime) était périmée : rendue, $bilan."
    }
    $gardes = @($e.file | Where-Object { ($t - [long]$_.vu) -le $OubliFile })
    foreach ($x in @($e.file | Where-Object { ($t - [long]$_.vu) -gt $OubliFile })) {
        Noter "$(NomFil $x) sorti de la file (n'a pas relancé « prendre »)"
    }
    $e.file = [object[]]$gardes
}

function Decrire($e) {
    $t = Maintenant
    if ($e.occupant) {
        $o = $e.occupant
        $reste = [long]($Duree * 60) - ($t - [long]$o.vu)
        "Place : $(NomFil $o), depuis $(Heure $o.depuis) ; périmée dans $(Duree ([math]::Max(0, $reste))) sans « prendre »."
    } else {
        'Place : libre.'
    }
    if ($e.file.Count) {
        $i = 0
        'File : ' + (($e.file | ForEach-Object { $i++; "$i. $(NomFil $_) (arrivé à $(Heure $_.arrivee))" }) -join ' ; ')
    } else {
        'File : vide.'
    }
}

if (-not (Test-Path $Dossier)) { New-Item -ItemType Directory -Path $Dossier | Out-Null }
if ($Action -ne 'etat' -and $Fil -notmatch '^\d+$') {
    Write-Output "Donner le numéro du fil : place-pc.ps1 $Action <numéro>."
    exit 1
}

switch ($Action) {
    'etat' {
        SousVerrou { $e = Lire; Purger $e; Ecrire $e; Decrire $e }
        $script:alertes
        exit 0
    }

    'liberer' {
        # Nettoyage hors du verrou (arrêter un processus peut prendre quelques secondes) : la place
        # reste au fil jusqu'à la mise à jour de l'état qui suit.
        $occupation = SousVerrou {
            $e = Lire
            if ($e.occupant -and [string]$e.occupant.fil -eq $Fil) { $e.occupant }
        }
        $bilan = Nettoyer $Fil $occupation
        SousVerrou {
            $e = Lire
            $avait = $e.occupant -and [string]$e.occupant.fil -eq $Fil
            if ($avait) { $e.occupant = $null }
            $e.file = [object[]]@($e.file | Where-Object { [string]$_.fil -ne $Fil })
            Purger $e
            Ecrire $e
            if ($avait) { Noter "fil $Fil ($Projet) rend la place : $bilan"; Write-Output "Place rendue. $bilan." }
            else { Noter "fil $Fil ($Projet) nettoie sans tenir la place : $bilan"; Write-Output "Le fil $Fil ne tenait pas la place. $bilan." }
            Decrire $e
        }
        $script:alertes
        exit 0
    }

    'prendre' {
        $debut = Get-Date
        while ($true) {
            $resultat = SousVerrou {
                $e = Lire
                Purger $e
                $t = Maintenant
                $r = $null
                if ($e.occupant -and [string]$e.occupant.fil -eq $Fil) {
                    $e.occupant.vu = $t
                    $r = 'prolongee'
                } else {
                    $moi = @($e.file | Where-Object { [string]$_.fil -eq $Fil })
                    if ($moi.Count) { $moi[0].vu = $t }
                    else {
                        $e.file = [object[]](@($e.file) + [pscustomobject]@{ fil = $Fil; projet = $Projet; arrivee = $t; vu = $t })
                        Noter "fil $Fil ($Projet) entre dans la file"
                    }
                    if (-not $e.occupant -and [string]$e.file[0].fil -eq $Fil) {
                        $e.occupant = [pscustomobject]@{ fil = $Fil; projet = $Projet; depuis = $t; vu = $t }
                        $e.file = [object[]]@($e.file | Select-Object -Skip 1)
                        Noter "fil $Fil ($Projet) prend la place"
                        $r = 'prise'
                    }
                }
                Ecrire $e
                if ($r) { $r } else { 'attente'; Decrire $e }
            }
            $statut = @($resultat)
            $code = @($statut | Where-Object { $_ -in 'prise', 'prolongee', 'attente' })[0]
            $messages = @($statut | Where-Object { $_ -notin 'prise', 'prolongee', 'attente' })
            if ($code -eq 'prise') {
                $messages | Where-Object { $_ -like 'La place du*' }
                $script:alertes
                Write-Output "Place prise par le fil $Fil pour $Duree min, prolongée à chaque « prendre ». Libérer à la fin : place-pc.ps1 liberer $Fil."
                exit 0
            }
            if ($code -eq 'prolongee') {
                Write-Output "Place du fil $Fil prolongée de $Duree min."
                exit 0
            }
            if (((Get-Date) - $debut).TotalSeconds -ge $Attente) {
                Write-Output "Pas encore ton tour : relancer « prendre $Fil » (sinon sortie de la file dans $(Duree $OubliFile))."
                $messages
                $script:alertes
                exit 2
            }
            Start-Sleep -Seconds 3
        }
    }
}
