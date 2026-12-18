# Cannibal Café · Essai du 18 décembre 2026

**Version 0.1.3 · Branche `test-AI` · Windows x64 et Android ARM64**

[Client `e1b17e8`](https://github.com/NoeINGLEBERT/CannibalCafe/commit/e1b17e817ffd74e8f6a5bf71e61003bda413a399) · [Relais Mater-IA inchangé](https://github.com/NoeINGLEBERT/CannibalCafe/commit/7f4043654eca1749bfb625fab7e82547a253b190)

**Installe la 0.1.3 des deux côtés.** Les versions 0.1.2 et 0.1.3 partagent les mêmes salons, mais chaque appareil affiche sa propre version de l’écran final. Extrais le dossier complet sur Windows ou installe l’APK sur Android. Connecte-toi par e-mail avec deux comptes distincts. Un joueur crée une table dans **Host**, l’autre la rejoint dans **Menu**.

## La touche finale de la 0.1.3

Après l’addition, **Bon appétit** apparaît en Cinzel au bas de la carte blanche, entre deux traits rouges. La signature est la même pour les trois fins. Quand les deux joueurs se commandent, elle remplace la mention qui figurait dans le paragraphe.

Pour vérifier le rendu, regarde si la signature reste lisible et bien séparée du message, surtout sur un petit écran ou avec un nom long. Le bouton **Return to Menu** reste sous la carte.

## À retrouver depuis la 0.1.2

| Moment | Ce que tu peux essayer |
| --- | --- |
| Préparation | Le bruit du liquide suit le remplissage du verre. Quand il est plein, le verre s’incline au tintement puis se stabilise. Essaie **Effects** dans **Profile** pour régler le son, et **Reduced motion** pour désactiver le balancement. |
| Rencontre | Le portrait et le nom restent à l’écran 2,6 secondes. Les 90 secondes de discussion commencent ensuite. Sur dix rencontres, tu gagnes 4 min 34 par rapport aux présentations de 30 secondes. |
| Conversation | Commence un message, ouvre ton rôle avec ton portrait en bas à droite, puis reviens avec **Back to chat**. Le brouillon reste en place. Le portrait du haut ouvre la fiche de l’autre. Le chrono continue pendant la lecture. |
| Envoi | La flèche apparaît dans le champ dès qu’il contient du texte ou un émoji. Des espaces seuls la laissent masquée. **Entrée** envoie toujours le message sous Windows. |
| Résultat | Après l’addition, ton portrait et celui de l’autre joueur encadrent le cœur-viande de **Orders**. Le texte indique qui a commandé qui. Si chacun commande l’autre, vous partagez le repas. Le solde en kilos peut différer même à égalité. |

## Est-ce que le rythme trahit encore l’IA ?

Chaque personnage garde sa vitesse de base. La lecture, les hésitations et la longueur du texte modifient le délai de chaque réponse. Les points peuvent s’interrompre puis reprendre. Mater-IA génère toutes les répliques, y compris les secondes bulles. Si le service reste indisponible, la partie propose **Try again** ou **Leave table**.

1. Quand les points apparaissent, envoie une précision. Une réponse déjà presque finie peut croiser ton message. Regarde si le personnage revient ensuite sur ta précision.
2. Envoie deux questions très rapprochées. Observe s’il laisse une pause, se ravise ou répond en deux temps. À la deuxième manche, reviens sur un détail de votre premier échange.
3. Si un échange sonne faux, relève les deux dernières bulles, le temps restant et ce que tu attendais. Cela aidera à distinguer un problème de rythme d’une incohérence du personnage.

## Douze fiches à écrire ensemble

Fais une copie du [cahier de fiches modifiable](CannibalCafe-Atelier-fiches.docx). Chaque rôle reprend des contraintes et des questions du jeu. Rédige ses trois réponses en anglais, puis annote tes choix en français. Quel détail donne envie de poser une question ? Quelle tournure permet de reconnaître la personne ? Qu’est-ce qui éveillerait les soupçons ?

Pour **Looking for**, garde le double sens entre attirance et préférence culinaire. Un joker peut révéler le métier, le tempérament ou une habitude d’écriture. Le cahier servira à préparer la prochaine révision des fiches. Le jeu ne lit pas tes annotations. Les lieux de rencontre restent à essayer plus tard.

## Vérifications et limites

Pour la 0.1.3, nous avons contrôlé la victoire, la défaite et l’égalité dans le lecteur de test Windows à trois résolutions (360 × 640, 480 × 1 066 et 1 080 × 1 920). Dans les neuf cas, le message tenait sur la carte et la signature s’affichait une seule fois entre les deux traits.

Le client Windows x64 a démarré sans erreur. Nous avons vérifié l’architecture ARM64, la signature et le code de version 4 de l’APK. Il conserve la signature de test de la 0.1.2. L’installation de cette mise à jour reste à essayer sur téléphone. Le client Windows est non signé. Google reste masqué en attendant la configuration du studio.

### Essais réseau de la 0.1.2

Une partie de diagnostic a réuni Windows et un émulateur Android 15 sur Photon, avec Mater-IA et deux identités de test. Sur dix rencontres, les introductions ont duré de 2,51 à 2,62 secondes côté Android. L’IA a envoyé 36 bulles, dont cinq en deuxième message. Elle a interrompu sa frappe quatorze fois. Le temps médian de rédaction allait de 3,7 secondes pour 25 caractères ou moins à 11,7 secondes à partir de 50 caractères. Ces mesures décrivent une partie. Le naturel des échanges reste à apprécier en jouant.

Après deux déconnexions et une panne du modèle simulées, la partie a repris et les deux profils ont enregistré le bon solde (+51 et −51 kg). Des essais séparés ont couvert les trois fins, les brouillons et les messages croisés. Tous les essais sont restés silencieux. Le niveau du versement par rapport au tintement et à la musique reste à juger à l’oreille.

[Guide de jeu](speed-eating.md) · [Fiches et mémoire](speed-eating-ia.md) · [Configuration Google](google-noestein.md) · [Essai précédent](https://github.com/NoeINGLEBERT/CannibalCafe/blob/221cb88b161db946c34275c512f59de4792d6eaa/docs/rapport-noestein.md)
