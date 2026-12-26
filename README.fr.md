# ForkPlus

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Build](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml/badge.svg)](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/hebin123456/ForkPlus)](https://github.com/hebin123456/ForkPlus/releases)
[![Pages](https://img.shields.io/badge/docs-GitHub%20Pages-blue?logo=githubpages&logoColor=white)](https://hebin123456.github.io/ForkPlus/)

ForkPlus est un client Git pour Windows, Linux et macOS développé avec .NET 10, Avalonia 12 et Rust. Explorez le graphe des commits, comparez des fichiers, gérez les arbres de travail et récupérez les mises à jour de plusieurs dépôts. Vous pouvez aussi indexer une partie des modifications, examiner les différences, résoudre les conflits et annuler des opérations dans la même fenêtre.

**[Télécharger](https://github.com/hebin123456/ForkPlus/releases/latest)** · [Notes de version](RELEASE_NOTE.md) · [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest)

> Pour l'environnement de build et les étapes de compilation, voir [BUILDING.md](BUILDING.md).

[English](README.en.md) | [简体中文](README.md) | [繁體中文](README.zh-Hant.md) | [日本語](README.ja.md) | [한국어](README.ko.md) | [Français](README.fr.md) | [Deutsch](README.de.md) | [Español](README.es.md)

## Fonctionnalités principales

- **Multiplateforme** : couche UI multiplateforme basée sur Avalonia 12 ; la CI produit en parallèle des builds Windows x64 / Windows ARM64 / Linux x64 / Linux ARM64 / macOS arm64 / macOS x64, publiés en mode autonome (self-contained, aucune installation du runtime .NET nécessaire)
- **Prise en charge multilingue** : 8 langues intégrées (anglais, chinois simplifié, chinois traditionnel, japonais, coréen, français, allemand, espagnol), extensibles via des fichiers JSON
- **Thèmes multiples** : 22 habillages intégrés (Light/Dark, Solarized, GitHub, Dracula, Monokai, ainsi que rouge/orange/jaune/vert/cyan/bleu/violet — chacun en version claire et sombre) plus surcharges de couleurs personnalisées appliquées instantanément
- **[Vue de l’espace de travail](docs/evidence/e2e/workspace-overview/01-workspace.png)** Comparez les changements, les conflits et les écarts avec la branche amont des dépôts, arbres de travail liés et sous-dépôts Git MM. Fermer un onglet conserve le dépôt dans l’espace de travail.
- La **récupération groupée** actualise les distants des dépôts cochés sans fusion. Vous pouvez l’arrêter ou relancer uniquement les échecs.
- **Synchronisation Git MM** Vérifiez les dépôts détectés localement, même masqués. Consultez les changements de HEAD, de commits et de fichiers même après une interruption. Chaque synchronisation forcée nécessite une confirmation.
- **Tâches** Regroupez les fichiers par tâche et conservez vos brouillons de commit par arbre de travail. L’IA peut suggérer des groupes sur demande. Tous les fichiers indexés restent visibles. Changez d’arbre de travail depuis le menu des branches.
- **Git 2.56+** Consultez les branches locales fusionnées et les répertoires propres à chaque arbre de travail ou partagés. Indexez uniquement les fichiers sélectionnés dont les conflits sont résolus.
- **Carte de chaleur des contributions** : carte de chaleur des commits façon GitHub sur 53 semaines × 7 jours, avec légende de l'échelle de couleurs et résumé statistique (total des commits / plus longue série / jour le plus actif) ; le survol affiche le nombre de commits du jour et le top 3 des auteurs
- **Suivi des branches distantes** : l'action « Suivre » du clic droit devient un menu à deux niveaux groupé par distant, avec une boîte de recherche épinglée pour retrouver rapidement une branche parmi de nombreux distants
- Installez `git-ai` pour les statistiques et l’attribution du code généré par IA. La revue de code, la rédaction des messages de commit et l’aide au développement utilisent le service de modèles défini dans les préférences.

## Outils et installation

| Outil | Disponibilité | Rôle |
| --- | --- | --- |
| Git 2.56.1 | Inclus | Exécute les commits, fetch, pull, push et les opérations sur les arbres de travail. |
| Git LFS | Fourni avec Git intégré | Suit les fichiers volumineux. Avec le Git du système, vérifiez que `git lfs version` fonctionne. |
| [Biturbo](https://github.com/hebin123456/Biturbo) | Inclus | Lit les commits et références, met en cache le graphe, calcule la carte proportionnelle et lance certains sous-processus Git. |
| [tokei](https://github.com/hebin123456/tokei) | Inclus | Compte les lignes de code, de commentaires et les lignes vides par langage pour un arbre de travail, une branche ou un tag. Sur Mac avec puce Apple, cet outil nécessite Rosetta 2. |
| [gitflow-avh](https://github.com/petervanderdoes/gitflow-avh) | Installation séparée | ForkPlus utilise `git flow` pour créer et terminer les branches Git Flow. |
| [`git-mm` 3.0+](gitmm/README.fr.md) | Installation séparée | Initialise un espace de travail à partir d’un manifeste et synchronise les dépôts. |
| [`git-ai`](https://github.com/hebin123456/git-ai-release/releases) | Installation séparée | Indique les contributions de l’IA et leurs statistiques par commit et par modification. |
| [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest) | Installation séparée | Ajoute des vues de comparaison. Les vues image et hexadécimale sont incluses. Choisissez les extensions selon votre plateforme. |

### Choix de Git et identifiants

Les six paquets incluent Git 2.56.1. La variable `forkgitinstance` et un chemin personnalisé valide sont prioritaires. Sélectionnez **ForkPlus Git** dans les préférences pour utiliser la version intégrée.

Gérez les comptes HTTP(S) dans **Préférences → Identifiants**. Précisez le port si nécessaire, par exemple `git.example.com:8443`. Git MM utilise ForkPlus.AskPass pour l’initialisation et la synchronisation. Réactiver la demande efface le mot de passe enregistré et conserve le nom d’utilisateur. Les réponses sans hôte restent limitées à la session. Protégez `credentials.json`, qui contient les mots de passe mémorisés en clair.

## Structure du dépôt

```
ForkPlus/
├── src/
│   ├── ForkPlus/              # Source de l'application principale (UI multiplateforme Avalonia 12), XAML, assets
│   │   ├── Biturbo/           # Liaisons P/Invoke pour la bibliothèque native biturbo
│   │   ├── Languages/         # Fichiers de traduction multilingues (JSON)
│   │   │   ├── zh-Hans.json   # Chinois simplifié
│   │   │   ├── zh-Hant.json   # Chinois traditionnel
│   │   │   ├── ja-JP.json     # Japonais
│   │   │   ├── ko-KR.json     # Coréen
│   │   │   ├── fr-FR.json     # Français
│   │   │   ├── de-DE.json     # Allemand
│   │   │   ├── es-ES.json     # Espagnol
│   │   │   └── README.md      # Description du format de fichier de langue
│   │   └── ...
│   ├── ForkPlus.AskPass/      # Assistant askpass Git/SSH
│   ├── ForkPlus.RI/           # Assistant éditeur de rebase interactif
│   ├── ForkPlus.AutoUpdater/  # Assistant de mise à jour automatique (téléchargement, vérification, remplacement du répertoire d'installation puis redémarrage du programme principal)
│   ├── ForkPlus.Plugins.Abstractions/ # Contrats de plugin (IDiffViewPlugin / IPluginMetadata, etc., partagés entre l'hôte et les plugins)
│   ├── ForkPlus.Plugins.Ui/   # Composants UI de vue de comparaison partagés entre l'hôte et les plugins intégrés
│   ├── ForkPlus.Plugins.Image/# Plugin intégré de comparaison d'images (distribué via le répertoire plugins/<AssemblyName>/)
│   ├── ForkPlus.Plugins.Hex/  # Plugin intégré de comparaison binaire / Hex (idem)
│   ├── ForkPlus.Tests/        # Tests unitaires xUnit (dont tests de fumée UI Avalonia.Headless)
│   ├── ForkPlus.AskPass.Tests/# Tests unitaires de l'assistant AskPass
│   ├── ForkPlus.RI.Tests/     # Tests unitaires de l'assistant RI
│   ├── ForkPlus.AutoUpdaterTests/ # Tests unitaires de l'assistant de mise à jour automatique
│   └── ForkPlus.Plugins.Tests/# Tests unitaires des contrats de plugin et des plugins intégrés
├── third_party/               # Binaires natifs récupérés à la compilation (voir « Bibliothèque native biturbo » ci-dessous)
├── gitmm/                     # Documentation de référence du flux de travail git mm
└── .github/workflows/         # Configuration CI GitHub Actions
```

## Compilation

### Prérequis

- Windows 10 ou version ultérieure / Linux / macOS (multiplateforme)
- .NET 10 SDK
- IDE (facultatif) : Visual Studio 2026 (Windows ; ouvrez la solution en un clic via `OpenForkPlusInVS2026.cmd` à la racine du dépôt), Rider ou VS Code
- Pour une installation externe de [Git](https://github.com/hebin123456/git-release/releases), la version minimale est 2.31 et la version recommandée est 2.40 ou ultérieure. Git MM nécessite une installation séparée de `git-mm` 3.0 ou ultérieur. Son chemin est configurable dans les préférences.

### Étapes de compilation

La première compilation nécessite un accès à NuGet et GitHub. Exécutez cette commande à la racine du dépôt.

```bash
dotnet build ForkPlus.sln -c Release
```

La publication télécharge l’archive Git depuis [desktop/dugite-native](https://github.com/desktop/dugite-native/releases) et vérifie son empreinte SHA-256 avec [BundledGit.props](src/ForkPlus/Git/BundledGit.props). Une compilation classique avec `dotnet build` n’inclut pas Git.

Vous pouvez aussi ouvrir directement `ForkPlus.sln` à la racine du dépôt avec Visual Studio 2026.

### Bibliothèque native biturbo

Le composant natif biturbo (Rust) fournit la mise en page du treemap du dépôt, le cache du graphe de commits, l'analyse des en-têtes de révision, etc. **Ce binaire n'est pas commis dans ce dépôt** ; il est récupéré à la compilation depuis la dernière version du [dépôt Biturbo](https://github.com/hebin123456/Biturbo), avec sélection du fichier selon la plateforme :

| Plateforme | Fichier |
|------|------|
| Windows x64 | `third_party/biturbo.dll` |
| Windows ARM64 | `biturbo-arm64.dll` → `third_party/biturbo.dll` |
| Linux x64 | `third_party/libbiturbo.so` |
| Linux arm64 | `third_party/libbiturbo.so` (télécharger l'artefact `libbiturbo-arm64.so` de la release Biturbo puis le renommer) |
| macOS arm64 | `third_party/libbiturbo.dylib` |
| macOS x64 | `libbiturbo-x64.dylib` → `third_party/libbiturbo.dylib` |

Mécanismes (voir [ForkPlus.csproj](src/ForkPlus/ForkPlus.csproj)) :

- Cible `RestoreBiturbo` (`BeforeTargets=Build`) : télécharge automatiquement la bibliothèque native manquante de la plateforme courante (PowerShell sous Windows, bash + curl sous Linux/macOS en choisissant `.so` / `.dylib` selon `uname -s`, avec branchement aarch64 sous Linux via `uname -m`, reprises incluses)
- Cibles `CopyHelperExecutables` / `PublishHelperExecutables` (`AfterTargets=Build` / `Publish`) : copient la bibliothèque native et les sorties des sous-processus AskPass/RI vers les répertoires Build / Publish
- `.gitignore` exclut déjà ces fichiers sous `third_party/`

La première compilation nécessite donc un accès réseau à GitHub ; sur la CI, le workflow les télécharge et les vérifie explicitement (non vide et > 1 Mo), la cible `RestoreBiturbo` du csproj servant de solution de repli.

### tokei

[tokei](https://github.com/XAMPPRocky/tokei) (sous licence MIT) alimente le panneau « lignes de code ». À la compilation, le **binaire précompilé** est récupéré depuis la dernière version du dépôt [hebin123456/tokei](https://github.com/hebin123456/tokei), sans chaîne d'outils Rust locale :

- Windows x64 / ARM64 → exe seul, enregistré sous `third_party/tokei.exe`
- Linux x64 / Linux arm64 / macOS → tar.gz (contenant le binaire `tokei` seul), extrait vers `third_party/tokei`
- Linux arm64 utilise l'artefact `tokei-aarch64-unknown-linux-gnu.tar.gz` ; l'artefact macOS est x86_64 et s'exécute sur Apple Silicon via Rosetta 2

Même mécanisme que biturbo : la cible `RestoreTokei` (`BeforeTargets=Build`) récupère automatiquement, la CI télécharge et vérifie explicitement, et `.gitignore` exclut les artefacts.

### Source d'OxyPlot.Avalonia

La bibliothèque de graphiques [OxyPlot.Avalonia](https://github.com/oxyplot/oxyplot-avalonia) (sous licence MIT) alimente les contrôles de tracé du panneau de statistiques. **Le dépôt officiel est resté sur Avalonia 11 et ne publie aucun binaire** ; ce dépôt consomme donc le **paquet NuGet précompilé** publié par le fork [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) (compilé nativement pour Avalonia 12.1.1, double ciblage net8.0 / net10.0) :

- Les versions du paquet portent un suffixe de préversion `-avalonia12.x` (ex. `2.1.2-avalonia12.1`) et ne peuvent jamais être confondues avec le `2.1.2` officiel de nuget.org (destiné à Avalonia 11) ; la restauration ne peut toucher que le paquet du fork
- Au moment du build, `OxyPlot.Avalonia.<version>.nupkg` est téléchargé depuis la dernière Release du fork vers `third_party/nuget/` (source de répertoire local enregistrée par le `nuget.config` à la racine du dépôt) et restauré via `PackageReference`
- Mécanisme de récupération : cible `RestoreOxyPlotAvalonia` de ForkPlus.csproj (`BeforeTargets=Restore;Build`, pour le développement local) plus une étape de téléchargement explicite dans la CI (build.yml, pour contourner les différences de MSBuild Exec sur les runners macOS) ; `.gitignore` exclut les artefacts
- Mise à niveau = modifier `AvaloniaVersion` dans le fork, publier un tag `v*` et une nouvelle Release ; ce dépôt ne change que le point unique `OxyPlotAvaloniaPackageVersion` dans `ForkPlus.csproj`

### Intégration continue

[GitHub Actions](.github/workflows/build.yml) · Le workflow par défaut compile six cibles et exécute les tests sous Linux. Un tag `v*` déclenche la publication après validation des compilations et des tests. Une exécution manuelle peut se limiter aux tests.

| Matrice | Runner | RID |
|--------|--------|-----|
| windows-x64 | windows-latest | win-x64 |
| windows-arm64 | windows-11-arm (runner ARM64 natif, gratuit pour les dépôts publics) | win-arm64 |
| linux-x64 | ubuntu-latest | linux-x64 |
| linux-arm64 | ubuntu-22.04-arm (runner ARM64 natif, gratuit pour les dépôts publics) | linux-arm64 |
| macos-arm64 | macos-latest | osx-arm64 |
| macos-x64 | macos-latest (cross-publish sur Apple Silicon) | osx-x64 |

Les paquets incluent le runtime .NET 10, Git, AskPass, RI, le programme de mise à jour, Biturbo, tokei, les fichiers de langue et les extensions Image et Hex. [Releases](https://github.com/hebin123456/ForkPlus/releases) · [Actions](https://github.com/hebin123456/ForkPlus/actions)

## Tests

- Tests unitaires : `dotnet test src/ForkPlus.Tests/ForkPlus.Tests.csproj` (dont tests de fumée et de bout en bout Avalonia.Headless, multiplateformes, exécutés avec les tests unitaires)
- La CI exécute la suite complète (y compris les tests des assistants AskPass/RI) sur un runner Ubuntu lors des builds de tag et des déclenchements manuels ; elle dépend de gitflow-avh et git-lfs (voir les commentaires du workflow)

## Prise en charge multilingue

### Langues intégrées

| Code de langue | Nom affiché | Statut |
|-----------------|-------------|--------|
| `en` | English | Langue source |
| `zh-Hans` | 简体中文 | Complet |
| `zh-Hant` | 繁體中文 | Complet |
| `ja-JP` | 日本語 | Complet |
| `ko-KR` | 한국어 | Complet |
| `fr-FR` | Français | Complet |
| `de-DE` | Deutsch | Complet |
| `es-ES` | Español | Complet |

### Ajout d'une nouvelle langue

Créez un nouveau fichier `<code-langue>.json` dans le répertoire `src/ForkPlus/Languages/` — aucune modification de code n'est requise. Format de fichier :

```json
{
  "code": "ko",
  "name": "한국어",
  "translations": {
    "Preferences": "환경설정",
    "General": "일반",
    "Commit": "커밋"
  }
}
```

Voir [src/ForkPlus/Languages/README.md](src/ForkPlus/Languages/README.md) pour plus de détails.

### API d'internationalisation

La base de code utilise les API suivantes pour l'internationalisation :

- `PreferencesLocalization.Current("English text")` — Traduction simple de chaîne
- `PreferencesLocalization.FormatCurrent("...{0}...", args)` — Traduction de chaîne paramétrée
- `PreferencesLocalization.Translate(text, language)` — Traduction pour une langue spécifique

## Téléchargement

- Artefacts de build CI (exécutions manuelles sans tag) : page [Actions](https://github.com/hebin123456/ForkPlus/actions) → l'exécution build correspondante → Artifacts (autonomes, runtime .NET 10 intégré, rien à installer)
- Versions officielles : [page Releases](https://github.com/hebin123456/ForkPlus/releases) (autonomes, runtime .NET 10 intégré, rien à installer, zip des six plateformes)
- Pour les modifications de chaque version, consultez les [Release Notes](RELEASE_NOTE.md) (y compris l'historique de l'édition WPF)

## Conventions de développement

- Lors de la modification de l'application elle-même, restez dans le répertoire `src/ForkPlus` ; les binaires d'exécution sous `third_party/` (bibliothèque native biturbo, tokei) sont récupérés automatiquement à la compilation — ne commettez pas de binaires manuellement
- La compilation réutilise les fichiers de `third_party/`. Pour actualiser Biturbo ou tokei, déplacez le binaire précédent avant de recompiler.
- OxyPlot.Avalonia est consommé comme nupkg précompilé du fork [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) (compilé pour Avalonia 12.1.1 ; le paquet officiel est bloqué sur Avalonia 11 et son XAML IL lève une MissingMethodException sur 12 à l'exécution), récupéré à la compilation depuis la dernière release de ce fork

## Licence

Ce projet est open source sous la [licence MIT](LICENSE).

Copyright (c) 2026 hebin123456
