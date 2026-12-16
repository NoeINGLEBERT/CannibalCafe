# Cannibal Café · Android et Windows pour Noestein

16 décembre 2026 · Branche `test-AI` · [Code testé `ec68117`](https://github.com/NoeINGLEBERT/CannibalCafe/commit/ec68117a9a500f9f3b5082baa175eddaf7a4dda5) · [Rapport illustré](../output/pdf/cannibal-cafe-rapport-noestein.pdf)

**La discussion dure maintenant une minute.** Les 30 secondes de découverte de la fiche sont conservées. À six participants, les cinq rencontres d’une manche prennent donc 7 min 30 s. La carte affiche **15 min+**. Les premières commandes qui peuvent éliminer quelqu’un arrivent après deux manches, soit au moins 15 minutes hors menus et pauses.

## Ce qui change à l’écran

| Retour | Comportement à vérifier |
| --- | --- |
| Accueil et cadres | La photo remplit le haut de l’écran. Un mouvement de caméra et de lumière reprend en continu toutes les 12 secondes. Le liseré rouge se dessine autour du champ actif en un quart de seconde. Les champs, les boutons, les bulles, les portraits et les trois points ont des contours lissés. Le fond de la fenêtre d’invitation couvre les deux bords, y compris en paysage. |
| E-mail | Avec **Entrée** ou la flèche du clavier Android, une adresse valide mène au mot de passe. Si son format est incorrect, le message indique quoi corriger. Le texte indicatif disparaît dès que tu sélectionnes un champ. Un clic ailleurs garde la saisie et ne valide rien. |
| Windows | **Tab** et **Maj+Tab** déplacent le focus. **Entrée** passe du pseudo au mot de passe, puis confirme. **Échap** revient à l’adresse et efface le mot de passe. Dans le chat, **Entrée** envoie ton message et replace le curseur dans le champ. |
| Android | **Terminé** sur le pseudo ou le mot de passe ferme le clavier. Utilise le bouton du jeu pour confirmer. Dans le chat, la touche d’envoi de Gboard envoie le message. **Retour** ferme le clavier et conserve ton brouillon. |
| Animation et son | Tu peux passer l’ouverture animée d’un toucher. Les changements de page, les fiches, les votes, l’arrivée des messages, la fin du chrono et l’addition ont leurs propres mouvements ou sons. **Profile** permet de couper le son et de réduire les animations. |
| Chat | Les trois points apparaissent dans une bulle pendant la saisie. Entre joueurs, le brouillon reste local. Un personnage simulé prend un temps de lecture puis rédige une réponse. Il tient compte des messages successifs avant de l’envoyer. |
| Vote et emojis | Seul le cœur choisi reste visible. Touche-le une seconde fois pour changer d’avis. Utilise le clavier du téléphone ou le bouton sourire pour les 12 réactions rapides. |
| Changement d’application | La partie attend le joueur absent. Au retour, le jeu vérifie la connexion au salon avant de relancer le chrono. Le vote, les rôles et les 24 derniers messages de la rencontre sont conservés. |

## Les personnages

Lors de l’[essai de fiches](https://github.com/NoeINGLEBERT/CannibalCafe/commit/9ae0f515ce730e9103f2e9091dcddcddff2030e8), Mater-IA a généré douze profils avec douze styles différents. Les douze ont été acceptés dès la première demande. Les captures de la partie en réseau ont été prises avant les dernières retouches des dialogues, des trois points et de la bordure des emojis. Les tests automatiques vérifient la forme des réponses et repèrent certaines fautes de construction. La justesse et le naturel de chaque réplique restent à évaluer en jouant.

Les fiches et les messages utilisent les mêmes habitudes d’écriture. Le relais tient compte des douze amorces de la troisième réponse, garde les souvenirs du personnage qui parle et filtre les répétitions. Pour les quatre messages entre deux personnages simulés, le modèle reçoit un seul sujet de la fiche du partenaire et les souvenirs communs de ce duo. Le relais retire le nom de l’auteur quand le modèle le répète devant une réplique.

Pour les questions musicales, le relais demande au modèle de citer un artiste ou un morceau. Pendant l’essai sur Android, Rodney a conseillé Bon Iver et décrit le son qui lui plaisait. Les trois routes de Speed Eating sont déployées sur Mater-IA.

Pendant les essais, un personnage a retrouvé la bonne écharpe mais l’a attribuée au joueur. Le [correctif du relais](https://github.com/NoeINGLEBERT/CannibalCafe/commit/7c196842ecad4b1a7b2606515a1f20ec9042928c) reprend le message d’origine lorsqu’il détecte cette confusion. Sur deux séries de six messages fictifs envoyés par HTTPS, les délais médians ont été de **829 ms** et **814 ms** avant la simulation de frappe. Le personnage a identifié l’écharpe bleue oubliée par Sam. Le message le plus lent de ces deux séries a pris 917 ms. Ces délais dépendent de la charge et du démarrage du modèle. La création d’une fiche est mesurée séparément.

Certaines fiches restent longues et un personnage peut encore confondre un détail de sa propre fiche avec celui de son partenaire. Lors d’un essai isolé, le relais a rejeté un échange entre personnages. Les dix essais suivants du même scénario ont produit les quatre messages attendus.

Le jeu effectue un nouvel essai si le relais refuse une fiche générée. Si le service est indisponible ou que la réponse reste inutilisable, le jeu utilise le dialogue local. Le journal signale `Speed Eating uses local lines` lorsque le relais renvoie une erreur. Lors de l’essai hors ligne, Beverley s’est souvenue au deuxième rendez-vous de la demande de conseil musical du premier. Les recommandations locales donnent maintenant un morceau et un artiste. Les échanges entre deux joueurs passent uniquement par Photon.

## Ce qui a été vérifié

| Essai | Résultat et portée |
| --- | --- |
| Android | APK ARM64 compilé et installé sur l’émulateur officiel Android 15. Avec Gboard, essais de l’adresse, de la touche Retour, du mot de passe masqué, des changements de panneau, des emojis et de la touche d’envoi. |
| Photon | Deux clients dans des salons isolés avec des identités de test. Android hôte et Windows invité ont joué cinq rencontres avec Mater-IA jusqu’à la commande. Avec les rôles inversés, les deux appareils ont aussi terminé dix rencontres et deux additions, puis sont revenus au menu. Ce parcours a réussi avec les dialogues locaux, puis avec Mater-IA. Le journal de cette dernière partie ne signale aucun recours aux répliques locales. |
| Reprise | Passages en arrière-plan sur Android, 78 s comme hôte et 45 s comme invité. Lors d’un autre essai avec le clavier ouvert, le brouillon « Encore » a été retrouvé intact après 7 s. Le chat et le temps restant ont été conservés. Une coupure volontaire de chaque client a également été récupérée. Les emojis et le signal de saisie ont été reçus. |
| Windows | Le client x64 compilé a démarré depuis le ZIP extrait. Les parcours avec l’autre joueur simulé couvrent deux manches comme hôte et comme invité. Contrôle des bords de l’écran, de la reprise du brouillon et du vote, des commandes, du glissement de la couverture, de la victoire et du retour au menu. 196 captures sur sept formats, de 360 × 640 à 1920 × 1080, dont 480 × 1001, 432 × 1024, 480 × 1066, 960 × 800 et 1080 × 1083. À 0 et à 12 s, les images de la bannière sont identiques au pixel près. Le mode de réduction des animations la fige. |
| Google | Sous Windows, retour local du navigateur simulé, vérification PKCE, annulation et refus d’un retour invalide. Essai du bouton en configuration fictive. La connexion à Google puis à PlayFab avec les clients du studio reste à tester. |
| Règles et contenu | 400 calendriers, 80 parties simulées, 64 groupes de six personnages et 36 tests Python du relais. |

**Limites de la reprise.** La fenêtre de reconnexion est de 120 s par joueur. Si les deux connexions disparaissent, Photon conserve le salon vide au plus 60 s. Une fermeture forcée du jeu, en particulier la perte du processus hôte, peut mettre fin à la partie. Le jeu ne sauvegarde pas une partie complète dans **Orders**.

## Prochain essai sur deux téléphones

1. Installe la même version sur deux appareils et utilise deux comptes PlayFab différents dans la même région Photon. Choisis **Log in with e-mail** pour un compte existant ou **Create an account** pour une inscription.
2. Sur le premier, choisis **Host → Speed Eating → Host a Speed Eating Event! → Dinner for Two → Yes**. Sur le second, passe par **Menu → Love at first bite...**, sélectionne l’hôte et confirme **Join**. Les deux joueurs donnent leur accord et confirment leur rôle.
3. Envoie deux messages courts à la suite. Relis le profil et compare la réponse à son style. Essaie une réaction, change d’application, puis vérifie le temps, le vote et les messages à ton retour.
4. Utilise **Skip a Meal** au premier tour. Au deuxième, compare les additions. Une cible commune apparaît une fois et une élimination mutuelle donne un match nul. Le glissement vers la gauche ouvre l’addition.

## Ce qui reste à faire

Les essais avec deux comptes réels sur téléphones physiques restent à faire. Pour activer Google, suis le [guide du studio](google-noestein.md). Il détaille les clients OAuth, les connexions OpenID PlayFab, l’empreinte de l’APK et le fichier de configuration Windows. En attendant, le bouton Google reste masqué. L’APK utilise la signature Android locale de test. L’exécutable Windows est non signé. La publication en boutique, les tables à trois ou quatre joueurs, *The Matchwaiter’s Cut* et le portage iOS restent séparés de cette livraison.

[Guide de jeu et de compilation](speed-eating.md) · [Comptes et Google](comptes.md) · [Profils et dialogues Mater-IA](speed-eating-ia.md)
