<p align="center">
  <img src="assets/thumb.png" alt="Smart Rating" width="640">
</p>

<h1 align="center">Smart Rating for Jellyfin</h1>

<p align="center">
  <b>Consistent parental ratings for Jellyfin, computed from several countries' rating systems.</b>
</p>

<p align="center">
  <a href="https://github.com/MarvinBost/jellyfin-plugin-smartrating/actions/workflows/build.yml"><img alt="Build" src="https://img.shields.io/github/actions/workflow/status/MarvinBost/jellyfin-plugin-smartrating/build.yml?branch=main&label=build"></a>
  <a href="https://github.com/MarvinBost/jellyfin-plugin-smartrating/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/MarvinBost/jellyfin-plugin-smartrating"></a>
  <a href="https://github.com/MarvinBost/jellyfin-plugin-smartrating/releases"><img alt="Downloads" src="https://img.shields.io/github/downloads/MarvinBost/jellyfin-plugin-smartrating/total"></a>
  <img alt="Jellyfin" src="https://img.shields.io/badge/Jellyfin-12.2-00a4dc?logo=jellyfin&logoColor=white">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-10.0-512bd4?logo=dotnet&logoColor=white">
  <a href="LICENSE"><img alt="License" src="https://img.shields.io/github/license/MarvinBost/jellyfin-plugin-smartrating"></a>
</p>

---

## Why this plugin exists

Jellyfin's parental controls are simple: each title has a rating, each user profile has a maximum rating,
and anything above that maximum is hidden. The weak point is the rating itself. Jellyfin uses the
certification of **a single country**, usually the library's metadata country as provided by TMDB, and
national rating boards disagree a lot.

France is a good example. The CNC is one of the most permissive boards in the world:

| Title                          | 🇫🇷 France         | 🇩🇪 Germany | 🇺🇸 USA | 🇬🇧 UK |
| ------------------------------ | ----------------- | ---------- | ------ | ----- |
| _The Godfather Part II_ (1974) | **All audiences** | 12         | R      | 15    |
| _Iron Man_ (2008)              | **12**            | 12         | PG-13  | 12A   |

With French metadata, a child profile limited to **10** can watch _The Godfather Part II_, a violent and
dark film that most parental guides recommend from 16, but **cannot** watch _Iron Man_. Parental control
should not work that way.

**Smart Rating fixes these inconsistencies.** Instead of trusting a single board, it looks at what several
countries decided and keeps a consensus age. One overly lenient or overly strict board can no longer decide
for your children.

## How it works

1. **Fetch:** for every movie and series, the plugin reads the certifications of several countries from
   TMDB. By default, ten countries: 🇫🇷 FR, 🇩🇪 DE, 🇺🇸 US, 🇬🇧 GB, 🇳🇱 NL, 🇮🇪 IE, 🇦🇺 AU, 🇧🇷 BR, 🇪🇸 ES, 🇨🇦 CA.
   When they give too few ratings (often the case for French comedies), every country known to TMDB is used.
2. **Convert to ages:** each certification becomes a minimum age through **Jellyfin's own rating tables**
   (US `R` → 17, UK `15` → 15, FSK `16` → 16, FR `TP` → 0…), so results match what Jellyfin already uses.
   A few wrong entries of these tables are corrected first: Jellyfin rates the Australian `PG` as 15, the Irish
   `PG` as 12 and the Spanish `7` as 11, where the plugin uses 8, 8 and 7.
3. **Combine:** it takes the **upper median** age. With an odd number of countries, this is the middle
   value. With an even number, it is the higher of the two middle values, so one lenient board cannot pull the
   result down through an average. The plain median, a strict mode (75th percentile) and the maximum are
   also available.
4. **Round up:** it rounds the result up to the next level offered in user profiles
   (0, 6, 9, 10, 12, 13, 14, 16, 18). When in doubt, it picks the safer level.
5. **Apply:** it writes the age into the item's **Custom rating** field. Jellyfin's parental filter checks
   that field before the official rating, and metadata refreshes never overwrite it. For a series, the
   rating also applies to all its seasons and episodes.
6. **Keyword rules (optional):** the title's tags (TMDB keywords) can raise the age for themes that rating
   boards often underrate, such as sex comedies or sexual violence. See [Keyword rules](#keyword-rules).
7. **Show (optional):** it can also display the age on the item's page, in place of the official rating.

Example with four countries, for readability:

| Title                      | FR  | DE  | US  | GB  | Sorted ages           | Upper median | **Smart Rating** |
| -------------------------- | --- | --- | --- | --- | --------------------- | ------------ | ---------------- |
| _The Godfather Part II_    | 0   | 12  | 17  | 15  | 0 · 12 · **15** · 17  | 15           | **16**           |
| _Iron Man_                 | 12  | 12  | 13  | 12  | 12 · 12 · **12** · 13 | 12           | **12**           |
| _God Forgives... I Don't!_ | 0   | 16  | –   | –   | 0 · **16**            | 16           | **16**           |

A profile limited to 12 can now watch _Iron Man_ but not _The Godfather Part II_. With a plain median, the last
film would get 8 (rounded to 9), the average of "all audiences" and "16".

## Installation

### From the plugin repository (recommended)

1. In Jellyfin, open **Dashboard → Plugins → Repositories** (or **Catalog → ⚙️**) and add a repository:
   - **Name:** `Smart Rating`
   - **URL:**
     ```
     https://raw.githubusercontent.com/MarvinBost/jellyfin-plugin-smartrating/main/manifest.json
     ```
2. Open the **Catalog**, find **Smart Rating** under _Metadata_ and click **Install**.
3. **Restart Jellyfin.**

Updates then show up in the catalog like any official plugin.

### Manual installation

1. Download `smart-rating_x.y.z.zip` from the [latest release](https://github.com/MarvinBost/jellyfin-plugin-smartrating/releases/latest).
2. Extract it into a `SmartRating` folder inside your server's `plugins` directory:
   - Windows: `%ProgramData%\Jellyfin\Server\plugins\SmartRating\`
   - Linux: `/var/lib/jellyfin/plugins/SmartRating/`
   - Docker: `/config/plugins/SmartRating/`
3. Restart Jellyfin.

## Configuration

1. Get a free **TMDB API key** at <https://www.themoviedb.org/settings/api>. Both the v3 API key and the
   v4 read access token work.
2. Open **Dashboard → Plugins → Smart Rating**, paste the key and click
   **Enregistrer et recalculer toute la bibliothèque** ("Save and recalculate the whole library").
3. In each child's profile (**Dashboard → Users → Parental control**):
   - set **Maximum allowed parental rating** (for example `12`);
   - tick **Block items with no rating information** for Movies and Shows, so that titles the plugin could not rate stay hidden.

| Setting                                  | Default       | Description                                                                                                                                                                                                                                                         |
| ---------------------------------------- | ------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Process new items automatically          | ✅            | Recompute the rating after each metadata refresh of a movie or series.                                                                                                                                                                                              |
| TMDB API key                             | –             | Required.                                                                                                                                                                                                                                                           |
| Libraries                                | all           | Movie, TV and mixed libraries to process. If none is ticked, every library is processed. When a library is unticked, the ratings the plugin wrote there are removed on the next run.                                                                                |
| Countries                                | 10 countries  | ISO 3166-1 codes, comma-separated (`UK` is accepted for `GB`). Default: `FR,DE,US,GB,NL,IE,AU,BR,ES,CA`. The more countries, the less one lenient or strict board weighs.                                                                                          |
| Method                                   | Upper median  | `Upper median` (recommended), `Median` (average of the two middle values), `Strict` (75th percentile: the age at least a quarter of the countries require) or `Maximum` (strictest country wins).                                                                  |
| Minimum rated countries                  | `2`           | Below this, the item keeps its official rating.                                                                                                                                                                                                                     |
| Use every country for little-known films | ✅            | When the selected countries give fewer ratings than the minimum, every certification known to TMDB is used.                                                                                                                                                        |
| Keyword rules – mode                     | Simulation    | `Simulation`, `Appliquer` (apply) or `Désactivé` (disabled). See [Keyword rules](#keyword-rules).                                                                                                                                                                   |
| Keyword rules – rules                    | see below     | One line per age: `16: teen sex comedy, nudity`.                                                                                                                                                                                                                    |
| Show the computed age on the item's page | ❌            | Also replaces the official rating shown on the page (for example `FR-TP` becomes `16`) and locks that field so metadata refreshes keep it. The original value is restored when the option is turned off (on the next run) or by the _Remove computed ratings_ task. |
| Country labels on the item's page        | ✅            | With the option above, shows the age with the labels of the library's metadata country: `Tous publics`, `-12`, `-16` (France), `PG-13` (USA), `FSK-12` (Germany), `GB-12A` (UK). When the country has no label for that exact age, the number is shown. |
| Keep manual custom ratings               | ✅            | A custom rating you typed yourself is never overwritten.                                                                                                                                                                                                            |
| Simulation mode                          | ❌            | Computes and logs the ages (`[simulation] Title : 12 -> 16 (…)`) without changing anything. Use it to check a new setting before applying it.                                                                                                                     |

> **Why doesn't the item's page change?** By default, the plugin only writes the **Custom rating**, which drives
> parental controls but is not shown on the page. The badge keeps showing the official rating. To check a title,
> open **Edit metadata**, or log in with the child's account. To see the computed age on the page, turn on
> _Show the computed age on the item's page_.

### Keyword rules

National boards focus on violence and language and are often lenient with sexual content. _American Pie_,
for example, is rated 12 in France and Germany. Keyword rules use the tags Jellyfin already imports from TMDB
(the _Tags_ line on the item's page) to raise the age of such titles.

```
18: pornography, erotic movie, softcore
16: teen sex comedy, sex comedy, nudity, full frontal nudity, sex scene, rape, sexual assault, sexual abuse, incest, gore, drug addiction, heroin, strip club, prostitute, prostitution, erotic thriller
14: sex, drug use, cocaine
12: suicide
```

These defaults were checked against a real library of 1,150 titles: with ten countries, the adult tags above
(rape, gore, drugs, strip club…) are never found on a title rated 10 or under. `suicide` is
lower because family films carry it too (_Le Grand Bleu_). `torture` is left out: it is put on too many
all-audience films (_L'Aile ou la Cuisse_, _Indiana Jones and the Temple of Doom_).

- One line per age, keywords separated by commas. Lines starting with `#` are ignored.
- Rules **only raise** the age: final age = max(country age, highest matching rule), rounded up to the next profile level.
- Matching is on the **whole tag**, ignoring case: `sex` does not match `sussex`, `sexy` or `sex education`.
- They also apply to titles rated in a single country, on top of their official rating.
- Avoid generic tags such as `violence`, `murder` or `death`: many all-audience films (Harry Potter, Marvel…) have them.

| Mode                     | Behaviour                                                                                                                        |
| ------------------------ | -------------------------------------------------------------------------------------------------------------------------------- |
| **Simulation** (default) | Nothing is changed. Each title that would be raised is logged as `[simulation] le mot-clé « … » ferait passer l'âge de 12 à 16`. |
| **Appliquer** (Apply)    | The rules raise the age. The log line ends with `; mot-clé « teen sex comedy » -> 16`.                                           |
| **Désactivé** (Disabled) | Rules are ignored.                                                                                                               |

Start with the simulation, run a recalculation, read the `[simulation]` lines, adjust the rules, then switch to _Appliquer_.

> TMDB keywords are entered by the community. Some films have many, others almost none, so rules will not catch
> everything. Manual overrides remain the way to handle a specific title.

### Scheduled tasks

| Task                                                                         | Trigger       | Purpose                                                                                                                |
| ---------------------------------------------------------------------------- | ------------- | ---------------------------------------------------------------------------------------------------------------------- |
| **Recalculer les classifications parentales** (Recalculate parental ratings) | Daily at 3:00 | Recomputes every movie and series.                                                                                     |
| **Supprimer les classifications calculées** (Remove computed ratings)        | Manual        | Removes every rating written by the plugin and restores the original official ratings. Run it **before uninstalling**. |

### Overriding a single title

Edit the title's metadata and type an age in **Custom rating** (for example `16`). The plugin only changes
values it wrote itself, so your override is kept.

### Checking the results

Every change is logged with its details:

```
The Godfather Part II : 12 -> 16 (AU=15, BR=14, DE=12, ES=18, FR=12, GB=15, IE=18, NL=16, US=17 -> 15 -> 16)
```

Each line reads: the previous age, the new age, then the details: the age for each country, the combined value
and the level actually written. `tous pays :` before the details means the fallback to every country was used.

## Limitations

- Titles without a TMDB id are left untouched.
- TMDB certifications are entered by the community and are sometimes missing or wrong. The median reduces
  the impact of a single bad value.
- Titles rated in a single country, even after the fallback to every country (often French films that only have
  a CNC rating), keep their official rating.
- Ratings say how old a viewer should be. They do not describe the content itself. Use them as a safety net,
  not as a replacement for parental judgement.

## Building from source

Requirements: [.NET SDK 10](https://dotnet.microsoft.com/download).

```powershell
./build.ps1        # runs the tests, builds and packages into dist/
```

or

```bash
dotnet test
dotnet publish Jellyfin.Plugin.SmartRating -c Release -o dist
```

### Releasing

1. Add a `## [1.1.0] - YYYY-MM-DD` section to [`CHANGELOG.md`](CHANGELOG.md), commit and push.
2. Tag and push:
   ```bash
   git tag v1.1.0 && git push origin v1.1.0
   ```

The [release workflow](.github/workflows/release.yml) then:

1. extracts the `1.1.0` section of the changelog (the release fails if it is missing);
2. runs the tests and builds the plugin;
3. publishes `smart-rating_1.1.0.zip` as a GitHub release, using that section as release notes;
4. adds the version, its checksum and its notes to [`manifest.json`](manifest.json) on `main`. Jellyfin servers
   then offer the update and show the notes in the plugin catalog.

## Changelog

See [CHANGELOG.md](CHANGELOG.md).

## Contributing

Issues and pull requests are welcome, especially for new countries, edge cases in TMDB data, or
translations of the configuration page.

## License

[GPL-3.0](LICENSE). Jellyfin itself is GPL-3.0, so plugins that link against it must use a compatible license.

_This product uses the TMDB API but is not endorsed or certified by TMDB._
