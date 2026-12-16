# Comptes dans MainLobby

## Clavier et formulaires

Sur l’accueil, saisis ton adresse puis appuie sur **Entrée** ou utilise le bouton principal. Quand Google n’est pas configuré, les deux choix sont **Log in with e-mail** et **Create an account**. Sur les deux écrans suivants, l’adresse reste affichée. Un lien permet de basculer entre inscription et connexion. **Change e-mail address** revient à l’accueil et efface les mots de passe.

| Action | Windows | Android |
| --- | --- | --- |
| Confirmer l’adresse | Entrée ou Entrée du pavé numérique | Flèche du clavier (Aller) ou bouton du jeu |
| Finir le pseudo à l’inscription | Entrée passe au mot de passe si le pseudo est valide | Terminé ferme le clavier |
| Confirmer le mot de passe | Entrée ou bouton | Le bouton valide, Terminé conserve la saisie et ferme le clavier |
| Envoyer un message | Entrée envoie et rend le focus à la saisie | Touche d’envoi du clavier ou bouton du jeu |
| Changer de champ | Tab et Maj+Tab | Toucher le champ |

Un clic ailleurs ne soumet rien. Le texte indicatif disparaît dès la prise de focus. Le champ actif reçoit un contour rouge animé. Une erreur laisse le contour et un message explicite jusqu’à la correction. Sur Windows, Échap remonte d’une étape. En discussion, il permet de fermer un panneau ou de quitter la saisie en conservant le brouillon.

Sur Android, **Retour** ferme d’abord le clavier sans valider l’adresse ni envoyer le message. Le texte saisi reste dans le champ. Une fois le clavier fermé, **Retour** depuis la connexion ou l’inscription revient à l’accueil, conserve l’adresse et efface le mot de passe.

## E-mail et session

Le titre configuré dans `Assets/PlayFabSDK/Shared/Public/Resources/PlayFabSharedSettings.asset` doit autoriser l’inscription par e-mail, la connexion et la lecture du compte courant. Le mot de passe reste hors du stockage local. Les règles de complexité du prototype s’appliquent à l’inscription dans Unity. Les anciens comptes conservent leur mot de passe.

Lorsque Google est configuré, l’accueil regroupe l’accès par e-mail sous **Continue with e-mail address**. PlayFab exige déjà un ticket de session pour [GetAccountInfo](https://learn.microsoft.com/en-us/rest/api/playfab/client/account-management/get-account-info?view=playfab-rest). L’application utilise donc une empreinte salée de la dernière adresse connectée sur cet appareil pour ouvrir le formulaire de connexion. Une autre adresse ouvre l’inscription. Si tu as déjà un compte, touche **Already registered? Log in**. Si PlayFab signale que l’adresse existe pendant l’inscription, l’application ouvre aussi la connexion.

Au redémarrage, PlayFab vérifie le ticket avant d’ouvrir le menu. Le ticket est protégé par Android Keystore et AES-GCM, le trousseau iOS ou DPAPI sous Windows. Sur les autres plateformes, ou si le ticket a expiré, reconnecte-toi. **Profile → Log out** efface le ticket local et la session en mémoire. L’empreinte reste disponible pour orienter le prochain accès.

## Profil sur cet appareil

L’onglet **Profile** utilise le pseudo du compte PlayFab. Le portrait, l’onglet actif, le mode de recherche et les compteurs de parties sont des préférences locales séparées par compte. Une déconnexion les conserve pour la prochaine visite. Ces données ne se synchronisent pas entre appareils. Les préférences sonores et d’animation s’appliquent à l’appareil.

Seule l’arrivée à l’écran de résultat enregistre la partie et ses rendez-vous. Une reprise ne compte pas deux fois la même conversation. Les statistiques ne contiennent aucun message. Les souvenirs des personnages restent en mémoire pendant la partie.

## Google

Le [guide de configuration pour Noestein](google-noestein.md) décrit les clients OAuth, les connexions OpenID PlayFab, les empreintes Android et les essais à réaliser. Pour Windows, le [modèle de configuration publique](CannibalCafe.Google.json.example) permet d’activer un lecteur déjà compilé. Pour Android, renseigne [GoogleSignIn.json](../Assets/Resources/GoogleSignIn.json) et recompile. Sans configuration valide, l’e-mail reste disponible et le bouton Google reste masqué.

Vérifie la résolution de [ces dépendances](../Assets/Editor/AccountDependencies.xml) avec External Dependency Manager. Utilise **Android Resolver → Force Resolve** pour Android. Pour un futur portage [Google Sign-In sur iOS](https://developers.google.com/identity/sign-in/ios/start-integrating), associe le bundle ID, complète `iosClientId`, inscris le client iOS inversé dans les schémas d’URL de l’application et utilise l’espace de travail CocoaPods.
