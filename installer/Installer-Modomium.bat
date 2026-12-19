<# : batch portion
@echo off
rem This file is both a .bat and a PowerShell 5.1 script (Windows 10/11). CRLF line endings required.
setlocal
chcp 65001 >nul
title Modomium - install / update
set "MODOMIUM_SELF=%~f0"
powershell -NoProfile -ExecutionPolicy Bypass -Command "& ([ScriptBlock]::Create((Get-Content -Raw -LiteralPath $env:MODOMIUM_SELF -Encoding UTF8)))"
echo.
pause
exit /b
#>

# Installs or updates Modomium (Valheim mod) from the latest GitHub release:
# BepInEx + BepInEx/plugins/Modomium/ copied into the game folder found through Steam.
# GITHUB_REPO must stay the repository the releases are published to.
$GITHUB_REPO = 'oQala/modomium'
$VALHEIM_APPID = '892970'

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # PowerShell 5.1's progress bar slows the download down enormously
[Console]::OutputEncoding = [Text.Encoding]::UTF8
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

# Messages: English by default, French when the Windows display language is French. {0}, {1}: values inserted by -f.
$T = @{
    Title         = 'Modomium - install / update'
    Banner        = 'Modomium - install / update of the Valheim mod'
    StepClosed    = 'Checking that Valheim is closed'
    GameRunning   = 'Valheim is running: close the game, then run this file again.'
    GameClosed    = 'Valheim is closed.'
    StepFolder    = 'Looking for the Valheim folder'
    NoSteamFolder = 'Valheim folder not found through Steam.'
    SteamHint     = 'In Steam: right-click Valheim > Manage > Browse local files, then paste the path here.'
    AskFolder     = '   Path of the Valheim folder (empty to cancel)'
    FolderCancel  = 'Installation cancelled: Valheim folder unknown.'
    NoExe         = 'No valheim.exe in "{0}", try again.'
    StepLatest    = 'Looking for the latest version on GitHub'
    NoRelease     = 'No published version found on {0}. Run this file again later.'
    NoAsset       = 'Release {0} has no Modomium-*-windows.zip archive.'
    Latest        = 'Latest version: {0}'
    Installed     = 'Installed version: {0}'
    NotInstalled  = 'Modomium is not installed yet.'
    UpToDate      = 'Already up to date ({0}), nothing to do.'
    AskReinstall  = '   Reinstall anyway? (y/N)'
    YesKey        = 'y'
    RunLater      = 'Run the same file again later to update.'
    StepDownload  = 'Downloading {0} ({1} KB)'
    Downloaded    = 'Downloaded.'
    BadDigest     = 'The downloaded file is not the published one (SHA-256 mismatch).'
    DigestOk      = 'SHA-256 checked.'
    StepExtract   = 'Extracting'
    BadArchive    = 'Unexpected archive: Modomium.Core.dll not found after extraction.'
    Extracted     = 'Extracted.'
    StepCopy      = 'Copying into {0}'
    CopyMissing   = 'Incomplete copy: {0} missing in the game folder.'
    Copied        = 'Copied.'
    Updated       = 'Modomium updated: {0} -> {1}'
    Done          = 'Modomium {0} installed.'
    LaunchHint    = 'Start Valheim from Steam as usual: the mod loads by itself.'
    Error         = 'Error: {0}'
    NothingBroken = 'Nothing was broken: the game is left as it was. Try again later.'
    CopyFailed    = 'The copy stopped midway: the mod may be incomplete. Close Valheim if it is running, then run this file again.'
}
try {
    if ([Globalization.CultureInfo]::CurrentUICulture.TwoLetterISOLanguageName -eq 'fr') {
        $T.Title         = 'Modomium - installation / mise à jour'
        $T.Banner        = 'Modomium - installation / mise à jour du mod Valheim'
        $T.StepClosed    = 'Vérification que Valheim est fermé'
        $T.GameRunning   = 'Valheim est en cours d''exécution : ferme le jeu, puis relance ce fichier.'
        $T.GameClosed    = 'Valheim est fermé.'
        $T.StepFolder    = 'Recherche du dossier de Valheim'
        $T.NoSteamFolder = 'Dossier de Valheim introuvable via Steam.'
        $T.SteamHint     = 'Dans Steam : clic droit sur Valheim > Gérer > Parcourir les fichiers locaux, puis copie le chemin ici.'
        $T.AskFolder     = '   Chemin du dossier de Valheim (vide pour annuler)'
        $T.FolderCancel  = 'Installation annulée : dossier de Valheim inconnu.'
        $T.NoExe         = 'Pas de valheim.exe dans « {0} », réessaie.'
        $T.StepLatest    = 'Recherche de la dernière version sur GitHub'
        $T.NoRelease     = 'Aucune version publiée trouvée sur {0}. Relance ce fichier plus tard.'
        $T.NoAsset       = 'La release {0} ne contient pas d''archive Modomium-*-windows.zip.'
        $T.Latest        = 'Dernière version : {0}'
        $T.Installed     = 'Version installée : {0}'
        $T.NotInstalled  = 'Modomium n''est pas encore installé.'
        $T.UpToDate      = 'Déjà à jour ({0}), rien à faire.'
        $T.AskReinstall  = '   Réinstaller quand même ? (o/N)'
        $T.YesKey        = 'o'
        $T.RunLater      = 'Relance le même fichier plus tard pour mettre à jour.'
        $T.StepDownload  = 'Téléchargement de {0} ({1} Ko)'
        $T.Downloaded    = 'Téléchargé.'
        $T.BadDigest     = 'Le fichier téléchargé n''est pas celui qui a été publié (SHA-256 différent).'
        $T.DigestOk      = 'SHA-256 vérifié.'
        $T.StepExtract   = 'Extraction'
        $T.BadArchive    = 'Archive inattendue : Modomium.Core.dll introuvable après extraction.'
        $T.Extracted     = 'Extrait.'
        $T.StepCopy      = 'Copie dans {0}'
        $T.CopyMissing   = 'Copie incomplète : {0} manquant dans le dossier du jeu.'
        $T.Copied        = 'Copié.'
        $T.Updated       = 'Modomium mis à jour : {0} -> {1}'
        $T.Done          = 'Modomium {0} installé.'
        $T.LaunchHint    = 'Lance Valheim normalement depuis Steam : le mod se charge tout seul.'
        $T.Error         = 'Erreur : {0}'
        $T.NothingBroken = 'Rien n''a été cassé : le jeu reste tel quel. Réessaie plus tard.'
        $T.CopyFailed    = 'La copie s''est arrêtée en cours de route : le mod est peut-être incomplet. Ferme Valheim s''il est lancé, puis relance ce fichier.'
    }
} catch { }   # language unknown: English
try { $Host.UI.RawUI.WindowTitle = $T.Title } catch { }

function Write-Step($text) { Write-Host ''; Write-Host "== $text" -ForegroundColor Cyan }
function Write-Ok($text)   { Write-Host "   $text" -ForegroundColor Green }
function Write-Info($text) { Write-Host "   $text" }

# Valheim folder through the Steam registry key and libraries (libraryfolders.vdf).
function Find-ValheimFromSteam {
    $steam = (Get-ItemProperty -Path 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
    if (-not $steam) { return $null }
    $steam = $steam -replace '/', '\'
    $libraries = @($steam)
    $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
    if (Test-Path -LiteralPath $vdf) {
        foreach ($m in [regex]::Matches((Get-Content -Raw -LiteralPath $vdf), '"path"\s+"([^"]+)"')) {
            $libraries += ($m.Groups[1].Value -replace '\\\\', '\')
        }
    }
    foreach ($lib in $libraries) {
        try {   # a library on an unplugged drive makes Join-Path/Test-Path fail: skip it
            $acf = Join-Path $lib "steamapps\appmanifest_$VALHEIM_APPID.acf"
            if (-not (Test-Path -LiteralPath $acf)) { continue }
            $dir = 'Valheim'
            $m = [regex]::Match((Get-Content -Raw -LiteralPath $acf), '"installdir"\s+"([^"]+)"')
            if ($m.Success) { $dir = $m.Groups[1].Value }
            $game = Join-Path $lib "steamapps\common\$dir"
            if (Test-Path -LiteralPath (Join-Path $game 'valheim.exe')) { return $game }
        } catch { continue }
    }
    return $null
}

function Ask-ValheimFolder {
    Write-Info $T.NoSteamFolder
    Write-Info $T.SteamHint
    while ($true) {
        $answer = Read-Host $T.AskFolder
        $answer = "$answer".Trim().Trim('"')
        if (-not $answer) { throw $T.FolderCancel }
        if (Test-Path -LiteralPath (Join-Path $answer 'valheim.exe')) { return $answer }
        Write-Info ($T.NoExe -f $answer)
    }
}

$work = $null       # temporary folder, removed at the end whatever happens
$copying = $false   # true once the game folder is being changed: an error then needs another run, not "nothing broken"
try {
    Write-Host $T.Banner -ForegroundColor Yellow

    Write-Step $T.StepClosed
    if (Get-Process -Name 'valheim' -ErrorAction SilentlyContinue) {
        throw $T.GameRunning
    }
    Write-Ok $T.GameClosed

    Write-Step $T.StepFolder
    $game = Find-ValheimFromSteam
    if (-not $game) { $game = Ask-ValheimFolder }
    Write-Ok $game

    Write-Step $T.StepLatest
    try {
        $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$GITHUB_REPO/releases/latest" `
            -Headers @{ 'User-Agent' = 'Modomium-Installer'; 'Accept' = 'application/vnd.github+json' }
    } catch {
        # 404: repository without a release (or not public yet).
        if ($_.Exception.Response -and [int]$_.Exception.Response.StatusCode -eq 404) {
            throw ($T.NoRelease -f $GITHUB_REPO)
        }
        throw
    }
    $asset = @($release.assets | Where-Object { $_.name -like 'Modomium-*-windows.zip' })[0]
    if (-not $asset) { throw ($T.NoAsset -f $release.tag_name) }
    $latest = [regex]::Match($asset.name, '^Modomium-(.+)-windows\.zip$').Groups[1].Value
    Write-Ok ($T.Latest -f $latest)

    $versionFile = Join-Path $game 'BepInEx\plugins\Modomium\version.txt'
    $installed = $null
    # "$(...)": an empty version.txt gives $null, which has no Trim()
    if (Test-Path -LiteralPath $versionFile) { $installed = "$(Get-Content -Raw -LiteralPath $versionFile)".Trim() }
    if ($installed) { Write-Info ($T.Installed -f $installed) } else { Write-Info $T.NotInstalled }
    if ($installed -and $installed -eq $latest) {
        Write-Ok ($T.UpToDate -f $installed)
        $again = "$(Read-Host $T.AskReinstall)".Trim().ToLower()
        if ($again -ne $T.YesKey -and $again -ne 'y') { Write-Host ''; Write-Host $T.RunLater; return }
    }

    Write-Step ($T.StepDownload -f $asset.name, [math]::Round($asset.size / 1KB))
    $work = Join-Path $env:TEMP "Modomium-install-$PID"
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
    New-Item -ItemType Directory -Path $work | Out-Null
    $zip = Join-Path $work $asset.name
    Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $zip -UseBasicParsing -Headers @{ 'User-Agent' = 'Modomium-Installer' }
    Write-Ok $T.Downloaded
    # SHA-256 given by GitHub for the asset ("sha256:<hex>"), when the API returns one
    if ("$($asset.digest)" -match '^sha256:([0-9a-fA-F]{64})$') {
        if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $Matches[1]) { throw $T.BadDigest }
        Write-Ok $T.DigestOk
    }

    Write-Step $T.StepExtract
    $extracted = Join-Path $work 'extracted'
    Expand-Archive -LiteralPath $zip -DestinationPath $extracted -Force
    if (-not (Test-Path -LiteralPath (Join-Path $extracted 'BepInEx\plugins\Modomium\Modomium.Core.dll'))) {
        throw $T.BadArchive
    }
    Write-Ok $T.Extracted

    Write-Step ($T.StepCopy -f $game)
    # Checked again: the game may have been started during the download, and it locks the files it loaded
    if (Get-Process -Name 'valheim' -ErrorAction SilentlyContinue) { throw $T.GameRunning }
    $copying = $true
    # An update downloaded in game and not installed yet would be copied over this one at the next launch
    $pending = Join-Path $game 'BepInEx\plugins\Modomium\update'
    if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending -Recurse -Force }
    Copy-Item -Path (Join-Path $extracted '*') -Destination $game -Recurse -Force
    foreach ($f in 'winhttp.dll', 'BepInEx\core\BepInEx.dll', 'BepInEx\plugins\Modomium\Modomium.dll', 'BepInEx\plugins\Modomium\Modomium.Core.dll', 'BepInEx\plugins\Modomium\version.txt') {
        if (-not (Test-Path -LiteralPath (Join-Path $game $f))) { throw ($T.CopyMissing -f $f) }
    }
    $copying = $false
    Write-Ok $T.Copied

    Write-Host ''
    if ($installed -and $installed -ne $latest) {
        Write-Host ($T.Updated -f $installed, $latest) -ForegroundColor Green
    } else {
        Write-Host ($T.Done -f $latest) -ForegroundColor Green
    }
    Write-Host $T.LaunchHint
    Write-Host $T.RunLater
}
catch {
    Write-Host ''
    Write-Host ($T.Error -f $_.Exception.Message) -ForegroundColor Red
    if ($copying) { Write-Host $T.CopyFailed -ForegroundColor Yellow } else { Write-Host $T.NothingBroken }
}
finally {
    if ($work) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
}
