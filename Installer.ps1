# Installe le widget pour l'utilisateur courant (aucun droit administrateur).
param([switch]$Desinstaller)
$ErrorActionPreference = 'Stop'

$dossier = Join-Path $env:LOCALAPPDATA 'ClaudeUsageWidget'
$raccourcis = @(
    (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Conso Claude.lnk'),
    (Join-Path ([Environment]::GetFolderPath('Startup')) 'Conso Claude.lnk')
)

# Ferme le widget s'il tourne, sinon son .exe est verrouillé.
$ouverts = Get-Process ConsoClaude -ErrorAction SilentlyContinue
if ($ouverts) { $ouverts | Stop-Process -Force; $ouverts | Wait-Process -Timeout 10 }

# Fichiers de l'ancienne version en script.
foreach ($f in 'ClaudeUsageWidget.ps1', 'position.json') {
    $chemin = Join-Path $dossier $f
    if (Test-Path $chemin) { Remove-Item $chemin }
}

if ($Desinstaller) {
    foreach ($r in $raccourcis) { if (Test-Path $r) { Remove-Item $r } }
    foreach ($f in 'ConsoClaude.exe', 'position.txt', 'seuils.txt') {
        $chemin = Join-Path $dossier $f
        if (Test-Path $chemin) { Remove-Item $chemin }
    }
    if ((Test-Path $dossier) -and -not (Get-ChildItem $dossier -Force)) { Remove-Item $dossier }
    'Widget désinstallé.'
    return
}

New-Item -ItemType Directory -Force $dossier | Out-Null
$exe = Join-Path $dossier 'ConsoClaude.exe'
Copy-Item (Join-Path $PSScriptRoot 'ConsoClaude.exe') $exe -Force

$shell = New-Object -ComObject WScript.Shell
foreach ($r in $raccourcis) {
    $l = $shell.CreateShortcut($r)
    $l.TargetPath = $exe
    $l.Arguments = ''
    $l.WorkingDirectory = $dossier
    $l.WindowStyle = 1
    $l.Save()
}
Start-Process $raccourcis[0]
'Widget installé : raccourci sur le Bureau et lancement automatique au démarrage de Windows.'
