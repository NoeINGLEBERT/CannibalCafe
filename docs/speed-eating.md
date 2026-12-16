# Jouer à Speed Eating

Le prototype utilise les panneaux et les prefabs de `MainLobby`. En mode Play, `CafeLobby` relie les formulaires de compte, les onglets, les salons et les vues de jeu. Le gestionnaire de réseau de l’ancienne interface est désactivé dans cette scène. La scène et le build de Fellowship restent séparés.

## Partie à deux

1. Utilise deux appareils ou l’éditeur Unity et le lecteur Windows, avec deux comptes PlayFab différents. Les deux clients doivent utiliser la même version du jeu, le même projet Photon et la même région. Photon choisit automatiquement une région si `FixedRegion` est vide.
2. Saisis ton adresse puis choisis **Log in with e-mail** ou **Create an account**. Pour lancer l’action principale, appuie sur **Entrée** sous Windows ou sur la **flèche** du clavier Android. Les [réglages des comptes](comptes.md) détaillent le parcours par plateforme et la restauration de session. Noestein peut [activer Google](google-noestein.md) avec les accès du studio.
3. Sur le premier appareil, choisis **Host → Speed Eating → Host a Speed Eating Event! → Dinner for Two → Yes**. Sur le second, choisis **Menu → Love at first bite...**, sélectionne le pseudo de l’hôte, puis **Join**.
4. Le verre se remplit à mesure que les six profils sont créés. Chaque joueur peut donner ou retirer son accord. Une fois les deux accords reçus et le verre plein, le salon se ferme. Lis ton rôle avec **Read More**, puis touche **Confirm Reservation**.
5. Tu disposes de **30 secondes pour lire** chaque fiche puis de **60 secondes pour discuter**. Touche le nom ou le portrait pour rouvrir la fiche, puis le fond pour la refermer. Les cœurs modifient l’ordre des rencontres suivantes. Le vote masque l’autre icône. Touche à nouveau ton choix pour l’annuler. Le sourire du champ de texte donne accès aux réactions rapides.
6. Au premier tour, utilise **Skip a Meal**. Aux tours suivants, tu peux choisir une personne pour passer commande quand le délai le permet. Fais glisser la couverture de l’addition vers la gauche, puis confirme avec la flèche. À la fin de la partie, **Return to Menu** quitte le salon.

La carte affiche **15 min+**. Avec six participants, une manche de cinq rencontres dure 7 min 30 s. La première commande qui peut éliminer quelqu’un arrive donc après 15 minutes au minimum, hors pauses et menus. Dans **Profile**, tu peux désactiver le son, réduire les animations ou te déconnecter. La reprise d’une ancienne partie via **Orders**, les tables de trois ou quatre joueurs et **The Matchwaiter’s Cut** restent indisponibles.

## Navigation

Sur Windows, **Tab** et **Maj+Tab** déplacent la sélection. **Espace** ou **Entrée** active un bouton sélectionné. **Échap** ferme la boîte de dialogue, la fiche ou le volet actif sans quitter la table. Dans le chat, Entrée envoie un message et laisse le curseur dans le champ. La **flèche gauche** ouvre l’addition dès que la couverture est prête.

La bannière des comptes suit une boucle de douze secondes. Le réglage **Reduced motion** de **Profile** fige la photo et rend le contour de saisie immédiat. Les arrondis des champs, des boutons, des bulles et des vignettes de portrait restent lissés. Sur Android, le clavier du chat accepte les emojis, y compris les combinaisons reconnues par la police système. La touche d’envoi de Gboard envoie le message. Retour ferme le clavier en conservant le brouillon.

## Choix de fonctionnement

- L’hôte Photon tient l’horloge de la partie et envoie à chaque siège ses propres changements de phase. Le client invité n’obtient ni les contraintes privées des profils ni l’identité du personnage de l’autre joueur avant le résultat. Cette architecture suppose un hôte de confiance.
- Les deux joueurs choisissent sur la même liste de survivants. Une cible commune n’apparaît qu’une fois sur l’addition. Si les deux joueurs s’éliminent mutuellement, la partie se termine sans vainqueur.
- Changer d’application envoie un signal de pause à l’autre joueur. La partie reprend avec les mêmes rôles, le temps restant, le vote et les 24 derniers messages de la rencontre. Le clavier ne déclenche pas cette pause. En cas de coupure, la reprise automatique tente de rejoindre le même salon. La fenêtre de reconnexion est de 120 s par joueur. Un salon entièrement vide est conservé 60 s au plus. Si Android arrête le processus hôte, la partie en mémoire est perdue.
- Un invité qui quitte volontairement avant la distribution libère sa place. Si l’hôte quitte ou si un joueur abandonne après la distribution, le client restant revient au menu. Aucun transfert des souvenirs à un nouvel hôte n’est prévu.
- Les conversations entre joueurs passent par Photon. Pour les personnages simulés, le relais reçoit les données utiles au dialogue. Sans le relais mis à jour, les personnages répondent avec des phrases locales plus limitées. Consulte le [guide du relais Mater-IA](speed-eating-ia.md).

## Compilation et vérifications

Dans Unity, **Cannibal Café → Vérifier Speed Eating** exécute les contrôles de validation des comptes, des personnages et du déroulé des manches. **Cannibal Café → Compiler Speed Eating Windows** produit `Builds/SpeedEating/CannibalCafe.exe`. La fenêtre démarre au format portrait et tu peux la redimensionner. Pour déplacer le jeu, conserve tout son dossier. Les versions standard de MainLobby utilisent le relais public du projet. Pour employer un autre relais HTTPS, définis `CANNIBALCAFE_RELAY_URL` avant de lancer Unity.

### APK Android

Avec Unity 6000.0.60f1, installe Android Build Support, le SDK, le NDK et OpenJDK. Active le profil Android avec IL2CPP et ARM64, puis lance **Cannibal Café → Compiler Speed Eating Android (APK)**. Le résultat est `Builds/Android/CannibalCafe.apk`. La compilation inclut seulement MainLobby, active le portrait et restaure les réglages de l’éditeur à la fin. L’APK utilise la signature locale configurée dans Unity. Une distribution en boutique demande une clé de publication gérée par le studio.

### Scénarios de test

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

Le journal doit contenir `DINNER SMOKE PASSED`. Le parcours contrôle aussi la saisie des comptes, les réactions, l’indicateur de frappe et les bords des panneaux. Après une pause simulée de 72 s, il vérifie le chrono, le vote, le brouillon et les messages. Deux autres contrôles vérifient que la commande et la confirmation de l’addition restent enregistrées pendant une reconnexion.

Sous Windows, le test local injecte des touches dans le système de saisie Unity, vérifie le retour OAuth sur boucle locale avec des valeurs fictives et capture les images de début, milieu et fin de boucle. Le journal doit aussi afficher `DINNER KEYS account passed` et `DINNER DESKTOP OIDC LOCAL PASSED`. L’option `-cafeStill` teste les mouvements réduits sans modifier les préférences enregistrées. Avec un fichier de configuration publique à côté du lecteur de test, l’option `-cafeGoogleUi` contrôle les boutons d’ouverture et d’annulation sans appeler Google ni PlayFab.

La méthode séparée `SpeedEatingBuild.AndroidTest` produit `Builds/Android-QA/CafeProbe.apk`. Sans argument, ce lecteur permet d’essayer le clavier sur des formulaires fictifs et dans le chat, sans créer de compte. N’utilise que des valeurs fictives.

Pour tester Photon, donne le même GUID de 32 caractères sans tirets à l’activité Android via l’extra `cafeProbe` et au lecteur Windows de test avec `-asGuest -cafeProbe GUID`. Pour inverser les rôles, ajoute l’extra booléen `cafeGuest` à Android et enlève `-asGuest` sur Windows. L’option `-localDialogue` sur l’hôte Windows permet de tester le dialogue de secours sans consommer le quota du relais.

Ces clients de diagnostic utilisent deux identités temporaires et une version isolée en région Europe. Ils jouent deux manches, interrompent tour à tour leur connexion, ouvrent l’addition et reviennent au menu après la victoire. Les deux journaux doivent afficher `DINNER PROBE PASSED`. Ce scénario est absent de l’APK et du lecteur Windows standard.
