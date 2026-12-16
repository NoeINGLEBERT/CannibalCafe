# Comptes dans MainLobby

## E-mail et session

Dans chaque champ, le texte indicatif disparaît et le contour devient rouge pendant la saisie. **Entrée** ou **Terminé** ferme le clavier en conservant la valeur. Seuls les boutons de l’écran déclenchent la validation du formulaire. Le contour reste rouge quand une valeur a été refusée, jusqu’à sa modification.

Le titre configuré dans `Assets/PlayFabSDK/Shared/Public/Resources/PlayFabSharedSettings.asset` doit autoriser l’inscription par e-mail, la connexion et la lecture du compte courant. Le mot de passe reste hors du stockage local. Les règles de complexité du prototype s’appliquent à l’inscription dans Unity. Les anciens comptes conservent leur mot de passe.

PlayFab exige déjà un ticket de session pour [GetAccountInfo](https://learn.microsoft.com/en-us/rest/api/playfab/client/account-management/get-account-info?view=playfab-rest). L’application utilise donc une empreinte salée de la dernière adresse connectée sur cet appareil pour ouvrir le formulaire de connexion. Une autre adresse ouvre l’inscription. Si tu as déjà un compte, touche **Already registered? Log in**. Si PlayFab signale que l’adresse existe pendant l’inscription, l’application ouvre aussi la connexion.

Au redémarrage, PlayFab vérifie le ticket avant d’ouvrir le menu. Le ticket est protégé par Android Keystore et AES-GCM, le trousseau iOS ou DPAPI sous Windows. Sur les autres plateformes, ou si le ticket a expiré, reconnecte-toi. **Profile → Log out** efface le ticket local et la session en mémoire. L’empreinte reste disponible pour orienter le prochain accès.

## Activer Google sur mobile

Les identifiants OAuth sont absents du dépôt. Sans configuration ou dans l’éditeur, le bouton Google indique que la connexion par e-mail reste disponible.

1. Crée un client OAuth Web et les clients mobiles du même projet Google Cloud. Pour [Android Credential Manager](https://developer.android.com/identity/sign-in/credential-manager-siwg-implementation), associe le nom de package et l’empreinte de signature de chaque build. Pour [Google Sign-In sur iOS](https://developers.google.com/identity/sign-in/ios/start-integrating), associe le bundle ID et inscris le client iOS inversé dans les schémas d’URL de l’application.
2. Configure dans PlayFab une [connexion OpenID Connect](https://learn.microsoft.com/en-us/rest/api/playfab/client/authentication/login-with-openid-connect?view=playfab-rest) avec l’émetteur Google `https://accounts.google.com` et le client Web comme audience. Renseigne seulement `webClientId`, `iosClientId` et le nom de la connexion `connectionId` dans [GoogleSignIn.json](../Assets/Resources/GoogleSignIn.json). Garde les secrets hors du projet Unity.
3. Vérifie la résolution de [ces dépendances](../Assets/Editor/AccountDependencies.xml) avec External Dependency Manager. Utilise **Android Resolver → Force Resolve** pour Android et l’espace de travail CocoaPods pour iOS.
4. Sur appareil, teste une annulation, une connexion, le redémarrage puis la déconnexion. Google peut créer un compte PlayFab distinct du compte e-mail. Aucune fusion automatique des deux identités n’est effectuée.
