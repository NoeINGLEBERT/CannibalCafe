# Cannibal Café · Rapport pour Noestein

16 décembre 2026 · Branche `test-AI` · [Code testé `ead1aed`](https://github.com/NoeINGLEBERT/CannibalCafe/commit/ead1aed4c9a99085dcfb3c81bdb2c8c599e31c4f) · [PDF avec captures du jeu](../output/pdf/cannibal-cafe-rapport-noestein.pdf)

**Tu peux tester Speed Eating dans ta scène `MainLobby`.** Le parcours va de l’accueil jusqu’à la victoire et au retour au menu. Les essais locaux ont abouti côté hôte et côté invité avec un deuxième joueur simulé. La priorité est maintenant de faire une partie à deux sur Photon et de mesurer le temps jusqu’à la première commande possible.

## Ce qui a changé dans ton interface

| Écran | Comportement intégré |
| --- | --- |
| Accueil et compte | Inscription et connexion PlayFab, affichage du mot de passe à la demande, restauration de session et déconnexion dans **Profile**. |
| Menu | Premier choix **Host** ou **Join**, dernier onglet mémorisé par compte, menus déroulants exclusifs, liste Photon et confirmation avant de rejoindre. |
| Salon | Deux joueurs et quatre personnages simulés. Le verre suit la création des six profils. Après les deux accords, le salon se ferme et chacun confirme son rôle. |
| Rencontres | 30 secondes de lecture puis deux minutes de chat. Les cœurs influencent l’ordre des rencontres suivantes. Le joueur peut rouvrir une fiche pendant l’échange. |
| Commandes et fin | Premier tour sans commande, puis un tour de repos après chaque commande. Les deux choix sont résolus ensemble. L’addition récapitule les éliminations et s’ouvre par glissement vers la gauche. |

Le composant [CafeLobby](../Assets/Scripts/SpeedEating/CafeLobby.cs) sur le Canvas branche les vues à l’exécution. La confirmation **Join**, les commandes du formulaire et **Log out** réutilisent des éléments de la scène. Si tu renommes ou déplaces un panneau, vérifie les chemins dans [DiningMenu](../Assets/Scripts/SpeedEating/DiningMenu.cs) et [les vues](../Assets/Scripts/SpeedEating/Views). Le script de débogage qui remplaçait le portrait du gagnant a été désactivé.

**Hors périmètre du prototype** · Les tables de trois ou quatre joueurs, *The Matchwaiter’s Cut*, la reprise via **Orders** et l’édition du profil restent indisponibles. La démo Fellowship conserve sa scène séparée.

## Trois décisions de conception à confirmer

1. **Durée affichée.** La carte indique 30 minutes. À six personnages, chacun fait cinq rencontres de 2 min 30 par manche. Avec la première manche sans commande, la première élimination arrive au plus tôt après 25 minutes, hors menus et transitions. Si les deux joueurs survivent, une autre manche commence. Est-ce que tu préfères garder « 30 min » comme estimation ou afficher « 25 min+ » ?
2. **Commandes simultanées.** Une cible commune ne figure qu’une fois sur l’addition et les deux joueurs passent en repos. Une élimination mutuelle donne un match nul, avec le texte « No one survived! ». Est-ce la fin que tu souhaites ?
3. **Départ d’un joueur.** Avant la distribution des rôles, le départ de l’invité libère la place. Si l’hôte part ou si un joueur quitte après la distribution, la partie s’arrête. Le retour au menu te convient-il pour cette version ?

## Essai à deux proposé

Ouvre `Assets/Scenes/MainLobby.unity` avec Unity `6000.0.60f1`. Utilise deux comptes PlayFab distincts, la même version du jeu et la même région Photon. Sur un nouvel appareil, un compte existant peut passer par **Already registered? Log in**. La dernière adresse utilisée sur l’appareil est reconnue localement.

- [ ] **Hôte** · Ouvre **Host → Speed Eating → Host a Speed Eating Event! → Dinner for Two → Yes**. Vérifie que le verre se remplit.
- [ ] **Invité** · Ouvre **Menu → Love at first bite...**, sélectionne le pseudo de l’hôte puis **Join**. Essaie **Consent**, **Withdraw**, puis **Consent**. Compare les icônes sur les deux appareils.
- [ ] **Les deux joueurs** · Confirme ton rôle avec **Confirm Reservation**. Vérifie que les deux rôles sont distincts, que les deux chats s’ouvrent ensemble pendant votre rencontre et qu’aucun message ne passe à la rencontre suivante.
- [ ] **Fin de manche** · Utilise **Skip a Meal** au premier tour. Au deuxième, compare les deux additions après les commandes. Vérifie que la partie attend les deux confirmations et que le gagnant conserve son portrait.
- [ ] **Sur téléphone** · Vérifie la lisibilité des bios, les messages longs, les emojis, la position du clavier et le glissement de la couverture. Pour signaler un problème, note l’appareil, le rôle hôte ou invité, la manche, le dernier geste et le résultat observé.

## Ce que les tests établissent

| Vérification | Résultat |
| --- | --- |
| Unity et Windows | Compilation réussie. Deux manches simulées par parcours, une fois côté hôte et une fois côté invité. |
| Règles et génération | 400 configurations de rencontres, 80 parties simulées et 64 tables générées depuis les bases du jeu. |
| Relais Mater-IA | 25 tests Python réussis avec un modèle simulé. |
| Services et appareils | Authentification réelle, partie Photon entre deux appareils, dialogue avec le modèle déployé et builds natifs Android/iOS à valider. |

**Pour juger le comportement des personnages**, vérifie que le relais Mater-IA a reçu les trois nouvelles routes et que la console n’indique pas `Speed Eating uses local lines`. En secours, le jeu emploie des répliques prédéfinies. Avec le modèle actif, vérifie si tu reconnais une même façon d’écrire dans les trois réponses de la fiche puis dans le chat, et si le personnage se souvient d’un échange précédent.

**Pour la connexion Google**, les identifiants OAuth et la liaison OpenID Connect avec PlayFab restent à configurer. L’e-mail permet de tester le parcours indépendamment de Google.

[Guide de jeu et de compilation](speed-eating.md) · [Comptes et Google](comptes.md) · [Profils et dialogues Mater-IA](speed-eating-ia.md)
