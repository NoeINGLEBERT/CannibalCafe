# Démo solo Fellowship

## Jouer dans Unity

Ouvre `Assets/Scenes/AI Test Scene.unity` avec Unity `6000.0.60f1` et clique sur **Play**. L’éditeur utilise `http://127.0.0.1:17871` par défaut via le [tunnel de développement](../Services/mater/README.md#installation-privée). Pour utiliser une autre adresse de développement, définis `CANNIBALCAFE_DEV_URL` dans l’environnement qui lance Unity.

1. Clique sur **Jouer**. Le jeu sélectionne six habitants à partir du générateur Polti et rédige leurs bios.
2. Lis les fiches et clique sur **Jouer ce personnage**. Le jeu génère les dialogues des paires de PNJ liées par Polti, par lots de quatre paires maximum. Si toutes les relations passent par ton personnage, deux PNJ qui le connaissent peuvent discuter de lui.
3. Sélectionne un habitant et envoie un message. La discussion et le brouillon sont propres à ce PNJ. Une réponse rapide attend uniquement le reste du délai de frappe simulé.
4. Clique sur **Ouvrir les archives** et sélectionne un échange. **Interroger** prépare un message pour le participant choisi. Le PNJ reçoit la même transcription que celle du dossier.

Les journaux Unity indiquent le temps de réponse du serveur avant le délai de frappe. En cas d’échec, sélectionne la fiche de secours et clique sur **Relancer la bio** avant de choisir ton personnage. La démo conserve le brouillon d’un message en échec et les lots d’échanges déjà validés.

## Compiler pour Windows

Installe le module Windows Build Support dans Unity Hub et lance PowerShell à la racine du dépôt. `CANNIBALCAFE_RELAY_URL` désigne l’adresse HTTPS publique de la démo du jury.

```powershell
$env:CANNIBALCAFE_RELAY_URL = 'https://sylvian.ddns.net/cannibalcafe'
$unityEditor = 'C:\Program Files\Unity\Hub\Editor\6000.0.60f1\Editor\Unity.exe'
& $unityEditor -batchmode -quit -nographics -projectPath "$PWD" -buildTarget Win64 `
  -executeMethod FellowshipBuild.BuildWindows -logFile -
```

Ouvre `Builds/Fellowship/CannibalCafeFellowship.exe` depuis son dossier de build. L’option `-fellowshipBuildPath` permet de choisir un autre fichier `.exe`. Dans l’éditeur, **Cannibal Café → Compiler la démo Fellowship Windows** lance le même build si la plateforme Windows est active et si Unity a été démarré avec la variable d’environnement.

Le build inclut la scène de démo et l’adresse publique. Le modèle tourne sur Mater-IA et le poste du jury y accède par Internet.

## Mesurer la latence du build

```powershell
$resultPath = Join-Path $PWD 'Builds/Fellowship/benchmark.json'
$gamePath = Join-Path $PWD 'Builds/Fellowship/CannibalCafeFellowship.exe'
$result = Start-Process -FilePath $gamePath -ArgumentList "-batchmode -nographics -fellowshipBenchmark `"$resultPath`"" -WindowStyle Hidden -Wait -PassThru
$result.ExitCode
Get-Content $resultPath
```

Le build parcourt la génération des six fiches, les échanges de Polti et l’interrogation d’un participant depuis une archive. Il mesure ensuite trente réponses sur le modèle déjà sollicité, sans compter le délai de frappe. Le JSON contient les durées, les percentiles p50 et p95 et les compteurs d’échec. Le code de sortie vaut `0` si le parcours et les trente réponses réussissent, `1` si le parcours est incomplet ou des requêtes ont échoué et `2` si le relevé ne peut pas être écrit.
