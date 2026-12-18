# Jouer à Speed Eating

Le prototype utilise les panneaux et les prefabs de `MainLobby`. En mode Play, `CafeLobby` relie les formulaires de compte, les onglets, les salons et les vues de jeu. Le gestionnaire de réseau de l’ancienne interface est désactivé dans cette scène. La scène et le build de Fellowship restent séparés.

## Partie à deux

1. Utilise deux appareils ou l’éditeur Unity et le lecteur Windows, avec deux comptes PlayFab différents. Utilise la même version du jeu sur les deux appareils. Speed Eating connecte automatiquement les deux joueurs à la région Europe (`eu`). Les clients 0.1.2 et 0.1.3 partagent les salons `v4`. Ils ne voient pas les salons `v3` de la version 0.1.1.
2. Saisis ton adresse puis choisis **Log in with e-mail** ou **Create an account**. Pour lancer l’action principale, appuie sur **Entrée** sous Windows ou sur la **flèche** du clavier Android. Les [réglages des comptes](https://github.com/NoeINGLEBERT/CannibalCafe/blob/test-AI/docs/comptes.md) détaillent le parcours par plateforme et la restauration de session. Noestein peut [activer Google](google-noestein.md) avec les accès du studio.
3. Sur le premier appareil, choisis **Host → Speed Eating → Host a Speed Eating Event! → Dinner for Two → Yes**. Sur le second, choisis **Menu → Love at first bite...**, sélectionne le pseudo de l’hôte, puis **Join**. La liste s’ouvre directement si ce compte a déjà choisi le mode sur cet appareil. Le bouton rond en haut à droite permet de changer de mode. **Échap** ou **Retour** annule le changement.
4. Le verre se remplit au son du liquide à mesure que les six profils sont créés. Le tintement accompagne une légère inclinaison quand le verre est plein. Chaque joueur peut donner ou retirer son accord. Une fois les deux accords reçus et le verre plein, le salon se ferme. Repère la ligne **Your voice** sur ta carte. Elle te donne un exemple de la manière d’écrire de ton personnage. Ouvre **Read More**, retiens une anecdote à raconter, puis touche **Confirm Reservation**.
5. Le portrait et le nom de ton interlocuteur apparaissent pendant **2,6 secondes**. Les **90 secondes** de discussion commencent ensuite. Touche son nom ou son portrait en haut pour relire sa fiche. Ton portrait en bas à droite ouvre ton propre rôle avec **Your voice**. **Back to chat** te ramène à ton brouillon. Le chrono continue pendant la lecture. La flèche d’envoi apparaît dans le champ dès que tu saisis du texte ou un émoji. Le sourire ouvre les réactions rapides. Les cœurs modifient l’ordre des rencontres suivantes. Le vote masque l’autre icône. Touche à nouveau ton choix pour l’annuler.
6. Au premier tour, utilise **Skip a Meal**. Aux tours suivants, tu peux choisir une personne pour passer commande quand le délai le permet. Fais glisser la couverture de l’addition vers la gauche. La flèche de confirmation apparaît dès l’ouverture du carnet. À la fin, les deux portraits révèlent qui a commandé qui. Si chacun a choisi l’autre, vous partagez le repas et terminez à égalité. La carte se termine par **Bon appétit** entre deux traits rouges. **Return to Menu** quitte le salon.

La carte affiche **15 min+**. Avec six participants, une manche de cinq rencontres dure 7 min 43. Les deux premières manches durent 15 min 26 hors pauses, commandes et menus. On peut éliminer quelqu’un à la fin de la deuxième manche.

## Ton profil

Les seize portraits de **Profile** sont indépendants du rôle distribué à table. **Dinners** compte les parties terminées et **Wins** les victoires. Le jeu enregistre ces compteurs et ton solde **Meat** sur cet appareil, séparément pour chaque compte.

Le poids fictif du personnage est tiré entre 50 et 100 kg. Lis-le sur sa fiche et à droite de son nom sur l’addition. À la fin du dîner, tu gagnes le poids des personnages que tu as commandés et tu perds le poids de ton propre personnage s’il a été mangé. Si vous commandez la même personne, vous gagnez chacun son poids et une seule ligne apparaît sur l’addition. Une élimination mutuelle peut donc te laisser un solde positif ou une dette. Ce score ne change ni les rencontres ni la victoire. Les anciennes statistiques de rendez-vous ne donnent aucun kilo.

Sous **Preferences**, fais glisser **Music** pour le morceau original et **Effects** pour les sons du jeu. Sur Windows, sélectionne un curseur avec **Tab** et ajuste-le avec les flèches. **Sound** coupe ou réactive l’ensemble en conservant les deux réglages. **Reduced motion** réduit les animations. Les préférences sonores sont communes à cet appareil.

La reprise d’une ancienne partie via **Orders**, les tables de trois ou quatre joueurs et **The Matchwaiter’s Cut** restent indisponibles.

## Navigation

Sur Windows, **Tab** et **Maj+Tab** déplacent la sélection. **Espace** ou **Entrée** active un bouton sélectionné. **Échap** ferme la boîte de dialogue, la fiche ou le volet actif sans quitter la table. Dans le chat, Entrée envoie un message et laisse le curseur dans le champ. La **flèche gauche** ouvre l’addition dès que la couverture est prête.

La photo et le titre de l’accueil restent immobiles. Le contour des champs s’anime au focus. **Reduced motion** rend ce changement immédiat. Les arrondis des champs, des boutons, des bulles et des vignettes de portrait restent lissés. Sur Android, le clavier du chat accepte les emojis, y compris les combinaisons reconnues par la police système. La touche d’envoi de Gboard envoie le message. Retour ferme le clavier en conservant le brouillon.

## Choix de fonctionnement

- L’hôte Photon tient l’horloge de la partie et envoie à chaque siège ses propres changements de phase. À la réservation, chaque joueur reçoit uniquement l’indication d’écriture de son rôle. Il peut la relire dans sa propre fiche pendant la discussion. L’identité du personnage de l’autre joueur reste cachée jusqu’au résultat. Cette architecture suppose un hôte de confiance.
- Les deux joueurs choisissent sur la même liste de survivants. Une cible commune n’apparaît qu’une fois sur l’addition. Si les deux joueurs s’éliminent mutuellement, la partie se termine sans vainqueur.
- Changer d’application envoie un signal de pause à l’autre joueur. La partie reprend avec les mêmes rôles, le temps restant, le vote et les 24 derniers messages de la rencontre. Le clavier ne déclenche pas cette pause. En cas de coupure, la reprise automatique tente de rejoindre le même salon. La fenêtre de reconnexion est de 120 s par joueur. Un salon entièrement vide est conservé 60 s au plus. Si Android arrête le processus hôte, la partie en mémoire est perdue.
- Un invité qui quitte volontairement avant la distribution libère sa place. Si l’hôte quitte ou si un joueur abandonne après la distribution, le client restant revient au menu. Aucun transfert des souvenirs à un nouvel hôte n’est prévu.
- Les conversations entre joueurs passent par Photon. Pour les personnages simulés, le relais reçoit les données utiles au dialogue. Mater-IA génère toutes les réponses des fiches et les messages des personnages. Les deux clients doivent utiliser la version Photon `SpeedEating.v4`. Si le service ne répond plus, la partie se met en pause. L’un ou l’autre joueur peut choisir **Try again** pour reprendre la génération ou **Leave table** pour quitter. Consulte le [guide du relais Mater-IA](speed-eating-ia.md).

## Compilation et vérifications

Dans Unity, **Cannibal Café → Vérifier Speed Eating** exécute les contrôles de validation des comptes, des personnages et du déroulé des manches. **Cannibal Café → Compiler Speed Eating Windows** produit `Builds/SpeedEating/CannibalCafe.exe`. La fenêtre démarre au format portrait et tu peux la redimensionner. Pour déplacer le jeu, conserve tout son dossier. Les versions standard de MainLobby utilisent le relais public du projet. Pour employer un autre relais HTTPS, définis `CANNIBALCAFE_RELAY_URL` avant de lancer Unity.

### APK Android

Avec Unity 6000.0.60f1, installe Android Build Support, le SDK, le NDK et OpenJDK. Active le profil Android avec IL2CPP et ARM64, puis lance **Cannibal Café → Compiler Speed Eating Android (APK)**. Le résultat est `Builds/Android/CannibalCafe.apk`. La compilation inclut seulement MainLobby, active le portrait et restaure les réglages de l’éditeur à la fin. L’APK utilise la signature locale configurée dans Unity. Une distribution en boutique demande une clé de publication gérée par le studio.

Les méthodes de compilation Windows et Android reconstruisent la scène pour éviter de réutiliser celle d’un lecteur de diagnostic. Sur les deux plateformes, le contrôle final relit directement `level0` dans le client produit et vérifie l’adresse HTTPS attendue. Recherche `Speed Eating release relay verified in MainLobby.` dans le journal de compilation de la version standard. En cas d’échec, ne distribue pas l’archive produite.

### Scénarios de test

Le scénario automatisé utilise une compilation séparée qui remplace le deuxième joueur et l’horloge. Il vérifie les zones de clic et les transitions sur deux manches avec les ressources réelles de la scène, sans se connecter aux services. Il écrit ses captures à côté du lecteur de test en mode graphique. La définition `CANNIBALCAFE_TEST_PLAYER` est réservée à ce build. Les lecteurs de diagnostic démarrent en sourdine, sans écrire dans les préférences sonores. Sous Windows, tu peux aussi lancer le client standard avec `-noaudio` pour un essai silencieux.

Depuis la racine du dépôt, ferme l’éditeur puis lance ces commandes PowerShell.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.60f1\Editor\Unity.exe'
& $unity -batchmode -noaudio -nographics -quit -projectPath "$PWD" -buildTarget Win64 `
    -executeMethod CannibalCafe.SpeedEating.SpeedEatingBuild.TestPlayer -logFile - | Out-Host
$test = '.\Builds\SpeedEating-Check\CannibalCafe.exe'
& $test -batchmode -noaudio -screen-fullscreen 0 -screen-width 480 -screen-height 980 -asGuest -logFile - | Out-Host
& $test -batchmode -noaudio -screen-fullscreen 0 -screen-width 960 -screen-height 800 -logFile - | Out-Host
```

Le journal doit contenir `DINNER SMOKE PASSED`. Le parcours contrôle aussi la saisie des comptes, les réactions, l’indicateur de frappe et les bords des panneaux. Après une pause simulée de 102 s, il vérifie le chrono, le vote, le brouillon et les messages. Deux autres contrôles vérifient que la commande et la confirmation de l’addition restent enregistrées pendant une reconnexion.

Sous Windows, le test local injecte des touches dans le système de saisie Unity, vérifie le retour OAuth sur boucle locale avec des valeurs fictives et capture deux images de l’accueil au repos. Vérifie que `welcome.png` et `still.png` sont identiques. Le parcours ouvre aussi le profil, change le portrait, revient sur le dernier mode, essaie le bouton de changement et vérifie que les statistiques restent séparées entre deux comptes. Le journal doit aussi afficher `DINNER KEYS account passed` et `DINNER DESKTOP OIDC LOCAL PASSED`. Le test commande l’autre joueur et vérifie la victoire. `-cafeDraw` provoque une commande mutuelle et `-cafeLoss` une défaite. Chaque fin doit produire `DINNER MATCH PASSED` avec le solde de viande attendu. L’option `-cafeStill` teste les mouvements réduits sans modifier les préférences enregistrées. Avec un fichier de configuration publique à côté du lecteur de test, l’option `-cafeGoogleUi` contrôle les boutons d’ouverture et d’annulation sans appeler Google ni PlayFab.

La méthode séparée `SpeedEatingBuild.AndroidTest` produit `Builds/Android-QA/CafeProbe.apk`. Sans argument, ce lecteur permet d’essayer le clavier sur des formulaires fictifs et dans le chat, sans créer de compte. N’utilise que des valeurs fictives.

Pour vérifier le délai du premier message, la deuxième bulle, son interruption et la restauration des messages, ajoute `-cafeDates` au lecteur de diagnostic Windows. La simulation de panne garde deux fiches déjà reçues et suspend ensuite la discussion pendant plus de 90 secondes. Le journal doit afficher `DINNER MODEL PAUSE PASSED`, `DINNER CROSSING PASSED`, `DINNER TIMING PASSED` et `DINNER INTERRUPTION PASSED`. Les scénarios vérifient également une réponse qui croise une question, la frappe simultanée, une correction avant envoi et le refus d’accélérer un paragraphe en fin de rencontre. L’option complémentaire `-cafeRelay` fait jouer quatre rendez-vous fictifs et leurs retrouvailles. Indique l’adresse HTTPS du relais dans `CANNIBALCAFE_RELAY_URL`. Vérifie les lignes `DINNER SAMPLE` et `DINNER DIALOGUE PASSED`. Les deux interruptions avant `DINNER TIMING PASSED` font partie de la simulation. Ajoute `-cafeCards` avec `-cafeDates -cafeRelay` pour enregistrer les six fiches générées et contrôler le débordement des textes.

Lance séparément le lecteur Windows de diagnostic avec `-batchmode -noaudio -cafeLoop`. Le test garde le son coupé, positionne la lecture une seconde avant la fin et vérifie que le curseur repart au début du même morceau. Le journal doit afficher `DINNER MUSIC LOOP PASSED`.

Pour tester Photon, donne le même GUID de 32 caractères sans tirets à l’activité Android via l’extra `cafeProbe` et au lecteur Windows de test avec `-asGuest -cafeProbe GUID`. Pour inverser les rôles, ajoute l’extra booléen `cafeGuest` à Android et enlève `-asGuest` sur Windows. L’option `-cafeOutage` sur l’hôte Windows simule une panne pendant une discussion. L’invité touche automatiquement **Try again** après huit secondes et les journaux indiquent `DINNER PROBE service restored`. Ce scénario appelle le vrai modèle pour chaque réponse.

Ces clients de diagnostic utilisent deux identités temporaires et une version isolée en région Europe. Ils jouent deux manches, interrompent tour à tour leur connexion, ouvrent l’addition et reviennent au menu après la victoire. Les deux journaux doivent afficher `DINNER PROBE PASSED`. Ce scénario est absent de l’APK et du lecteur Windows standard.
