# Cannibal Café · Essai du 17 décembre 2026

**Version 0.1.1 · Branche `test-AI` · Windows x64 et Android ARM64**

[Client `58f1fda`](https://github.com/NoeINGLEBERT/CannibalCafe/commit/58f1fda7715133556c1c910ed949c843b3832a3c) · [Relais `7f40436`](https://github.com/NoeINGLEBERT/CannibalCafe/commit/7f4043654eca1749bfb625fab7e82547a253b190)

Installe la même version sur les deux appareils. Sur Windows, extrais le dossier complet avant de lancer `CannibalCafe.exe`. Sur Android, installe `CannibalCafe.apk`. Utilise deux comptes différents et la connexion par e-mail. Pour les deux versions, les salons Photon de Speed Eating restent en Europe.

## Ce qui change pour ta partie

| Moment | À essayer |
| --- | --- |
| Ouverture | Le logo apparaît sur fond noir. Le morceau original accompagne les changements d’écran sans repartir du début. |
| Profile | Fais glisser **Music** et **Effects** séparément. **Sound** coupe le son général et conserve le mix. Les volumes restent enregistrés sur cet appareil. |
| Réservation | Observe le poids du rôle et son indice privé **Your voice**. Dans **Read More**, cherche une particularité d’écriture et un détail sur lequel ton interlocuteur pourrait te questionner. |
| Rencontre | Tu as 30 secondes pour lire la fiche, puis **1 min 30** pour discuter. Les cinq rencontres d’une manche prennent dix minutes. Le premier choix de commande arrive après deux manches. |
| Addition | Fais glisser la couverture vers la gauche. Le poids de chaque personne commandée apparaît à droite de son nom. La flèche devient utilisable environ 0,6 seconde après le geste, immédiatement avec les animations réduites. |

## Les fiches donnent des indices

Les questions et les bases de sujets correspondent aux fichiers d’origine de Noestein. Chaque table propose six passions différentes et 18 intitulés distincts. Trois rôles reçoivent une opinion et les trois autres un joker. Une question peut te donner une piste sur le métier, le tempérament ou la manière d’écrire. Pour **Two truths and a lie**, la personne qui incarne le rôle voit le numéro du mensonge. Son interlocuteur doit le deviner.

**Looking for** garde les deux sens de la base. L’attirance et la préférence culinaire inspirent la même réponse. Mater-IA écrit cette partie séparément pour éviter que le vocabulaire du menu se retrouve dans toutes les anecdotes.

Le relais vérifie les répétitions récentes. L’hôte contrôle aussi les 18 réponses du dîner en ignorant les majuscules, les espaces et la ponctuation. En cas de doublon, il redemande uniquement la fiche concernée. Les textes viennent du modèle. En cas de panne persistante, **Try again** reprend la génération et **Leave table** permet de partir. Les conversations entre joueurs restent sur Photon.

## La viande fait les comptes

**Meat** remplace **Dates**. Chaque rôle a un poids fictif de 50 à 100 kg, tiré indépendamment du portrait. Tu gagnes le poids des personnes que tu commandes. Si tu es mangé, tu perds le poids du rôle que tu jouais. Si vous commandez la même personne, chacun reçoit ses kilos et l’addition ne l’affiche qu’une fois.

Si tu commandes 68 kg et que ton personnage de 82 kg est mangé, tu termines à **−14 kg** pour ce dîner. Le profil enregistre le solde une seule fois à la fin de la partie, séparément par compte sur l’appareil. Les anciens rendez-vous ne donnent aucun kilo. Le score n’influence ni les rencontres ni la victoire.

## Comparer les trois tirages

Ouvre **Fiches.html** dans le kit. Les six personnages gardent leur métier, leur personnalité et leurs sujets. Les réponses et les conversations ont été générées à nouveau à chaque tirage. Tu peux agrandir la capture, lire le texte ou passer aux conversations. Les bulles claires répètent volontairement la même question pour isoler l’effet du modèle.

Essaie **Larry** pour le style et le double sens. Il utilise des émoticônes au clavier, s’intéresse à la pêche et cherche du sucré-salé avec une pointe d’humour sec. Dans **Conversations**, regarde s’il revient au carnet rouge d’Howard à la deuxième rencontre. **John** est un bon contre-exemple à examiner. La consigne d’écrire sans ponctuation est visible, certaines phrases deviennent difficiles à lire.

## Points à surveiller pendant le playtest

1. Sur la première fiche, choisis un détail précis. Demande à ton interlocuteur de développer, puis compare le fond et la façon d’écrire avec sa carte. Une formulation différente peut cacher une idée déjà rencontrée.
2. À la manche suivante, vérifie si le même personnage se souvient de ce que tu lui as dit. Essaie aussi de lui demander ce qu’un autre convive lui a réellement confié.
3. Compare les additions et les deux profils. Une double élimination doit compter à la fois ta commande et la perte de ton propre poids.

## Vérifications et limites

Sur le relais de validation, 60 fiches ont donné 180 réponses distinctes. La médiane était de 1,61 seconde par fiche. Les trois essais du client sur le relais public donnent 54 réponses distinctes et 12 conversations avec retrouvailles. Ce décompte ignore la casse, les espaces et la ponctuation. Des idées proches peuvent se répéter quand le même sujet est imposé.

Les essais sont restés silencieux. Le lecteur a franchi la fin du morceau et repris au début, sans s’arrêter. Le mix par défaut est à 40 % pour la musique et 90 % pour les effets. L’équilibre à l’oreille reste à juger pendant le playtest.

Les deux versions sont destinées au playtest. L’APK utilise la signature locale de test, le client Windows est non signé. Pour Google, le studio doit encore renseigner les identifiants publics et les connexions OpenID. Le bouton reste masqué en attendant. Le test de deux téléphones physiques avec de vrais comptes reste utile. Le style et le double sens sont à juger à la lecture.

[Guide de jeu](speed-eating.md) · [Fiches et mémoire](speed-eating-ia.md) · [Configuration Google](google-noestein.md) · [Archive du 16 décembre](https://github.com/NoeINGLEBERT/CannibalCafe/blob/045b6cfdbca7feaaede10377c9a997dce4017333/docs/rapport-noestein.md)
