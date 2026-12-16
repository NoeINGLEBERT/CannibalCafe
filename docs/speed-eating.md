# Jouer à Speed Eating

Le prototype utilise les panneaux et les prefabs de `MainLobby`. En mode Play, `CafeLobby` relie les formulaires de compte, les onglets, les salons et les vues de jeu. Le gestionnaire de réseau de l’ancienne interface est désactivé dans cette scène. La scène et le build de Fellowship restent séparés.

## Partie à deux

1. Utilise deux appareils ou l’éditeur Unity et le lecteur Windows, avec deux comptes PlayFab différents. Les deux clients doivent utiliser la même version du jeu, le même projet Photon et la même région. Photon choisit automatiquement une région si `FixedRegion` est vide.
2. Connecte-toi par e-mail. Pour une adresse déjà inscrite sur un autre appareil, suis **Already registered? Log in**. Les [réglages des comptes](comptes.md) précisent les conditions de restauration de session et les identifiants nécessaires pour Google.
3. Sur le premier appareil, choisis **Host → Speed Eating → Host a Speed Eating Event! → Dinner for Two → Yes**. Sur le second, choisis **Menu → Love at first bite...**, sélectionne le pseudo de l’hôte, puis **Join**.
4. Le verre se remplit à mesure que les six profils sont créés. Chaque joueur peut donner ou retirer son accord. Une fois les deux accords reçus et le verre plein, le salon se ferme. Lis ton rôle avec **Read More**, puis touche **Confirm Reservation**.
5. Tu disposes de 30 secondes pour lire chaque profil puis de deux minutes pour discuter. Touche le nom ou le portrait pour rouvrir le profil. Touche le fond pour le refermer. Les cœurs modifient l’ordre des rencontres suivantes.
6. Au premier tour, utilise **Skip a Meal**. Aux tours suivants, tu peux choisir une personne pour passer commande quand le délai le permet. Fais glisser la couverture de l’addition vers la gauche, puis confirme avec la flèche. À la fin de la partie, **Return to Menu** quitte le salon.

La déconnexion du compte est disponible dans **Profile → Log out**. Les autres réglages du profil, la reprise de partie dans **Orders**, les tables de trois ou quatre joueurs et **The Matchwaiter’s Cut** restent indisponibles.

## Choix de fonctionnement

- L’hôte Photon tient l’horloge de la partie et envoie à chaque siège ses propres changements de phase. Le client invité n’obtient ni les contraintes privées des profils ni l’identité du personnage de l’autre joueur avant le résultat. Cette architecture suppose un hôte de confiance.
- Les deux joueurs choisissent sur la même liste de survivants. Une cible commune n’apparaît qu’une fois sur l’addition. Si les deux joueurs s’éliminent mutuellement, la partie se termine sans vainqueur.
- Un invité qui part avant la distribution des rôles libère sa place. Si l’hôte part ou si un joueur quitte après la distribution, la partie s’arrête et le client restant revient au menu. Le prototype ne transfère pas les souvenirs des personnages à un nouvel hôte.
- Les conversations entre joueurs passent par Photon. Pour les personnages simulés, le relais reçoit les données utiles au dialogue. Sans le relais mis à jour, les personnages répondent avec des phrases locales plus limitées. Consulte le [guide du relais Mater-IA](speed-eating-ia.md).

## Compilation et vérifications

Dans Unity, **Cannibal Café → Vérifier Speed Eating** exécute les contrôles de validation des comptes, des personnages et du déroulé des manches. **Cannibal Café → Compiler Speed Eating Windows** produit `Builds/SpeedEating/CannibalCafe.exe`. Pour déplacer le jeu, conserve tout son dossier. En l’absence d’URL intégrée au build Windows, tu peux définir `CANNIBALCAFE_RELAY_URL` avec une adresse HTTPS avant de lancer le jeu.

Le scénario automatisé utilise une compilation séparée qui remplace le deuxième joueur et l’horloge. Il vérifie les zones de clic et les transitions sur deux manches avec les ressources réelles de la scène, sans se connecter aux services. Il écrit ses captures à côté du lecteur de test en mode graphique. La définition `CANNIBALCAFE_TEST_PLAYER` est réservée à ce build.

Depuis la racine du dépôt, ferme l’éditeur puis lance ces commandes PowerShell.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.60f1\Editor\Unity.exe'
& $unity -batchmode -nographics -quit -projectPath "$PWD" -buildTarget Win64 `
    -executeMethod CannibalCafe.SpeedEating.SpeedEatingBuild.TestPlayer -logFile - | Out-Host
$test = '.\Builds\SpeedEating-Check\CannibalCafe.exe'
& $test -batchmode -screen-fullscreen 0 -screen-width 480 -screen-height 980 -asGuest -logFile - | Out-Host
& $test -batchmode -screen-fullscreen 0 -screen-width 960 -screen-height 800 -logFile - | Out-Host
```

Le journal doit contenir `DINNER SMOKE PASSED`. Ce test local laisse à vérifier sur deux appareils la découverte réelle des salons, la perte de connexion, les claviers natifs et les polices emoji. Pour Android et iOS, ajoute le module correspondant à Unity Hub, active la plateforme, résous les dépendances natives et vérifie que `MainLobby` est la première scène du build.
