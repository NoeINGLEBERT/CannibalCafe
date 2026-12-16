# Personnages et dialogues de Speed Eating

**Mater-IA écrit les trois réponses de chaque fiche, les ouvertures, les relances, les retrouvailles et les échanges entre personnages simulés.** Unity tire les rôles, choisit les intitulés des questions et décide quand afficher les messages. Si le service ne peut plus répondre, la table se met en pause. Le jeu ne contient aucune banque de répliques de secours.

## De la réservation au rendez-vous

L’hôte crée six rôles adultes à partir des données de [DatingCatalog.asset](../Assets/Scripts/SpeedEating/Characters/Resources/DatingCatalog.asset). Les âges suivent une loi normale centrée sur 32 ans avec un écart-type de 13 ans, tronquée de 18 à 81 ans. L’écart-type est un choix de réglage du prototype.

La distribution attribue six passions différentes, six styles principaux et six habitudes secondaires. Elle choisit **18 intitulés distincts** pour les six cartes. Les deux premières entrées associent une anecdote personnelle à un autre sujet ou à une opinion. La dernière indique ce que la personne recherche. Pour rédiger une fiche, le modèle reçoit le tempérament, les habitudes d’écriture, les trois amorces à compléter et leurs sujets. La profession reste visible dans la fiche et dans le chat. Le relais l’écarte uniquement lors de la rédaction des trois réponses, car le modèle mélangeait parfois des objets liés au métier avec un loisir sans rapport. Deux consignes tirées séparément varient la façon de raconter un souvenir et de montrer ce qui attire le personnage. Le modèle choisit les mots et les événements à chaque génération. Pour une expression à double sens du menu, il reçoit le sens humain de la préférence.

À la réservation, seul le joueur qui reçoit le rôle voit **Your voice** sur sa carte. Cette courte indication l’aide à jouer le personnage. Le partenaire découvre son style en lisant la fiche publique et les messages. Quand il pose une question sur un élément de la fiche, le relais privilégie le texte généré qui correspond à sa question. La qualité d’une réponse libre varie avec le modèle.

## Chemin des données

| Requête HTTP POST | Ce que reçoit le modèle | Résultat |
| --- | --- | --- |
| `/v1/speed-profile` | Le rôle, les sujets et la forme grammaticale attendue pour chaque réponse. | Trois réponses en anglais. |
| `/v1/speed-reply` | Le personnage, les informations publiques du partenaire et les échanges utiles. | Un ou deux messages du même auteur dans un seul appel. |
| `/v1/speed-date` | Les deux rôles, un sujet de la fiche du partenaire et les souvenirs communs de ce duo. | Quatre messages alternés pendant la lecture des fiches. |

Les échanges entre deux joueurs passent par Photon. Ils restent hors de Mater-IA. Lorsqu’un joueur écrit à un personnage simulé, le relais peut recevoir ses messages. Les champs privés du rôle humain restent chez l’hôte. Dans `speed-reply`, le champ facultatif `focus` sélectionne l’une des trois réponses publiques ou le métier pour varier les premières approches. Le champ `bubbles` accepte 1 ou 2. Les clients précédents qui omettent ces champs reçoivent une bulle.

Pour varier les formulations, le relais renouvelle la graine du modèle et l’angle de la demande. Il refuse certaines phrases incomplètes, les réponses qui recopient le titre, plusieurs erreurs d’attribution et la répétition de messages déjà envoyés. Il peut demander une nouvelle génération dans le délai de la requête. Il garde au plus 2 048 empreintes en mémoire, pendant une heure au maximum, pour écarter les introductions et accroches déjà générées d’au moins 14 caractères après normalisation. Les empreintes ignorent les différences de casse et de ponctuation. Des formulations différentes peuvent exprimer une idée proche.

## Mémoire et rythme

Le relais indique au modèle qui a écrit chaque message du rendez-vous en cours. Quand le joueur parle de lui puis pose une question, le relais cherche le sujet de la question avant de choisir une anecdote. Une allusion commune à la nuit ne suffit plus à sélectionner un récit. Le style principal reste présent tout au long du dialogue. Le relais suggère l’habitude secondaire sur une seule relance après un premier échange. Deux bulles consécutives du même auteur comptent comme une réponse. Une seconde signature par hashtag dans les messages récents du personnage déclenche une nouvelle génération.

L’hôte garde au maximum 60 conversations pendant le dîner. Une requête contient au plus 16 messages récents et 10 dialogues antérieurs pertinents, chacun limité à 6 extraits de 160 caractères. Les extraits privilégient le début, une information de chaque auteur, les passages liés à la question et la fin. Le relais sélectionne ensuite les souvenirs communs ou ceux de la personne explicitement évoquée. Seuls les messages réellement envoyés entrent dans ces souvenirs.

Pour les retrouvailles, le relais cherche un détail confié par le partenaire pendant le rendez-vous précédent. Il donne au modèle le texte et son auteur. Lorsqu’il isole une information précise comme un prénom ou un objet perdu, il vérifie qu’elle apparaît dans la réponse. Une demande explicite de reconnaissance appelle une réponse directe, même quand le joueur ouvre la conversation. Si le personnage a déjà évoqué ce détail, le relais lui fournit un autre extrait de leur rencontre, lorsqu’il existe. Le relais écarte les nouvelles questions à ce moment-là, même certaines qui omettent le point d’interrogation. Pour lever les ambiguïtés entre deux prénoms, il précise qui parle à la première personne et qui est son interlocuteur. La mémoire s’arrête à la fin de la partie.

Quand un joueur répète une question assez longue à la rencontre suivante, le relais peut isoler la première réponse du personnage et les nouveaux messages. Cela évite de lui faire rejouer la fin de son échange précédent. Une question sur la fiche reste liée à la fiche. Pour une nouvelle recommandation musicale, il reçoit jusqu’à trois suggestions qu’il a déjà faites à cette personne. Une demande explicite de rappel peut au contraire reprendre le même morceau. Si le partenaire signale en anglais qu’il a perdu un objet, le relais repère certaines demandes incompatibles avec cette perte. Dans ce cas il refuse la sortie et redemande une génération au modèle. Ce contrôle prend en compte les corrections du propriétaire, sans confondre deux rencontres différentes. Ces règles couvrent des formulations usuelles. Le modèle peut encore interpréter une intention de travers ou inventer un détail.

Le chronométrage adapte l’équation 1 de Jones et Bergen aux rendez-vous d’une minute. Le personnage a une chance sur deux de prendre l’initiative. Il attend entre 3,3 et 6,85 secondes avant de commencer à rédiger. Le temps de lecture, la longueur de la réponse et le calcul du modèle modulent le délai final. Les points apparaissent pendant la frappe. Si le joueur écrit, le personnage lui laisse la main. Le client regroupe les messages rapprochés et ignore une réponse devenue obsolète.

Le style du personnage influence la probabilité d’un deuxième message. L’ouverture reste simple. Le jeu évite deux réponses doubles consécutives et demande une seule bulle s’il reste moins de 12 secondes. Le modèle écrit chaque partie. Une courte pause et un nouveau signal de frappe séparent les deux bulles. Si le joueur reprend la parole, la suite en attente est annulée. Entre humains, le signal de saisie est temporaire et le brouillon reste sur l’appareil.

## Panne ou interruption

L’hôte suspend l’horloge si le relais est inaccessible ou refuse durablement une génération. Les deux écrans proposent **Try again** et **Leave table**. Le premier bouton relance l’opération interrompue, y compris si c’est l’invité qui le touche. Les fiches déjà prêtes restent disponibles. La reprise du réseau et celle du modèle sont indépendantes. Le jeu attend le retour des deux avant de reprendre le chrono. Quitter ferme la participation du joueur.

Le journal indique `Speed Eating paused for` suivi de l’opération et du code d’erreur. Le [service Mater-IA](../Services/mater/README.md) et le connecteur public doivent tous deux accepter la version du protocole utilisée par les clients. La table Photon s’appelle désormais `SpeedEating.v3` pour séparer les versions incompatibles.

## Vérifier cette version

1. Dans l’éditeur, utilise le tunnel de développement sur `http://127.0.0.1:17871` ou lance Unity avec `CANNIBALCAFE_DEV_URL`. Le jeu livré utilise l’adresse HTTPS du projet. Pour choisir une autre adresse au moment de la compilation, consulte le [guide du jeu](speed-eating.md).
2. Sous Linux, avec Python 3.12 et `aiohttp`, lance `python3 -B -m unittest discover -s Services/mater -v` depuis la racine du dépôt. Ces tests utilisent un modèle simulé sur la boucle locale.
3. Contre le modèle réel, lance `python3 Services/mater/verify_speed.py --variety`. À entrées identiques, ce test compare quatre fiches, quatre ouvertures, quatre doubles messages et quatre retrouvailles. Il compare aussi la première bulle de chaque paire, recherche le bon souvenir et rejoue quatre demandes de reconnaissance en début de conversation puis quatre après l’ouverture. Il vérifie que le personnage ne termine pas plusieurs messages par un hashtag dans le même échange. Il vérifie ensuite deux réponses à une même invitation après un rendez-vous où le partenaire a perdu un objet. Comme le client Unity, le test redemande une génération si le relais refuse une première sortie du modèle et signale cette nouvelle tentative. La commande sans option teste également les souvenirs concernant un tiers.
4. Dans Unity, `CannibalCafe.SpeedEating.CharacterChecks.Run` vérifie 64 tables, la répartition des rôles et le passage des textes générés jusqu’au jeu. Les marqueurs de test sont réservés à l’éditeur et aux lecteurs de diagnostic. Les [scénarios de test](speed-eating.md) couvrent les interruptions et la reprise sur deux appareils.
