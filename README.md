# Widget « Consommation Claude »

Petite fenêtre Windows qui affiche en direct vos limites Claude (comme `/usage`) pour le compte connecté à Claude Code.

## Installer
Gardez les fichiers ensemble, puis double-cliquez sur `Installer.cmd`.
Pour retirer le widget : `Desinstaller.cmd`.
`ConsoClaude.exe` peut aussi être lancé directement, sans installation.

Si l'ancienne version (script) est ouverte, quittez-la d'abord : sinon la nouvelle ne s'ouvre pas.

## Recompiler
Le code est dans `ConsoClaude.cs`. Double-cliquez sur `Compiler.cmd` après une modification.

## Utiliser
- Glisser avec la souris pour le déplacer (position mémorisée).
- Bouton « — » : réduire dans la barre des tâches (cliquer sur l'icône pour revenir).
- Clic droit : actualiser, réduire, premier plan, quitter.

## Notifications
Une notification Windows s'affiche quand une limite atteint 50 %, 80 % ou 95 %, une fois par seuil.
Si un seuil est déjà dépassé au démarrage, elle s'affiche à ce moment-là.
- Changer les seuils : clic droit, « Modifier les seuils d'alerte », par exemple `70,90`.
- Vérifier : clic droit, « Tester la notification ». Si rien n'apparaît, regardez « Assistant de concentration » et les notifications dans les paramètres Windows.

Le widget doit être ouvert (il peut être réduit).

## Ce qui est affiché
- **Limites (%)** : lues sur votre compte toutes les 2 minutes.
- Un seul compte est suivi : le dernier connecté avec `/login`.

## Lien avec votre compte
Le widget lit le jeton de connexion de Claude Code (`~\.claude\.credentials.json`) et ne l'envoie qu'à `api.anthropic.com`.
Il ne le copie pas, ne l'affiche pas et ne le renouvelle pas.
S'il indique « Connexion expirée », utilisez Claude Code une fois (au besoin `claude` dans un terminal, puis `/login`).

L'adresse utilisée pour les limites n'est pas une API publique documentée : elle peut changer sans préavis,
et Anthropic réserve en principe la connexion d'abonnement à ses propres applications. Usage personnel uniquement.
