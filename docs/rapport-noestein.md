# Cannibal Café · Android et Windows pour Noestein

16 décembre 2026 · Branche `test-AI` · [Client `8079275`](https://github.com/NoeINGLEBERT/CannibalCafe/commit/8079275b6d79d1fd97f6898bc35a69ed2910a855) · [Relais `8adbeb3`](https://github.com/NoeINGLEBERT/CannibalCafe/commit/8adbeb3d6f408137ee727ed9e3d1ac4b8ab1197d) · [Rapport illustré](../output/pdf/cannibal-cafe-rapport-noestein.pdf)

**Pour jouer à deux, installe la même version sur les deux appareils et connecte-toi par e-mail.** Le kit contient l’APK ARM64 et le dossier Windows x64. Les salons `SpeedEating.v3` sont séparés des anciennes versions du protocole. Les [instructions pour Google](google-noestein.md) sont prêtes pour le studio.

**Mater-IA écrit les anecdotes, les premières approches, les réponses et les retrouvailles.** Sur les quatre dernières parties, les personnages ont repris le bon indice dès leur premier message dans 32 retrouvailles sur 32. Le modèle peut encore répéter une idée, attribuer une phrase à la mauvaise personne ou inventer un détail. Si une génération échoue, les deux appareils affichent une pause avec deux choix, **Try again** et **Leave table**.

**La discussion dure une minute.** Les 30 secondes de découverte de la fiche sont conservées. À six participants, les cinq rencontres d’une manche prennent donc 7 min 30 s. La carte affiche **15 min+**. Les premières commandes qui peuvent éliminer quelqu’un arrivent après deux manches, soit au moins 15 minutes hors menus et pauses.

## Ce qui change à l’écran

| Retour | Comportement à vérifier |
| --- | --- |
| Accueil et cadres | La photo remplit le haut de l’écran et reste immobile, comme le titre. Le liseré rouge se dessine autour du champ actif en un quart de seconde. Les champs, les boutons, les bulles, les portraits et les trois points ont des contours lissés. Le fond de la fenêtre d’invitation couvre les deux bords, y compris en paysage. |
| E-mail | Avec **Entrée** ou la flèche du clavier Android, une adresse valide mène au mot de passe. Si son format est incorrect, le message indique quoi corriger. Le texte indicatif disparaît dès que tu sélectionnes un champ. Un clic ailleurs garde la saisie et ne valide rien. |
| Windows | **Tab** et **Maj+Tab** déplacent le focus. **Entrée** passe du pseudo au mot de passe, puis confirme. **Échap** revient à l’adresse et efface le mot de passe. Dans le chat, **Entrée** envoie ton message et replace le curseur dans le champ. |
| Android | **Terminé** sur le pseudo ou le mot de passe ferme le clavier. Utilise le bouton du jeu pour confirmer. Dans le chat, la touche d’envoi de Gboard envoie le message. **Retour** ferme le clavier et conserve ton brouillon. |
| Animation et son | Tu peux passer l’ouverture animée d’un toucher. Les changements de page, les fiches, les votes, l’arrivée des messages, la fin du chrono et l’addition ont leurs propres mouvements ou sons. **Profile** permet de couper le son et de réduire les animations. |
| Profile | Le pseudo provient du compte PlayFab. Choisis l’un des 16 portraits. Les compteurs de dîners, de rendez-vous et de victoires changent à la fin de la partie. Le portrait et les compteurs restent sur cet appareil, séparés par compte. |
| Menu | Reviens sur le même mode en changeant d’onglet ou après un redémarrage. Pour le changer, touche le bouton rond au trait fin en haut à droite. Retour ou Échap annule le changement. |
| Chat | Les trois points apparaissent dans une bulle pendant la saisie. Entre joueurs, le brouillon reste local. Un personnage simulé prend un temps de lecture puis rédige une réponse. Il tient compte des messages successifs avant de l’envoyer. |
| Vote et emojis | Seul le cœur choisi reste visible. Touche-le une seconde fois pour changer d’avis. Utilise le clavier du téléphone ou le bouton sourire pour les 12 réactions rapides. |
| Changement d’application | La partie attend le joueur absent. Au retour, le jeu vérifie la connexion au salon avant de relancer le chrono. Le vote, les rôles et les 24 derniers messages de la rencontre sont conservés. |

## Ce que Mater-IA a réellement écrit

[**Comparer trois tirages pour les mêmes personnages**](../output/html/cannibal-cafe-trois-tirages.html) · Télécharge le fichier HTML et ouvre-le dans ton navigateur. Choisis l’un des six rôles pour lire ses trois fiches côte à côte. Pour les quatre personnages simulés, tu peux aussi comparer leur entrée en matière, leur réponse au même message et les retrouvailles. La page fonctionne hors ligne.

Sur le relais du jeu `8adbeb3`, trois essais sur quatre sont allés au bout. Une fiche a été refusée pendant le deuxième et le jeu s’est mis en pause. Le comparatif présente les trois essais complets, sans retoucher les textes. Les six rôles, les 18 questions et les messages des joueurs sont les mêmes. **53 réponses de fiche sur 54 sont distinctes** après normalisation. Raphael a répondu deux fois « mandatory farm visits ». Pour chacun des quatre personnages simulés, les ouvertures, les réponses au même joueur et les retrouvailles ont changé aux trois essais. Une idée peut revenir sous plusieurs formes, comme la réponse de Ted sur les animaux.

Sous chaque rôle, tu peux aussi ouvrir les trois essais précédents. Ils utilisaient le relais `033eb43` en service isolé sur Mater-IA. Les 18 questions avaient alors reçu trois réponses différentes chacune. Cette comparaison porte sur de petits échantillons. Le modèle peut se répéter. Les captures des tirages proviennent du client `2f4a758`, avant la correction d’affichage des emojis.

Dans le rapport illustré, les bulles rouges suivent le scénario de test du joueur. Les fiches et les réponses claires des personnages ont été générées en cours de partie. Les exemples ci-dessous viennent de plusieurs parties. Le jeu ne les utilise jamais comme répliques.

- **Jeremy, fleuriste**, écrit en minuscules et parle d’une orchidée obstinée. Quand le joueur lui présente son chat Hazel et lui demande s’il a des animaux, Jeremy répond qu’il a une orchidée qui le déteste. À la rencontre suivante, il demande spontanément si Hazel a déjà fait tomber quelque chose du comptoir.
- **Robert, pêcheur**, répond à la même question en parlant de la mer qui mord. Pour une recommandation musicale, il suggère Bon Iver et ajoute dans un second message que c’est assez calme pour les vagues.
- **Catherine, infirmière**, parle de sa tasse bleue dans sa fiche, la reprend en discutant et propose Nina Simone pour se donner de l’énergie.
- **Josephine, thérapeute**, évoque ses gants perdus quand Harold lui confie avoir égaré un carnet rouge dans le train. À la deuxième manche, c’est Harold qui engage la conversation. Josephine le reconnaît et reparle de son carnet. La page 4 du rapport montre les deux rendez-vous sur Android avec le relais `8adbeb3`.

### Comment jouer le rôle

Chaque table regroupe six rôles avec six passions, six styles d’écriture principaux et 18 intitulés de questions distincts. Le joueur découvre une indication de jeu privée, **Your voice**, à la réservation. Mater-IA choisit les anecdotes et reçoit la même consigne de style pour le chat et la fiche. Une question sur une réponse publique peut faire ressortir le bon passage de la fiche.

Un personnage qui prend l’initiative attend entre 3,3 et 6,85 secondes avant de commencer à rédiger. La lecture et la frappe ajoutent un délai. Une réponse peut comprendre deux messages générés ensemble. Les trois points reviennent entre les deux. Si le joueur écrit, la deuxième bulle en attente est annulée. Seuls les messages distribués nourrissent la mémoire, limitée au dîner en cours. Les discussions entre les deux joueurs restent sur Photon.

### Comment les personnages se souviennent de toi

Le relais `8adbeb3` rappelle au modèle le style principal à chaque demande et espace les tics d’écriture. Lors d’un essai précédent, Raphael terminait ses messages par des hashtags. Sur quatre échanges de contrôle après correction, aucun message ne se terminait ainsi. Le relais tient aussi compte du joueur qui prend l’initiative au second tour. Le personnage a repris le bon souvenir quand le joueur lui a demandé s’il se souvenait de lui, aussi bien en ouverture (4 sur 4) qu’en cours de discussion (4 sur 4).

Sur le relais HTTPS du jeu, quatre demandes identiques pour chaque situation ont donné quatre accroches, quatre ouvertures, quatre réponses doubles et quatre retrouvailles distinctes. Les quatre retrouvailles évoquaient le chat du joueur. Deux formulations différentes peuvent exprimer la même idée. Emily a par exemple conseillé Arlo Parks à deux reprises.

**Éviter de se répéter.** Jeremy posait deux fois la même question sur Hazel lorsque le joueur lui demandait s’il se souvenait de lui. Le relais cherche maintenant un autre extrait de leur conversation si le personnage a déjà évoqué un souvenir. Cynthia a ainsi demandé où Hazel aimait s’asseoir, puis s’est rappelé le cœur violet joint au message sur la musique. La page 3 du rapport montre les deux souvenirs. Karla, de son côté, s’est rappelé avoir conseillé Nina Simone et a suggéré Billie Eilish quand le joueur lui a demandé une autre idée.

**Respecter les faits.** Judith se souvenait du carnet perdu, mais demandait au joueur de l’apporter. Le relais repère désormais certaines contradictions en anglais et demande une nouvelle génération au modèle. Ce contrôle ne s’applique plus si le propriétaire signale qu’il a retrouvé l’objet. Avec `033eb43` en service isolé, aucune des huit invitations concernant le carnet ni des quatre concernant une montre n’a demandé d’apporter l’objet perdu. Sur `8adbeb3`, une première série a été interrompue au contrôle d’une invitation. Les deux invitations du nouvel essai ont réussi. Une formulation inhabituelle peut encore échapper à la vérification.

**Donner envie de poser une question.** Le modèle mélangeait parfois des objets liés au métier avec un loisir sans rapport. Pour écrire les trois anecdotes, il reçoit désormais les centres d’intérêt et la façon de parler du personnage. Sa profession reste visible dans la fiche et connue du modèle pendant la discussion. Il peut arriver que le modèle atténue un trait du personnage. Raphael ne met par exemple pas systématiquement un mot en majuscules.

## Quand Mater-IA ne répond pas

Après les tentatives automatiques, le jeu suspend le chronomètre sur les deux appareils. **Try again** reprend la demande interrompue sans recommencer les fiches déjà prêtes. L’hôte comme l’invité peut relancer. **Leave table** permet de quitter. Le jeu ne contient plus de banque de répliques de secours. La reconnexion d’un joueur ne lève pas une pause encore nécessaire pour le modèle.

Le relais accessible depuis Internet a été mis à jour pour 25 000 générations par adresse IP et 50 000 au total par jour UTC, avec 3 600 demandes par session d’une heure. Deux générations peuvent s’exécuter simultanément pour laisser les autres usages de Mater-IA disponibles. Dans une base de test séparée, la passerelle a accepté une réponse en deux bulles et une conversation entre personnages au-delà des anciens seuils de 250 et 500 appels. Le [guide du service](../Services/mater/README.md) décrit les contrôles et les paramètres.

## Ce qui a été vérifié

| Essai | Résultat et portée |
| --- | --- |
| Livraison | Les deux clients standard contiennent l’adresse HTTPS du relais dans leur scène de jeu. Un nouveau contrôle bloque la compilation si Unity réutilise une scène de diagnostic sans cette adresse. Les scénarios et les phrases de test des joueurs sont absents des deux clients. |
| Android | Sur l’APK ARM64 de livraison installé dans l’émulateur officiel Android 15, la flèche de Gboard après l’adresse a bien ouvert le champ de mot de passe. L’accueil au repos est identique au pixel près sur deux captures. **Terminé** ferme le clavier sur le pseudo et le mot de passe masqué. Le bouton du jeu reste nécessaire pour créer le compte. |
| Emojis | Une capture de la cinquième partie a révélé un carré parasite après la tasse de café. Le dernier client conserve les variantes de couleur dans le texte envoyé et masque le caractère invisible qui provoquait ce carré. Sous Android 15, le client de diagnostic affiche les dix emojis de contrôle, dont la tasse, le cœur, un signe de la main avec nuance de peau et une cuisinière. Un emoji choisi dans Gboard est passé du brouillon à une seule bulle. |
| Photon | Deux parties avec Windows hôte et Android invité ont chacune parcouru dix rencontres et deux additions sur des versions successives. Ces parties utilisent deux identités de diagnostic isolées sur le réseau Photon. Le relais génère les dialogues des personnages. Les textes des deux joueurs sont saisis automatiquement. Après correction, la seconde a produit 51 bulles dont dix paires consécutives. Les neuf prises d’initiative sont arrivées entre 7,0 et 12,7 s de temps de jeu. Les huit duos joueur-personnage ont repris le détail attendu à la deuxième rencontre. |
| Android hôte | Avec Android hôte et Windows invité, la troisième partie sur le relais `2915098` a parcouru les dix rencontres et les deux additions sans interruption de service. Les 52 bulles incluent douze réponses doubles. Le premier message de chacune des huit retrouvailles contenait le bon indice, le prénom du chat ou le carnet. Le test vérifie la présence de cet indice. Il ne garantit pas la cohérence de la réponse entière. |
| Quatrième partie | Avec Windows hôte et le relais `033eb43`, les personnages ont envoyé 50 bulles dont sept réponses doubles. Les onze premiers messages à leur initiative sont arrivés entre 9,0 et 13,5 s de jeu. Edith a bien évoqué le souvenir attendu, mais s’est trompée sur la personne qui avait conseillé la musique. |
| Cinquième partie | Avec Android hôte et le relais `8adbeb3` accessible depuis le jeu, les deux appareils ont terminé les dix rencontres et les deux additions. Les personnages ont envoyé 44 bulles, dont six réponses doubles. La seconde bulle est arrivée 2,4 à 3,7 s après la première. Les six prises d’initiative ont demandé entre 9,1 et 13,1 s. Les deux déconnexions provoquées ont été récupérées. |
| Mémoire des duos | Chacun des deux joueurs retrouve les quatre mêmes personnages, soit huit duos par partie. Dans les quatre dernières parties, l’indice attendu était présent dans le premier message de **32 retrouvailles sur 32**. Le contrôle repère le nom du chat ou le carnet. Il ne valide ni le ton ni la justesse de tous les propos. Les deux dernières parties utilisaient le client de diagnostic `2f4a758`, avant la correction d’affichage des emojis. |
| Pause du modèle | La première partie a montré qu’un envoi pouvait se perdre au moment de la suspension. Le correctif conserve les envois déjà partis et le brouillon. À la deuxième partie, l’invité a relancé trois fois avec succès, après une fiche refusée, une panne provoquée et une réponse de chat refusée. Le journal de l’invité et les captures montrent un seul premier envoi à la reprise. |
| Changement d’application | L’hôte Android a passé 25 s en arrière-plan pendant la discussion avec Sophia. Windows a attendu. Le même processus Android a repris le dîner après environ 3 s de reconnexion. Les cinq messages ont été restaurés dans l’ordre et la conversation a conservé son temps restant. Des essais précédents ont duré 78 s comme hôte et 45 s comme invité. Lors d’un autre essai avec le clavier ouvert, le brouillon « Encore » a été retrouvé intact après 7 s. Le chat et le temps restant ont été conservés. Une coupure volontaire de chaque client a également été récupérée. Les emojis et le signal de saisie ont été reçus. |
| Windows | Le client x64 compilé a démarré depuis le ZIP extrait. Les parcours avec l’autre joueur simulé couvrent deux manches comme hôte et comme invité. Contrôle des bords de l’écran, de la reprise du brouillon et du vote, des commandes, du glissement de la couverture, de la victoire et du retour au menu. 196 captures sur sept formats, de 360 × 640 à 1920 × 1080, dont 480 × 1001, 432 × 1024, 480 × 1066, 960 × 800 et 1080 × 1083. Deux captures de l’accueil au repos sont identiques au pixel près dans chaque format. |
| Google | Sous Windows, retour local du navigateur simulé, vérification PKCE, annulation et refus d’un retour invalide. Essai du bouton en configuration fictive. La connexion à Google puis à PlayFab avec les clients du studio reste à tester. |
| Profils | Avec les consignes de `a408508`, le modèle réel de Mater-IA a produit une fiche en anglais acceptée du premier coup pour chacun des 12 styles principaux. La médiane de ces 12 appels directs au modèle était de 837 ms. Ce résultat porte sur un seul tirage dans l’environnement de test. L’acceptation vérifie le format et une partie du contenu. Le naturel reste à apprécier en jouant. |
| Délai du modèle | Pour six messages envoyés en HTTPS au relais `8adbeb3`, la médiane mesurée est de 826 ms et le maximum de 951 ms. Ces mesures ponctuelles incluent le trajet réseau, avec le modèle déjà chargé. Le délai de lecture et de frappe s’ajoute à ce temps. |
| Règles et contenu | 400 calendriers, 80 parties simulées, 64 groupes de six personnages et 54 tests Python du relais en local et sur Mater-IA. Le test de panne maintient la conversation en pause pendant plus d’une minute et contrôle la reprise sans double envoi. |

**Limites de la reprise.** La fenêtre de reconnexion est de 120 s par joueur. Si les deux connexions disparaissent, Photon conserve le salon vide au plus 60 s. Une fermeture forcée du jeu, en particulier la perte du processus hôte, peut mettre fin à la partie. Le jeu ne sauvegarde pas une partie complète dans **Orders**.

## Prochain essai sur deux téléphones

1. Installe la même version sur deux appareils et utilise deux comptes PlayFab différents dans la même région Photon. Choisis **Log in with e-mail** pour un compte existant ou **Create an account** pour une inscription.
2. Sur le premier, choisis **Host → Speed Eating → Host a Speed Eating Event! → Dinner for Two → Yes**. Sur le second, passe par **Menu → Love at first bite...**, sélectionne l’hôte et confirme **Join**. Les deux joueurs donnent leur accord et confirment leur rôle.
3. Confie une information différente à chaque interlocuteur. Retrouve-le à la deuxième manche et vérifie que le souvenir est le bon. Envoie deux messages courts à la suite. Relis le profil et compare la réponse à son style. Essaie une réaction, change d’application, puis vérifie le temps, le vote et les messages à ton retour.
4. Utilise **Skip a Meal** au premier tour. Au deuxième, compare les additions. Le résultat dépend de vos deux commandes. Une cible commune apparaît une fois et une élimination mutuelle donne un match nul. Le glissement vers la gauche ouvre l’addition.

## Ce qui reste à faire

Le prochain essai nécessite deux téléphones physiques et deux comptes réels. Pour activer Google, suis le [guide du studio](google-noestein.md). Il détaille les clients OAuth, les connexions OpenID PlayFab, l’empreinte de l’APK et le fichier de configuration Windows. En attendant, le bouton Google reste masqué. L’APK utilise la signature Android locale de test. L’exécutable Windows est non signé. La publication en boutique, les tables à trois ou quatre joueurs, *The Matchwaiter’s Cut* et le portage iOS restent séparés de cette livraison.

[Guide de jeu et de compilation](speed-eating.md) · [Comptes et Google](comptes.md) · [Profils et dialogues Mater-IA](speed-eating-ia.md)
