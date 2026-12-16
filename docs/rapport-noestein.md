# Cannibal Café · Android et Windows pour Noestein

16 décembre 2026 · Branche `test-AI` · [Code testé `88ba367`](https://github.com/NoeINGLEBERT/CannibalCafe/commit/88ba3676b16fe625125a32a702128ac47318f080) · [Rapport illustré](../output/pdf/cannibal-cafe-rapport-noestein.pdf)

**La discussion dure maintenant une minute.** Les 30 secondes de découverte de la fiche sont conservées. À six participants, les cinq rencontres d’une manche prennent donc 7 min 30 s. La carte affiche **15 min+** car les premières commandes qui peuvent éliminer quelqu’un arrivent à la fin de la deuxième manche, hors menus et pauses.

## Ce qui change à l’écran

| Retour | Comportement à vérifier |
| --- | --- |
| Accueil et cadres | Le visuel remplit le haut de l’écran jusqu’au bord. Les commandes restent dans la zone utile. Les fonds des panneaux s’étendent au-delà des bords et les angles arrondis sont réservés aux contrôles. |
| Compte | Le champ actif prend un contour rouge et masque son indication. Entrée ou Terminé ferme le clavier en conservant la saisie. Seuls les boutons valident. Le bouton Show permet de relire le mot de passe. |
| Animation et son | Tu peux passer l’ouverture animée d’un toucher. Les changements de page, les fiches, les votes, l’arrivée des messages, la fin du chrono et l’addition ont leurs propres mouvements ou sons. **Profile** permet de couper le son et de réduire les animations. |
| Chat | Les trois points apparaissent dans une bulle pendant la saisie. Entre joueurs, le brouillon reste local. Un personnage simulé prend un temps de lecture puis rédige une réponse. Il tient compte des messages successifs avant de l’envoyer. |
| Vote et emojis | Seul le cœur choisi reste visible. Touche-le une seconde fois pour changer d’avis. Utilise le clavier du téléphone ou le bouton sourire pour les 12 réactions rapides. |
| Changement d’application | La partie attend le joueur absent. Au retour, le jeu vérifie la connexion au salon avant de relancer le chrono. Le vote, les rôles et les 24 derniers messages de la rencontre sont conservés. |

## Les personnages

Les fiches et les messages utilisent les mêmes habitudes d’écriture. Le relais demande des réponses concrètes à chaque question, garde les souvenirs du personnage qui parle et filtre les répétitions. Les trois routes de Speed Eating sont déployées sur Mater-IA. Sur une série de six demandes de dialogue fictives par HTTPS, le temps de réponse médian mesuré a été de **706 ms** avant la simulation de frappe. Le personnage a identifié l’écharpe bleue oubliée par Sam. Cette mesure dépend de la charge et du modèle déjà en mémoire.

Si une réponse de fiche est rejetée, le jeu demande un nouvel essai. Si le service est indisponible ou que la réponse reste inutilisable, le jeu utilise le dialogue local. Le journal signale alors `Speed Eating uses local lines` lorsque le relais renvoie une erreur. Au second rendez-vous du test local, Beverley s’est souvenue de la demande de conseil musical du premier tour et a recommandé Nina Simone. Les échanges entre deux joueurs passent uniquement par Photon.

## Ce qui a été vérifié

| Essai | Résultat et portée |
| --- | --- |
| Android | APK ARM64 compilé et installé sur l’émulateur officiel Android 15. Saisie et fermeture du clavier, champ masqué, contour rouge, changement de panneau et emojis testés avec Gboard. |
| Photon | Deux clients dans des salons isolés avec des identités de test. Android hôte et Windows invité ont joué cinq rencontres avec Mater-IA jusqu’à la commande. En inversant les rôles, ils ont joué deux manches avec les dialogues locaux jusqu’à la victoire et au retour au menu. |
| Reprise | Deux passages en arrière-plan sur Android, 78 s comme hôte et 45 s comme invité. Le chat et le temps restant ont été conservés. Une coupure volontaire de chaque client a également été récupérée. Les emojis et le signal de saisie ont été reçus. |
| Windows | Le client x64 compilé a démarré depuis le ZIP extrait. Les parcours avec l’autre joueur simulé couvrent deux manches comme hôte et comme invité. Contrôle des bords de l’écran, de la reprise du brouillon et du vote, des commandes, du glissement de la couverture, de la victoire et du retour au menu. Formats testés de 360 × 640 à 960 × 800, avec deux écrans allongés de 432 × 1024 et 480 × 1066. |
| Règles et contenu | 400 calendriers, 80 parties simulées, 64 groupes de six personnages et 27 tests Python du relais. |

**Limites de la reprise.** La fenêtre de reconnexion est de 120 s par joueur. Si les deux connexions disparaissent, Photon conserve le salon vide au plus 60 s. Une fermeture forcée du jeu, en particulier la perte du processus hôte, peut mettre fin à la partie. Le jeu ne sauvegarde pas une partie complète dans **Orders**.

## Prochain essai sur deux téléphones

1. Installe la même version sur deux appareils et utilise deux comptes PlayFab différents dans la même région Photon. Sur un nouvel appareil, un compte existant peut passer par **Already registered? Log in**.
2. Sur le premier, choisis **Host → Speed Eating → Host a Speed Eating Event! → Dinner for Two → Yes**. Sur le second, passe par **Menu → Love at first bite...**, sélectionne l’hôte et confirme **Join**. Les deux joueurs donnent leur accord et confirment leur rôle.
3. Envoie deux messages courts à la suite. Relis le profil et compare la réponse à son style. Essaie une réaction, change d’application, puis vérifie le temps, le vote et les messages à ton retour.
4. Utilise **Skip a Meal** au premier tour. Au deuxième, compare les additions. Une cible commune apparaît une fois et une élimination mutuelle donne un match nul. Le glissement vers la gauche ouvre l’addition.

Les essais avec deux comptes réels sur téléphones physiques restent à faire. La connexion Google demande une configuration OAuth et OpenID dans PlayFab. L’APK utilise la signature Android locale de test. L’exécutable Windows est non signé. La publication en boutique, les tables à trois ou quatre joueurs, *The Matchwaiter’s Cut* et le portage iOS restent séparés de cette livraison.

[Guide de jeu et de compilation](speed-eating.md) · [Comptes et Google](comptes.md) · [Profils et dialogues Mater-IA](speed-eating-ia.md)
