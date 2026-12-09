# Smart Rating : plugin Jellyfin 12.2

Calcule une classification parentale plus cohérente que celle d'un seul pays.

## Le problème

Le contrôle parental de Jellyfin compare la classification de chaque titre au plafond du profil.
Avec les métadonnées françaises (CNC via TMDB), *Le Parrain, 2e partie* est « Tous publics » alors
qu'*Iron Man* est « -12 » : un profil à 12 ans voit le premier et pas le second.

## Ce que fait le plugin

1. Il récupère sur TMDB les classifications **FR, DE, US et GB** de chaque film et série.
2. Il convertit chacune en âge avec **les tables de Jellyfin** (US R = 17, UK 15 = 15, FSK 16 = 16, FR TP = 0…).
3. Il prend la **médiane** (ou le maximum, au choix).
4. Il **arrondit au palier supérieur** proposé dans les profils (0, 6, 9, 10, 12, 13, 14, 16, 18).
5. Il écrit le résultat dans **Classification personnalisée**. Ce champ est prioritaire sur la
   classification officielle pour le contrôle parental et n'est jamais écrasé par une actualisation des métadonnées.
   Pour une série, la valeur est propagée aux saisons et aux épisodes.

| Titre | FR | DE | US | GB | Médiane | Résultat |
|---|---|---|---|---|---|---|
| Le Parrain 2 | TP (0) | 16 | R (17) | 15 | 15,5 | **16** |
| Iron Man | 12 | 12 | PG-13 (13) | 12A (12) | 12 | **12** |

## Installation

1. Lancer `./build.ps1`. Il exécute les tests, compile, puis crée `dist/SmartRating_1.0.0.0/` (et un .zip).
2. Copier le dossier `SmartRating_1.0.0.0` dans le dossier `plugins` des données du serveur :
   - Windows : `%ProgramData%\Jellyfin\Server\plugins\`
   - Docker / Linux : `/config/plugins/` ou `/var/lib/jellyfin/plugins/`
3. Redémarrer Jellyfin.
4. Tableau de bord → Extensions → **Smart Rating** : saisir une clé API TMDB (gratuite sur
   https://www.themoviedb.org/settings/api), puis **Enregistrer et recalculer toute la bibliothèque**.
5. Dans le profil de l'enfant : choisir la classification maximale (ex. 12) et cocher **Bloquer les
   éléments sans classification** pour les films et les séries.

## Fonctionnement au quotidien

- Les nouveaux films et séries sont traités automatiquement après l'actualisation de leurs métadonnées.
- La tâche planifiée **Recalculer les classifications parentales** tourne chaque nuit à 3 h.
- **Forcer un âge** : Modifier les métadonnées → Classification personnalisée (ex. `16`). Le plugin
  ne touche pas à une valeur qu'il n'a pas écrite lui-même.
- **Désinstaller proprement** : lancer d'abord la tâche **Supprimer les classifications calculées**.
- Les détails du calcul apparaissent dans les journaux du serveur, par exemple
  `Le Parrain 2e partie : DE=16, GB=15, US=17 -> 16 -> 16`.

## Limites

- Un titre sans identifiant TMDB n'est pas modifié.
- Un titre classé dans moins de 2 pays (réglable) n'est pas modifié : sa classification officielle reste utilisée.
- Les classifications TMDB sont saisies par la communauté : la médiane limite l'effet d'une erreur isolée.
