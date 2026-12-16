# Personnages et dialogues de Speed Eating

L’hôte crée les six profils depuis les fichiers de `Assets/Databases` et la base de portraits existante. Les références sont réunies dans [DatingCatalog.asset](../Assets/Scripts/SpeedEating/Characters/Resources/DatingCatalog.asset). Les âges suivent une loi normale centrée sur 32 ans avec un écart-type de 13 ans, tronquée de 18 à 81 ans. L’écart-type est un choix de réglage du prototype.

Les joueurs reçoivent les fiches publiques. L’hôte garde en mémoire les deux habitudes d’écriture et les sujets bruts. Il communique au relais les éléments nécessaires à chaque génération, dont des extraits de messages des joueurs. Une conversation humaine entre les deux joueurs ne sollicite pas le relais.

## Utiliser le modèle

1. Les trois routes de Speed Eating sont actives sur le [service Mater-IA](../Services/mater/README.md). Pour une nouvelle installation, mets à jour le service de jeu puis le connecteur public et la liste de routes Caddy.
2. Dans l’éditeur, utilise le tunnel de développement sur `http://127.0.0.1:17871` ou lance Unity avec `CANNIBALCAFE_DEV_URL`. Pour un build standard, MainLobby intègre l’adresse HTTPS publique du projet. Si tu veux en changer ou tester le relais dans un build de développement, définis `CANNIBALCAFE_RELAY_URL` **avant** d’ouvrir Unity et de compiler.
3. Crée un salon et surveille la progression du verre. Un avertissement `Speed Eating uses local lines` dans la console signale que le modèle n’a pas pu fournir une réponse exploitable.

| Route POST | Fonction |
| --- | --- |
| `/v1/speed-profile` | Rédige en anglais les trois réponses d’une fiche en un appel. |
| `/v1/speed-reply` | Ouvre un échange ou répond au joueur avec le temps restant et les souvenirs du personnage. |
| `/v1/speed-date` | Simule quatre messages alternés entre deux personnages en arrière-plan. |

La fiche et les messages utilisent les mêmes habitudes d’écriture. Le relais présente chaque amorce une seule fois, avec son sujet et la forme de réponse attendue. Il indique au modèle comment compléter les douze amorces de la troisième réponse. Par exemple, après *I’ll fall for you if*, le joueur doit pouvoir lire une phrase complète. Le relais retire les intitulés répétés et filtre certaines fautes de construction, les réponses dupliquées et les fiches qui recopient le sujet brut. Pour *Two truths and a lie*, il vérifie qu’il y a au moins trois éléments. Le jeu réessaie une fois si le serveur refuse une fiche générée.

Quand le joueur demande un conseil musical, le modèle reçoit une consigne pour citer un artiste ou un morceau. Les rencontres entre personnages simulés se préparent pendant la lecture du profil. Chaque interlocuteur conserve son propre style, y compris si un seul des deux écrit en minuscules. Le relais retire le préfixe du locuteur quand le modèle l’ajoute et refuse les messages réduits au seul nom de leur auteur. Les souvenirs gardent le texte et l’identité de l’auteur dans des champs distincts.

Pour ces quatre messages entre personnages, le modèle s’appuie sur une réponse précise de la fiche du partenaire et les souvenirs communs de ce duo. Le sujet change lors de la rencontre suivante. En discussion avec un joueur, le personnage garde accès à ses autres rencontres pour pouvoir répondre aux questions sur ses souvenirs.

Le relais conserve les quotas existants. Si le service est absent, saturé, hors quota ou renvoie des données invalides, des répliques locales adaptées au personnage permettent de terminer la partie. Elles offrent un dialogue plus limité. En cas d’indisponibilité, une requête de chat déclenche une temporisation de 6 secondes, les autres opérations de 30 secondes.

Le contexte transmis au modèle contient jusqu’à 16 messages récents et 10 conversations pertinentes, avec au plus 6 extraits de 160 caractères par conversation. Pour un échange avec un joueur, seuls les souvenirs du personnage qui répond sont transmis. Le chronométrage adapte l’équation 1 de Jones et Bergen à des échanges de 60 s. Une courte pause regroupe les messages envoyés en rafale, puis le texte précédent et la longueur de la réponse modulent le délai de lecture et de frappe. Le temps de calcul s’inscrit dans cette attente. Si un nouveau message arrive pendant la rédaction, le personnage reprend sa réponse en tenant compte de la suite.

Entre humains, l’indicateur de frappe provient d’un signal temporaire envoyé à l’autre siège. Le brouillon reste sur le téléphone. Pour les personnages simulés, le signal commence après la lecture et s’arrête à l’envoi ou à l’abandon du brouillon.

## Vérification hors connexion

Sous Linux avec Python 3.12 et `aiohttp`, lance depuis la racine du dépôt `python3 -B -m unittest discover -s Services/mater -v`. Ces tests utilisent un modèle simulé et des échanges HTTP locaux.

Dans Unity, la méthode d’éditeur `CannibalCafe.SpeedEating.CharacterChecks.Run` vérifie 64 tables issues des fichiers réels et des dialogues de secours. Elle ne demande aucun compte en ligne.
