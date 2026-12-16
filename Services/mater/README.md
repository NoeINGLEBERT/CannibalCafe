# Service de jeu sur Mater-IA

Le service `cannibalcafe-ai` écoute sur `127.0.0.1:17871`. Il construit les prompts des biographies, des réponses et des conversations, puis appelle Ollama sur `127.0.0.1:11434`. Le modèle par défaut est `qwen3.8:27b`. Une valeur `CANNIBALCAFE_MODEL` dans `/etc/cannibalcafe/model.env` permet de tester un autre modèle **installé localement**. Redémarre le service de jeu après un changement de modèle.

## Installation privée

Pour Speed Eating, `CANNIBALCAFE_SPEED_MODEL` permet de choisir un modèle déjà installé sans modifier celui de Fellowship. En l’absence de cette variable, les deux modes partagent le même modèle. Le serveur demande des réponses structurées, sans phase de réflexion, et conserve le modèle chargé pendant 25 minutes après utilisation.

Sur Ubuntu 24.04, copie ce répertoire dans un dossier de préparation privé puis lance `sudo bash install.sh`. Le script installe la dépendance `python3-aiohttp`, le code dans `/opt/cannibalcafe` et l’unité du service de développement, puis active ce service.

Pour un poste de développement, crée une paire de clés SSH dédiée. Place uniquement sa clé publique dans `dev.pub` à côté du script avant installation. Le compte `cannibalcafe-dev` peut transférer une connexion vers le port local du jeu. Depuis le poste, ouvre le tunnel et utilise la scène dans l’éditeur Unity.

```sh
ssh -N -T -o ExitOnForwardFailure=yes -i ~/.ssh/cannibalcafe-dev \
    -L 127.0.0.1:17871:127.0.0.1:17871 cannibalcafe-dev@ADRESSE_PRIVEE
```

Le poste Windows de développement utilise la tâche planifiée `CannibalCafe-MaterIA-Dev` pour ouvrir ce tunnel à la connexion. L’éditeur utilise ce port par défaut. Une autre adresse peut être fournie dans `CANNIBALCAFE_DEV_URL` au lancement de l’éditeur.

## Accès du jury

L’API du jury est disponible à l’adresse `https://sylvian.ddns.net/cannibalcafe`. Caddy termine TLS et transmet les requêtes à `cannibalcafe-jury` par le socket Unix `/run/cannibalcafe-jury/http.sock`. Le service public applique les limites d’accès et transmet les opérations de Fellowship et de [Speed Eating](../../docs/speed-eating-ia.md) au service de jeu local.

Pour les essais, une session d’une heure autorise 3 600 générations. Une adresse IP peut ouvrir 120 sessions par heure et utiliser jusqu’à 25 000 générations par jour. Le plafond commun est de 50 000 générations et 5 000 sessions par jour UTC. SQLite conserve les compteurs et des empreintes de session et d’adresse. Les messages des joueurs restent en mémoire pendant les requêtes. Le service garde en mémoire des empreintes temporaires des accroches et introductions qu’il génère. Les deux créneaux de calcul simultanés restent en place, dont un au maximum pour les générations en arrière-plan.

Sur Mater-IA, après l’installation privée, branche Caddy et active le service du jury avec cette commande.

```sh
sudo bash connect-jury.sh sylvian.ddns.net
```

Le [build Windows du jury](../../docs/fellowship-demo.md) incorpore l’adresse HTTPS. Lance-le depuis un poste avec accès Internet. Le modèle Qwen s’exécute sur Mater-IA.

Pour **couper l’accès de tous les builds du jury**, exécute sur Mater-IA la commande suivante. Caddy répond alors HTTP 503 à l’API du jury. Le tunnel de développement reste accessible et la coupure publique persiste après redémarrage.

```sh
sudo systemctl disable --now cannibalcafe-jury
```

Pour rouvrir l’accès à l’URL déjà configurée, lance `sudo systemctl enable --now cannibalcafe-jury`.

## Vérification

Pour Speed Eating, lance `python3 Services/mater/verify_speed.py` via le tunnel ou ajoute `--base-url https://sylvian.ddns.net/cannibalcafe` pour tester le chemin public depuis le poste de développement. Le script utilise des profils fictifs et mesure le délai de réponse avant la simulation de frappe. Le test public consomme une session et des générations du quota. Avec `--variety`, le même rôle joue quatre fois plusieurs situations à l’identique. Sur la machine qui héberge Ollama, `python3 Services/mater/verify_speed.py --staging --variety` lance temporairement la version de travail sur la boucle locale, sans interrompre le service installé.

Sur le poste de développement, ouvre le tunnel et exécute `python3 Services/mater/verify.py` depuis la racine du dépôt. Pour vérifier le parcours et chronométrer les réponses par l’API publique, utilise cette commande.

```sh
python3 Services/mater/verify.py --base-url https://sylvian.ddns.net/cannibalcafe
```

Consulte les services avec `systemctl status cannibalcafe-ai cannibalcafe-jury caddy` et leurs journaux avec `journalctl -u cannibalcafe-ai -u cannibalcafe-jury -u caddy`.

Le secret d’administration utilisé pour la configuration initiale peut être renouvelé avec `passwd` dans une session SSH administrative. Le tunnel dédié au développement utilise sa propre clé. L’ancienne clé OpenRouter présente dans l’historique Git doit être révoquée depuis le compte OpenRouter si elle est encore active.
