# Personnages et dialogues de Speed Eating

L’hôte crée les six profils depuis les fichiers de `Assets/Databases` et la base de portraits existante. Les références sont réunies dans [DatingCatalog.asset](../Assets/Scripts/SpeedEating/Characters/Resources/DatingCatalog.asset). Les âges suivent une loi normale centrée sur 32 ans avec un écart-type de 13 ans, tronquée de 18 à 81 ans. L’écart-type est un choix de réglage du prototype.

Les joueurs reçoivent les fiches publiques. L’hôte garde en mémoire les deux habitudes d’écriture et les sujets bruts. Il communique au relais les éléments nécessaires à chaque génération, dont des extraits de messages des joueurs. Une conversation humaine entre les deux joueurs ne sollicite pas le relais.

## Utiliser le modèle

1. Mets à jour le [service Mater-IA](../Services/mater/README.md) avec les fichiers de cette branche. L’installation privée actualise le service de jeu. Si tu utilises l’accès public, actualise également le connecteur et la liste des routes Caddy avec la procédure dédiée.
2. Dans l’éditeur, utilise le tunnel de développement sur `http://127.0.0.1:17871` ou lance Unity avec `CANNIBALCAFE_DEV_URL`. Pour un build mobile, définis `CANNIBALCAFE_RELAY_URL` avec une adresse HTTPS accessible depuis le téléphone **avant** d’ouvrir Unity et de compiler. Le processeur de build renseigne le composant `OpenRouterChat` de la scène.
3. Crée un salon et surveille la progression du verre. Un avertissement `Speed Eating uses local lines` dans la console signale que le modèle n’a pas pu fournir une réponse exploitable. Un ancien serveur peut répondre HTTP 404 sur les trois nouvelles routes.

| Route POST | Fonction |
| --- | --- |
| `/v1/speed-profile` | Rédige en anglais les trois réponses d’une fiche en un appel. |
| `/v1/speed-reply` | Ouvre un échange ou répond au joueur avec le temps restant et les souvenirs du personnage. |
| `/v1/speed-date` | Simule quatre messages alternés entre deux personnages en arrière-plan. |

Le relais conserve les quotas existants. Si le service est absent, saturé, hors quota ou renvoie des données invalides, le jeu emploie des répliques prédéfinies adaptées au personnage. Elles permettent de terminer la partie mais offrent un dialogue plus limité. Après une indisponibilité, le client attend 30 secondes avant de retenter le relais à la génération suivante.

Le contexte transmis au modèle contient jusqu’à 16 messages récents et 10 conversations pertinentes, avec au plus 6 extraits de 160 caractères par conversation. Pour un échange avec un joueur, seuls les souvenirs du personnage qui répond sont transmis. Le chronométrage reprend l’équation 1 de Jones et Bergen, avec un délai de lecture, de réflexion et de frappe. Le temps de calcul du modèle est déduit de l’attente.

## Vérification hors connexion

Sous Linux avec Python 3.12 et `aiohttp`, lance depuis la racine du dépôt `python3 -B -m unittest discover -s Services/mater -v`. Ces tests utilisent un modèle simulé et des échanges HTTP locaux.

Dans Unity, la méthode d’éditeur `CannibalCafe.SpeedEating.CharacterChecks.Run` vérifie 64 tables issues des fichiers réels et des dialogues de secours. Elle ne demande aucun compte en ligne.
