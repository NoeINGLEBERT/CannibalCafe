# Activer Google dans Cannibal Café

Noestein, l’accès par e-mail fonctionne sans configuration Google. Sur chaque plateforme, **Continue with Google** apparaît seulement quand les identifiants publics nécessaires sont présents. Un identifiant bien formé suffit à afficher le bouton. Seul un essai avec les accès du studio confirmera que Google et PlayFab l’acceptent.

## 1. Prépare les clients OAuth du projet `cannibalcafe`

Ouvre les [clients Google Auth Platform](https://console.cloud.google.com/auth/clients?project=cannibalcafe). Vérifie le nom de l’application et l’audience. Si l’application est en test, ajoute les comptes de test autorisés. Réutilise les clients compatibles s’ils existent déjà.

| Client Google | Utilisation | Valeur à transmettre au jeu |
| --- | --- | --- |
| Application de bureau | Navigateur système sous Windows, retour HTTP local sur `127.0.0.1` et port temporaire, avec PKCE S256 | Identifiant client public de bureau dans `desktopClientId` |
| Android | Package `com.blackstarstudio.cannibalcafe` et certificat de l’APK installé | Aucun identifiant Android à coller dans le JSON |
| Application Web | Audience du jeton demandé sur Android via Credential Manager | Identifiant client public Web dans `webClientId` |

L’APK de test du 16 décembre est signé localement. Son certificat a les empreintes suivantes.

- SHA-1 `04:5F:FE:D1:DD:26:E7:8B:0D:4D:AF:45:32:1C:3F:C0:58:01:E4:47`
- SHA-256 `13:51:2A:2B:0C:6D:78:05:04:7A:77:D3:C8:19:15:8B:6B:AA:B7:D8:3C:B3:2A:FA:60:54:35:40:D3:B3:B0:5C`

Pour une recompilation signée avec une autre clé ou une livraison par Google Play, déclare aussi le bon couple package et certificat. Le certificat de signature de l’application distribuée peut différer de la clé d’envoi. Tu peux vérifier un APK avec `apksigner verify --print-certs CannibalCafe.apk`. [Certificats Android](https://developers.google.com/android/guides/client-auth) · [Connexion Google sur Android](https://developer.android.com/identity/sign-in/credential-manager-siwg-implementation) · [Flux de bureau Google](https://developers.google.com/identity/protocols/oauth2/native-app)

## 2. Vérifie les deux connexions OpenID du titre PlayFab `B4E7D`

Dans [PlayFab](https://developer.playfab.com/), regarde d’abord les connexions existantes du titre. Utilise [ListOpenIdConnection](https://learn.microsoft.com/en-us/rest/api/playfab/admin/authentication/list-openid-connection?view=playfab-rest) depuis ton environnement administrateur si nécessaire. Pour les connexions manquantes, voici les paramètres attendus par [CreateOpenIdConnection](https://learn.microsoft.com/en-us/rest/api/playfab/admin/authentication/create-openid-connection?view=playfab-rest).

| Paramètre PlayFab | Windows | Android |
| --- | --- | --- |
| `ConnectionId` proposé | `google-windows` | `google` |
| `ClientId` | Client de bureau | Client Web |
| `IssuerDiscoveryUrl` | `https://accounts.google.com/.well-known/openid-configuration` | Même URL |

L’émetteur Google est `https://accounts.google.com`. Le jeu transmet le jeton d’identité à [LoginWithOpenIdConnect](https://learn.microsoft.com/en-us/rest/api/playfab/client/authentication/login-with-openid-connect?view=playfab-rest). PlayFab effectue la validation pour l’audience du client concerné. Si tes connexions ont déjà d’autres noms, reporte ces noms dans la configuration publique et conserve les connexions utilisées par les joueurs.

**Garde les secrets dans l’environnement administrateur.** La création de la connexion PlayFab demande le `ClientSecret` du client OAuth associé et un accès administrateur au titre. Ne les mets jamais dans Unity, Git, le kit ou un message. Évite aussi de partager les réponses brutes des outils d’administration. Les quatre valeurs utiles au jeu sont les deux identifiants clients publics et les deux noms de connexion.

## 3. Active les plateformes

**Windows sans recompilation** — Ferme le jeu, copie `CannibalCafe.Google.json.example` sous le nom `CannibalCafe.Google.json` à côté de `CannibalCafe.exe`, puis complète `desktopClientId` et au besoin `desktopConnectionId`. Les identifiants Google complets se terminent par `.apps.googleusercontent.com`. Relance le jeu. Ce fichier local remplace la configuration de bureau embarquée. Renomme-le pour revenir à celle du build.

**Sources Unity et Android** — Renseigne les valeurs publiques dans [Assets/Resources/GoogleSignIn.json](https://github.com/NoeINGLEBERT/CannibalCafe/blob/test-AI/Assets/Resources/GoogleSignIn.json). Pour Android, utilise le client Web et la connexion correspondante dans `webClientId` et `connectionId`. Pour intégrer aussi le bureau, renseigne `desktopClientId` et `desktopConnectionId`. Laisse `iosClientId` vide pour ces deux plateformes. Recompile l’APK depuis **Cannibal Café → Compiler Speed Eating Android (APK)** et vérifie l’empreinte de signature du fichier obtenu. Le bouton Google reste masqué dans l’éditeur Unity.

## 4. Recette avec les accès du studio

1. Sur Windows, clique sur **Continue with Google**. Vérifie l’ouverture du navigateur système, puis annule depuis le jeu et depuis le navigateur lors de deux essais séparés. L’e-mail saisi doit rester disponible. Si tu fermes simplement l’onglet, **Cancel sign-in** ou Échap libère immédiatement la tentative. Le délai maximal est de deux minutes.
2. Sur un téléphone avec les services Google Play, vérifie le sélecteur Google et l’annulation. Si le sélecteur échoue, contrôle le package, l’empreinte du certificat installé et le client Web du même projet.
3. Avec un compte de test autorisé, connecte-toi sur chaque plateforme, relance le jeu puis utilise **Profile → Log out**. En cas de refus après le choix du compte, vérifie le titre, le nom de connexion et l’audience correspondante dans PlayFab.
4. Compare les identifiants de joueur dans PlayFab avant de promettre une progression commune. L’application peut créer une identité Google au premier accès. Elle ne fusionne pas automatiquement les comptes e-mail et Google.

Les tests locaux couvrent le retour sur boucle locale Windows, l’annulation, les paramètres PKCE et le rejet d’un jeton hors contexte avec des données synthétiques. La connexion réelle au titre reste à confirmer par le studio.
