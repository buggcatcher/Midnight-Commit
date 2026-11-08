# ENDPOINTS · MidnightCommit e API IGDB v4

Riferimento completo degli endpoint: quelli che il nostro backend espone oggi, quelli che
possiamo aggiungere, e tutto ciò che l'API IGDB v4 mette a disposizione.

> **Fonti e affidabilità**
> - **Schema API**: `igdbapi.proto` (lo schema Protobuf pubblicato da IGDB), nella copia mantenuta
>   dal client [go-igdb](https://github.com/bestnite/go-igdb) aggiornata al 2 settembre 2026, più i nomi degli
>   endpoint dello stesso client e di [IGDB.NET](https://github.com/kamranayub/igdb-dotnet). Il catalogo della
>   sezione 5 è **generato automaticamente** da questi file: nomi di endpoint e campi sono esatti.
> - **Sito igdb.com**: le pagine si costruiscono via JavaScript e lo strumento di lettura restituiva solo
>   copie vecchie. La mappatura della sezione 3 si basa sui contenuti attuali della home e della scheda
>   "Free Fire" copiati dal sito l'8 novembre 2026.
> - **Documentazione ufficiale** (`api-docs.igdb.com`): letta attraverso i risultati di ricerca, perché il sito
>   non risponde agli strumenti di lettura automatica.
> - Ciò che non è stato possibile confermare è segnato **(da verificare)**.
>
> Legenda: ✅ già usato nel progetto · † nome dell'endpoint dedotto, da verificare · ~~barrato~~ campo deprecato.

## Indice

1. [Endpoint attuali del nostro backend](#1-endpoint-attuali-del-nostro-backend)
2. [Endpoint proposti per il nostro backend](#2-endpoint-proposti-per-il-nostro-backend)
3. [Da igdb.com all'API](#3-da-igdbcom-allapi)
4. [Il campo `games`, campo per campo](#4-il-campo-games-campo-per-campo)
5. [Catalogo completo dell'API IGDB v4](#5-catalogo-completo-dellapi-igdb-v4)
6. [Popolarità (PopScore)](#6-popolarità-popscore)
7. [Funzioni speciali dell'API](#7-funzioni-speciali-dellapi)
8. [Query APIcalypse pronte](#8-query-apicalypse-pronte)
9. [Metriche calcolabili incrociando i dati](#9-metriche-calcolabili-incrociando-i-dati)
10. [Cosa non è disponibile via API](#10-cosa-non-è-disponibile-via-api)
11. [Regole, limiti e deprecazioni](#11-regole-limiti-e-deprecazioni)

---

## 1. Endpoint attuali del nostro backend

Base: `http://localhost:5000` in sviluppo. Tutti in sola lettura (`GET`), risposte JSON, errori in formato
Problem Details (RFC 9457). Limite: 120 richieste al minuto per IP sotto `/api/v1`.

| Metodo e percorso | Parametri | Risposta | Chiamate IGDB | Codice |
|---|---|---|---|---|
| `GET /api/v1/games` | `search`, `genre`, `platform`, `sort` (`popular` · `rating` · `newest` · `name`), `page`, `pageSize` (1-50) | `PagedResult<GameSummaryDto>` | `games` (+ header `X-Count`) | `backend/src/MidnightCommit.Api/Features/Games/GamesEndpoints.cs~18` |
| `GET /api/v1/games/lists/{list}` | `list`: `popular` · `top-rated` · `upcoming` · `new-releases`; `limit` (1-50) | `GameSummaryDto[]` | `popularity_primitives` + `games` per `popular`, solo `games` per le altre | `backend/src/MidnightCommit.Api/Features/Games/GamesEndpoints.cs~23` |
| `GET /api/v1/games/{id}` | `id` intero ≥ 1 | `GameDetailDto` o 404 | `games` con campi espansi | `backend/src/MidnightCommit.Api/Features/Games/GamesEndpoints.cs~28` |
| `GET /api/v1/genres` | — | `LookupDto[]` | `genres` | `backend/src/MidnightCommit.Api/Features/Games/GamesEndpoints.cs~32` |
| `GET /api/v1/platforms` | — | `LookupDto[]` | `platforms` | `backend/src/MidnightCommit.Api/Features/Games/GamesEndpoints.cs~33` |
| `GET /health` | — | `Healthy` | — | `backend/src/MidnightCommit.Api/Program.cs~86` |
| `GET /openapi/v1.json` | solo in Development | documento OpenAPI | — | `backend/src/MidnightCommit.Api/Program.cs~80` |

Endpoint IGDB usati oggi: **13 su 78** (`artworks`, `companies`, `covers`, `game_modes`, `game_videos`, `games`, `genres`, `involved_companies`, `platforms`, `popularity_primitives`, `screenshots`, `themes`, `websites`).

Codici di risposta: `200` ok · `400` parametri non validi (con l'elenco degli errori per campo) · `404` risorsa
inesistente · `429` troppe richieste · `503` IGDB non disponibile o credenziali Twitch rifiutate.

---

## 2. Endpoint proposti per il nostro backend

Progettati con le stesse regole di quelli attuali: risorse al plurale, sotto-risorse per i dettagli pesanti,
filtri nella query string. Priorità: **P1** poco codice e molto valore · **P2** pagine nuove · **P3** richiedono un
database nostro o un indirizzo pubblico.

### 2.1 Arricchire la scheda di un gioco

Scelta di progetto: i dati leggeri si aggiungono a `GameDetailDto` espandendo campi nella query che facciamo
già (zero chiamate in più). Quelli pesanti diventano sotto-risorse, caricate solo quando servono.

| Proposta | Dove | Fonte IGDB | Priorità |
|---|---|---|---|
| Uscite per piattaforma e regione, con stato e precisione della data | campo `releases` del dettaglio | `release_dates` (+`platform`, `release_region`, `status`, `date_format`) | P1 |
| Classificazioni per età (PEGI, ESRB, USK…) con descrizioni | campo `ageRatings` | `age_ratings` → `age_rating_organizations`, `age_rating_categories`, `age_rating_content_descriptions_v2` | P1 |
| Lingue: audio, sottotitoli, interfaccia | campo `languages` | `language_supports` → `languages`, `language_support_types` | P1 |
| Prospettive, parole chiave, motore, stato, tipo | campi del dettaglio | `player_perspectives`, `keywords`, `game_engines`, `game_status`, `game_type` | P1 |
| Voto utenti e critica separati, con il numero di voti | campi del dettaglio | `rating(_count)`, `aggregated_rating(_count)` | P1 |
| Tempo per finirlo | `GET /api/v1/games/{id}/time-to-beat` | `game_time_to_beats` (`where game_id = …`) | P1 |
| Multiplayer per piattaforma | `GET /api/v1/games/{id}/multiplayer` | `multiplayer_modes` | P1 |
| DLC, espansioni, bundle, remake, remaster, port, gioco base | `GET /api/v1/games/{id}/related` | `dlcs`, `expansions`, `standalone_expansions`, `bundles`, `remakes`, `remasters`, `ports`, `expanded_games`, `forks`, `parent_game` | P1 |
| Edizioni a confronto (Standard, Deluxe…) | `GET /api/v1/games/{id}/editions` | `game_versions` → `game_version_features`, `game_version_feature_values` | P2 |
| Dove trovarlo (negozi) | `GET /api/v1/games/{id}/stores` | `external_games` → `external_game_sources`; `websites` → `website_types` | P1 |
| Personaggi | `GET /api/v1/games/{id}/characters` | `characters` (`where games = (…)`) | P2 |
| Popolarità del gioco in tutte le fonti | `GET /api/v1/games/{id}/popularity` | `popularity_primitives` (`where game_id = …`) | P1 |
| Titoli e copertine locali | campo `localizations` | `game_localizations` → `regions`, `covers` | P2 |
| Valutazioni di contenuto sensibile | `GET /api/v1/games/{id}/content-safety` | `game_content_safety_ratings`† → `content_safety_ratings`†, `content_safety_rating_dimensions`† | P3 (da verificare) |

### 2.2 Nuove liste per la home

Si aggiungono come nuovi valori di `{list}` in `GET /api/v1/games/lists/{list}`
(`backend/src/MidnightCommit.Api/Features/Games/GameList.cs~12`): cambia solo la query.

| `list` | Significato | Fonte IGDB |
|---|---|---|
| `anticipated` | Più attesi, con data di uscita (countdown nel frontend) | `games` con `hypes > 0` e uscita futura, `sort hypes desc` |
| `want-to-play` | Più aggiunti a "Want to Play" | `popularity_primitives` tipo 2 |
| `playing` | Più giocati ora (su IGDB) | tipo 3 |
| `steam-peak` | Picco di giocatori Steam nelle 24 ore | tipo 5 (da verificare) |
| `steam-top-sellers` | Più venduti su Steam | tipo "Steam Global Top Sellers" (id da verificare) |
| `wishlisted` | Più desiderati in arrivo | tipo "Most Wishlisted Upcoming" (id da verificare) |
| `twitch` | Più guardati su Twitch | tipo "ore guardate nelle 24 ore" (da verificare) |
| `trending` | Punteggio combinato nostro | più tipi pesati (sezione 9) |

### 2.3 Nuove risorse

| Metodo e percorso | Cosa restituisce | Fonte IGDB | Priorità |
|---|---|---|---|
| `GET /api/v1/calendar?from=&to=&platform=&region=` | Uscite in un intervallo, raggruppate per giorno | `release_dates` (`sort date asc`) + `games` | P1 |
| `GET /api/v1/search?q=` | Ricerca globale: giochi, personaggi, aziende, piattaforme, temi, saghe | `search` | P1 |
| `GET /api/v1/popularity/types` | I tipi di popolarità reali con id e fonte | `popularity_types` | P1 |
| `GET /api/v1/events?when=upcoming\|past` | Eventi (showcase, conferenze) | `events` + `event_logos` | P2 |
| `GET /api/v1/events/{id}` | Evento con diretta, giochi annunciati e trailer | `events` → `games`, `videos`, `event_networks` → `network_types` | P2 |
| `GET /api/v1/companies/{id}` | Studio o editore: logo, paese, dimensione, tipo, giochi | `companies` → `company_logos`, `company_sizes`, `company_types`, `company_type_histories`, `company_websites`, `developed`, `published` | P2 |
| `GET /api/v1/engines/{id}` | Motore con giochi e piattaforme | `game_engines` → `game_engine_logos`, `companies`, `platforms` | P2 |
| `GET /api/v1/collections/{id}` | Saga con i capitoli in ordine | `collections` → `games`, `collection_relations`, `collection_memberships` | P2 |
| `GET /api/v1/franchises/{id}` | Franchise con i giochi | `franchises` → `games` | P2 |
| `GET /api/v1/platforms/{id}` | Piattaforma con famiglia, tipo, logo e versioni (CPU, memoria, risoluzioni…) | `platforms` → `platform_families`, `platform_types`, `platform_logos`, `platform_versions` | P2 |
| `GET /api/v1/characters?search=` | Personaggi | `characters` (ricercabile) | P3 |
| `GET /api/v1/languages` · `/perspectives` · `/game-modes` · `/age-ratings/organizations` | Elenchi per i nuovi filtri | `languages`, `player_perspectives`, `game_modes`, `age_rating_organizations` | P1 |
| `POST /api/v1/webhooks/igdb` | Ricezione delle notifiche di IGDB (non chiamato dal browser) | webhook IGDB (sezione 7) | P3 |
| `GET /api/v1/stats/...` | Metriche calcolate (sezione 9) | vari, con storico nel nostro database | P3 |

### 2.4 Nuovi filtri per `GET /api/v1/games`

| Parametro | Esempio | Condizione APIcalypse |
|---|---|---|
| `language` | `?language=7` | `language_supports.language = 7` (id della lingua da `/languages`) |
| `perspective` | `?perspective=1` | `player_perspectives = (1)` |
| `mode` | `?mode=3` | `game_modes = (3)` |
| `theme` | `?theme=17` | `themes = (17)` |
| `engine` | `?engine=13` | `game_engines = (13)` |
| `status` | `?status=4` | `game_status = 4` |
| `releasedFrom` / `releasedTo` | `?releasedFrom=2026-01-01` | `first_release_date >= <unix>` |
| `minVotes` | `?minVotes=50` | `total_rating_count >= 50` |

Gli id nell'esempio sono illustrativi: si leggono dagli elenchi corrispondenti. Il filtro su un campo di una
risorsa collegata (`language_supports.language`) va provato con una query reale prima di adottarlo
**(da verificare)**.

---

## 3. Da igdb.com all'API

Ogni sezione visibile sul sito, con l'endpoint che fornisce i dati.

### Home

| Sezione del sito | Endpoint | Note |
|---|---|---|
| Popular right now ("Powered by IGDB PopScore") | `popularity_primitives`, `popularity_types` | ✅ usiamo il tipo 1 |
| GOG Showcase 2026 (data e ora) | `events` (`start_time`, `time_zone`, `live_stream_url`), `event_logos` | |
| Trailer "View trailers with IGDB TV" | `game_videos` (id YouTube) | IGDB TV come servizio non è nell'API |
| Most Anticipated, con countdown giorni/ore/minuti | `games.hypes`, `first_release_date` | Il countdown si calcola nel frontend |
| Recently Reviewed (voti 1-10) | — | Le recensioni degli utenti non sono nell'API (sezione 10) |
| Recent Critics Reviews (percentuale) | `games.aggregated_rating` | Solo il voto, non il testo |
| Recently Released | `release_dates` (`date <= now`, `sort date desc`) | |
| Coming Soon | `release_dates` (`date > now`, `sort date asc`) | |
| Most Anticipated (lista con date fino al 2029) | `games.hypes` o popolarità tipo 2 | Le date future possono essere imprecise: `date_formats` |
| In-browser game demos | — | Non nell'API |
| Recently Visited | — | Cronologia del singolo utente sul sito |

### Scheda di un gioco

| Sezione del sito | Endpoint e campi |
|---|---|
| Titolo, data, "Full Release", sviluppatore | `games.name`, `first_release_date`, `release_dates.status` → `release_date_statuses`, `involved_companies` |
| Copertina, trailer | `covers`, `game_videos` |
| Voto utenti (6.4, 81 voti) e critica (N/A, 0 voti) | `rating`, `rating_count`, `aggregated_rating`, `aggregated_rating_count` |
| Genre, Platforms, descrizione | `genres`, `platforms`, `summary` |
| Main Developers, Publishers | `involved_companies` (`developer`, `publisher`, `porting`, `supporting`) → `companies` |
| Themes, Game Modes, Player Perspectives | `themes`, `game_modes`, `player_perspectives` |
| Series, Is a spin-off of, Franchises | `collections` (+ `collection_relations`, `collection_memberships`), `franchises` |
| Game Engine | `game_engines` |
| Story | `storyline` |
| Localized Titles | `game_localizations` → `regions` |
| Alternative Titles (Abbreviation, Alternative title) | `alternative_names` (`name`, `comment`) |
| Keywords | `keywords` |
| Similar Games | ✅ `similar_games` |
| IGDB ID | `games.id` |
| Releases, Detailed view (Android 2017-12-4…) | `release_dates` → `platforms`, `release_date_regions`, `date_formats` |
| Time to beat (Hastily, Normally, Completely; "Based on N submissions") | `game_time_to_beats` (`hastily`, `normally`, `completely` in secondi, `count`) |
| Links (App Store, Google Play, Official Website, Wikipedia, Twitch, YouTube…) | `websites` → `website_types`; `external_games` → `external_game_sources` |
| Age Ratings (ESRB T, PEGI 12, CERO B, USK 12, GRAC 15+, CLASS_IND 16, ACB MA 15+) | `age_ratings` → `age_rating_organizations`, `age_rating_categories`, `age_rating_content_descriptions_v2` |
| Supported Languages (audio, sottotitoli, interfaccia) | `language_supports` → `languages`, `language_support_types` |
| Rating Breakdown, Rating Over Time | — (solo totali: `rating`, `rating_count`) |
| Data completion, "Pending validation", Last updated | `games.updated_at`; completezza e convalida non sono nell'API |
| Your times, Community, liste personali | — (dati del singolo utente) |

---

## 4. Il campo `games`, campo per campo

Tutti i campi di `games` secondo lo schema, con l'uso attuale (✅) o una proposta. I campi usati sono in
`backend/src/MidnightCommit.Api/Features/Games/GameFields.cs~10` e nei campi `Detail` dello stesso file.

| Campo | Tipo | Uso nel progetto o proposta |
|---|---|---|
| `age_ratings` | AgeRating[] → `age_ratings` | Classificazione per età nella scheda e filtro per età |
| `aggregated_rating` | double | ✅ voto della critica |
| `aggregated_rating_count` | int32 | Numero di recensioni della critica (affidabilità del voto) |
| `alternative_names` | AlternativeName[] → `alternative_names` | Ricerca per sigle e titoli alternativi |
| `artworks` | Artwork[] → `artworks` | ✅ immagine di sfondo della scheda |
| `bundles` | Game[] → `games` | Sezione "Incluso in" |
| ~~`category`~~ (deprecato) | GameCategoryEnum | Deprecato: usare `game_type` |
| ~~`collection`~~ (deprecato) | Collection → `collections` | Deprecato: usare `collections` |
| `cover` | Cover → `covers` | ✅ copertina |
| `dlcs` | Game[] → `games` | Sezione DLC nella scheda |
| `expansions` | Game[] → `games` | Sezione espansioni |
| `external_games` | ExternalGame[] → `external_games` | Pulsanti "dove trovarlo" (Steam, GOG, Epic…) |
| `first_release_date` | Timestamp | ✅ data di uscita |
| ~~`follows`~~ (deprecato) | int32 | Deprecato: non usare |
| `franchise` | Franchise → `franchises` | Franchise principale |
| `franchises` | Franchise[] → `franchises` | Pagina franchise |
| `game_engines` | GameEngine[] → `game_engines` | Motore usato, pagina motore |
| `game_modes` | GameMode[] → `game_modes` | ✅ modalità |
| `genres` | Genre[] → `genres` | ✅ generi |
| `hypes` | int32 | Scaffale "più attesi", indice di attesa |
| `involved_companies` | InvolvedCompany[] → `involved_companies` | ✅ sviluppatori ed editori |
| `keywords` | Keyword[] → `keywords` | Tag e similarità calcolata |
| `multiplayer_modes` | MultiplayerMode[] → `multiplayer_modes` | Dettaglio multiplayer e co-op |
| `name` | string | ✅ titolo |
| `parent_game` | Game → `games` | Link al gioco base (per DLC ed espansioni) |
| `platforms` | Platform[] → `platforms` | ✅ piattaforme |
| `player_perspectives` | PlayerPerspective[] → `player_perspectives` | Filtro prima o terza persona |
| `rating` | double | Voto degli utenti separato dalla critica |
| `rating_count` | int32 | Numero di voti degli utenti |
| `release_dates` | ReleaseDate[] → `release_dates` | Date per piattaforma e regione, calendario |
| `screenshots` | Screenshot[] → `screenshots` | ✅ galleria |
| `similar_games` | Game[] → `games` | ✅ giochi simili |
| `slug` | string | ✅ (per URL leggibili) |
| `standalone_expansions` | Game[] → `games` | Sezione espansioni standalone |
| ~~`status`~~ (deprecato) | GameStatusEnum | Deprecato: usare `game_status` |
| `storyline` | string | ✅ trama |
| `summary` | string | ✅ descrizione |
| `tags` | int32[] | Id numerici generici: poco utili |
| `themes` | Theme[] → `themes` | ✅ temi |
| `total_rating` | double | ✅ voto complessivo |
| `total_rating_count` | int32 | ✅ numero di voti complessivo |
| `url` | string | ✅ link a igdb.com |
| `version_parent` | Game → `games` | ✅ usato nel filtro "giochi principali" |
| `version_title` | string | Nome dell'edizione (Deluxe, GOTY…) |
| `videos` | GameVideo[] → `game_videos` | ✅ trailer |
| `websites` | Website[] → `websites` | ✅ link ufficiali |
| `remakes` | Game[] → `games` | Sezione remake |
| `remasters` | Game[] → `games` | Sezione remaster |
| `expanded_games` | Game[] → `games` | Sezione versioni ampliate |
| `ports` | Game[] → `games` | Sezione port |
| `forks` | Game[] → `games` | Sezione fork |
| `language_supports` | LanguageSupport[] → `language_supports` | Lingue supportate, filtro "in italiano" |
| `game_localizations` | GameLocalization[] → `game_localizations` | Titolo e copertina locali |
| `collections` | Collection[] → `collections` | Pagina saga |
| `game_status` | GameStatus → `game_statuses` | Stato (uscito, early access, cancellato…) |
| `game_type` | GameType → `game_types` | ✅ usato nel filtro "giochi principali" |

---

## 5. Catalogo completo dell'API IGDB v4

78 endpoint, generati dallo schema. Ogni riferimento `campo`→`endpoint` si può espandere nella stessa
query con la notazione a punto: `fields cover.image_id, platforms.name;`.

### Giochi

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `games` | ✅ usato | `age_ratings`→`age_ratings`[], `aggregated_rating`, `aggregated_rating_count`, `alternative_names`→`alternative_names`[], `artworks`→`artworks`[], `bundles`→`games`[], ~~`category`~~, ~~`collection`→`collections`~~, `cover`→`covers`, `dlcs`→`games`[], `expansions`→`games`[], `external_games`→`external_games`[], `first_release_date`, ~~`follows`~~, `franchise`→`franchises`, `franchises`→`franchises`[], `game_engines`→`game_engines`[], `game_modes`→`game_modes`[], `genres`→`genres`[], `hypes`, `involved_companies`→`involved_companies`[], `keywords`→`keywords`[], `multiplayer_modes`→`multiplayer_modes`[], `name`, `parent_game`→`games`, `platforms`→`platforms`[], `player_perspectives`→`player_perspectives`[], `rating`, `rating_count`, `release_dates`→`release_dates`[], `screenshots`→`screenshots`[], `similar_games`→`games`[], `slug`, `standalone_expansions`→`games`[], ~~`status`~~, `storyline`, `summary`, `tags`[], `themes`→`themes`[], `total_rating`, `total_rating_count`, `url`, `version_parent`→`games`, `version_title`, `videos`→`game_videos`[], `websites`→`websites`[], `remakes`→`games`[], `remasters`→`games`[], `expanded_games`→`games`[], `ports`→`games`[], `forks`→`games`[], `language_supports`→`language_supports`[], `game_localizations`→`game_localizations`[], `collections`→`collections`[], `game_status`→`game_statuses`, `game_type`→`game_types` |
| `game_types` | — | `type` |
| `game_statuses` | — | `status` |
| `game_release_formats` | — | `format` |
| `alternative_names` | — | `comment`, `game`→`games`, `name` |
| `game_localizations` | — | `name`, `cover`→`covers`, `game`→`games`, `region`→`regions` |
| `keywords` | — | `name`, `slug`, `url` |
| `genres` | ✅ usato | `name`, `slug`, `url` |
| `themes` | ✅ usato | `name`, `slug`, `url` |
| `game_modes` | ✅ usato | `name`, `slug`, `url` |
| `player_perspectives` | — | `name`, `slug`, `url` |
| `multiplayer_modes` | — | `campaigncoop`, `dropin`, `game`→`games`, `lancoop`, `offlinecoop`, `offlinecoopmax`, `offlinemax`, `onlinecoop`, `onlinecoopmax`, `onlinemax`, `platform`→`platforms`, `splitscreen`, `splitscreenonline` |
| `game_time_to_beats` | — | `game_id`, `hastily`, `normally`, `completely`, `count` |
| `game_versions` | — | `features`→`game_version_features`[], `game`→`games`, `games`→`games`[], `url` |
| `game_version_features` | — | `category`, `description`, `position`, `title`, `values`→`game_version_feature_values`[] |
| `game_version_feature_values` | — | `game`→`games`, `game_feature`→`game_version_features`, `included_feature`, `note` |
| `game_engines` | — | `companies`→`companies`[], `description`, `logo`→`game_engine_logos`, `name`, `platforms`→`platforms`[], `slug`, `url` |
| `game_engine_logos` | — | `alpha_channel`, `animated`, `height`, `image_id`, `url`, `width` |
| `game_videos` | ✅ usato | `game`→`games`, `name`, `video_id` |

### Immagini

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `covers` | ✅ usato | `alpha_channel`, `animated`, `game`→`games`, `height`, `image_id`, `url`, `width`, `game_localization`→`game_localizations`, `image_type`→`image_types` |
| `screenshots` | ✅ usato | `alpha_channel`, `animated`, `game`→`games`, `height`, `image_id`, `url`, `width` |
| `artworks` | ✅ usato | `alpha_channel`, `animated`, `game`→`games`, `height`, `image_id`, `url`, `width`, ~~`artwork_type`→`artwork_types`~~, `image_type`→`image_types` |
| `artwork_types` | — | `slug`, `name` |
| `image_types` | — | `name` |

### Uscite e regioni

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `release_dates` | — | ~~`category`~~, `date`, `game`→`games`, `human`, `m`, `platform`→`platforms`, ~~`region`~~, `y`, `status`→`release_date_statuses`, `date_format`→`date_formats`, `release_region`→`release_date_regions`, `d` |
| `release_date_regions` | — | `region` |
| `release_date_statuses` | — | `name`, `description` |
| `date_formats` | — | `format` |
| `regions` | — | `name`, `category`, `identifier` |

### Classificazioni per età

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `age_ratings` | — | ~~`category`~~, ~~`content_descriptions`→`age_rating_content_descriptions`[]~~, ~~`rating`~~, `rating_cover_url`, `synopsis`, `organization`→`age_rating_organizations`, `rating_category`→`age_rating_categories`, `rating_content_descriptions`→`age_rating_content_descriptions_v2`[] |
| `age_rating_categories` | — | `rating`, `organization`→`age_rating_organizations` |
| `age_rating_organizations` | — | `name` |
| `age_rating_content_descriptions` | — | ~~`category`~~, `description` |
| `age_rating_content_descriptions_v2` | — | `description`, `organization`→`age_rating_organizations`, `description_type`→AgeRatingContentDescriptionType |

### Lingue

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `languages` | — | `name`, `native_name`, `locale` |
| `language_supports` | — | `game`→`games`, `language`→`languages`, `language_support_type`→`language_support_types` |
| `language_support_types` | — | `name` |

### Aziende

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `companies` | ✅ usato | `change_date`, ~~`change_date_category`~~, `changed_company_id`→`companies`, `country`, `description`, `developed`→`games`[], `logo`→`company_logos`, `name`, `parent`→`companies`, `published`→`games`[], `slug`, `start_date`, ~~`start_date_category`~~, `url`, `websites`→`company_websites`[], `status`→`company_statuses`, `start_date_format`→`date_formats`, `change_date_format`→`date_formats`, `company_size`→`company_sizes`, `company_type_histories`→`company_type_histories`[] |
| `involved_companies` | ✅ usato | `company`→`companies`, `developer`, `game`→`games`, `porting`, `publisher`, `supporting` |
| `company_logos` | — | `alpha_channel`, `animated`, `height`, `image_id`, `url`, `width` |
| `company_websites` | — | ~~`category`~~, `trusted`, `url`, `type`→`website_types` |
| `company_statuses` | — | `name` |
| `company_sizes` | — | `name` |
| `company_types` | — | `name` |
| `company_type_histories` | — | `company`→`companies`, `company_type`→`company_types`, `parent_company`→`companies` |

### Piattaforme

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `platforms` | ✅ usato | `abbreviation`, `alternative_name`, ~~`category`~~, `generation`, `name`, `platform_logo`→`platform_logos`, `platform_family`→`platform_families`, `slug`, `summary`, `url`, `versions`→`platform_versions`[], `websites`→`platform_websites`[], `platform_type`→`platform_types` |
| `platform_families` | — | `name`, `slug` |
| `platform_types` | — | `name` |
| `platform_logos` | — | `alpha_channel`, `animated`, `height`, `image_id`, `url`, `width` |
| `platform_websites` | — | ~~`category`~~, `trusted`, `url`, `type`→`website_types` |
| `platform_versions` | — | `companies`→`platform_version_companies`[], `connectivity`, `cpu`, `graphics`, `main_manufacturer`→`platform_version_companies`, `media`, `memory`, `name`, `os`, `output`, `platform_logo`→`platform_logos`, `platform_version_release_dates`→`platform_version_release_dates`[], `resolutions`, `slug`, `sound`, `storage`, `summary`, `url` |
| `platform_version_companies` | — | `comment`, `company`→`companies`, `developer`, `manufacturer` |
| `platform_version_release_dates` | — | ~~`category`~~, `date`, `human`, `m`, `platform_version`→`platform_versions`, ~~`region`~~, `y`, `date_format`→`date_formats`, `release_region`→`release_date_regions` |

### Saghe e franchise

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `collections` | — | `games`→`games`[], `name`, `slug`, `url`, `type`→`collection_types`, `as_parent_relations`→`collection_relations`[], `as_child_relations`→`collection_relations`[] |
| `collection_types` | — | `name`, `description` |
| `collection_relations` | — | `child_collection`→`collections`, `parent_collection`→`collections`, `type`→`collection_relation_types` |
| `collection_relation_types` | — | `name`, `description`, `allowed_child_type`→`collection_types`, `allowed_parent_type`→`collection_types` |
| `collection_memberships` | — | `game`→`games`, `collection`→`collections`, `type`→`collection_membership_types` |
| `collection_membership_types` | — | `name`, `description`, `allowed_collection_type`→`collection_types` |
| `franchises` | — | `games`→`games`[], `name`, `slug`, `url` |

### Personaggi

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `characters` | — | `akas`[], `country_name`, `description`, `games`→`games`[], ~~`gender`~~, `mug_shot`→`character_mug_shots`, `name`, `slug`, ~~`species`~~, `url`, `character_gender`→`character_genders`, `character_species`→`character_species` |
| `character_genders` | — | `name` |
| `character_species` | — | `name` |
| `character_mug_shots` | — | `alpha_channel`, `animated`, `height`, `image_id`, `url`, `width` |

### Eventi

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `events` | — | `name`, `description`, `slug`, `event_logo`→`event_logos`, `start_time`, `time_zone`, `end_time`, `live_stream_url`, `games`→`games`[], `videos`→`game_videos`[], `event_networks`→`event_networks`[] |
| `event_logos` | — | `event`→`events`, `alpha_channel`, `animated`, `height`, `image_id`, `url`, `width` |
| `event_networks` | — | `event`→`events`, `url`, `network_type`→`network_types` |
| `network_types` | — | `name`, `event_networks`→`event_networks`[] |

### Negozi e link esterni

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `external_games` | — | ~~`category`~~, `game`→`games`, `name`, `uid`, `url`, `year`, ~~`media`~~, `platform`→`platforms`, `countries`[], `external_game_source`→`external_game_sources`, `game_release_format`→`game_release_formats` |
| `external_game_sources` | — | `name` |
| `websites` | ✅ usato | ~~`category`~~, `game`→`games`, `trusted`, `url`, `type`→`website_types` |
| `website_types` | — | `type` |

### Popolarità

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `popularity_types` | — | ~~`popularity_source`~~, `name`, `external_popularity_source`→`external_game_sources` |
| `popularity_primitives` | ✅ usato | `game_id`, `popularity_type`→`popularity_types`, ~~`popularity_source`~~, `value`, `calculated_at`, `external_popularity_source`→`external_game_sources` |

### Ricerca e servizio

| Endpoint | Nel progetto | Campi (esclusi `id`, `checksum`, `created_at`, `updated_at`) |
|---|---|---|
| `search` | — | `alternative_name`, `character`→`characters`, `collection`→`collections`, `company`→`companies`, `description`, `game`→`games`, `name`, `platform`→`platforms`, `published_at`, `test_dummy`→TestDummy, `theme`→`themes` |
| `entity_types` | — | `name`, `description` |
| `reports` | — | `source_item_id`, `target_item_id`, `report_type`→`report_types`, `entity_type`→`entity_types` |
| `report_types` | — | `name` |

### Tipi presenti nello schema senza endpoint confermato

Questi tipi esistono in `igdbapi.proto`, ma nessuno dei due client analizzati li chiama: il nome
dell'endpoint è dedotto dalla convenzione (plurale in snake_case) e va verificato.

| Tipo | Endpoint presunto | Campi |
|---|---|---|
| `GameContentSafetyRating` | `game_content_safety_ratings`† | `game`→`games`, `content_safety_rating_dimension`, `content_safety_rating` |
| `ContentSafetyRating` | `content_safety_ratings`† | `name` |
| `ContentSafetyRatingDimension` | `content_safety_rating_dimensions`† | `content_safety_rating`, `value`, `description` |
| `AgeRatingContentDescriptionType` | `age_rating_content_description_types`† | `slug`, `name` |
| `Logo` | `logos`† | `game`→`games`, `image_id`, `url`, `width`, `height`, `alpha_channel`, `animated`, `image_type`→`image_types` |

`artwork_types` e `image_types` sono confermati da IGDB.NET, ma solo nel codice sorgente aggiornato
(settembre 2026), non ancora nella versione 6.1.0 del pacchetto che usiamo: con 6.1.0 si chiamano passando
il nome come testo.

---

## 6. Popolarità (PopScore)

IGDB descrive i "popularity primitives" come i più piccoli elementi di tendenza, da combinare e pesare per
costruire un proprio punteggio. I valori vengono ricalcolati ogni 24 ore.

| Id | Nome | Fonte | Stato |
|---|---|---|---|
| 1 | Visits (visite alla pagina) | IGDB | confermato · ✅ usato |
| 2 | Want to Play | IGDB | confermato |
| 3 | Playing | IGDB | confermato |
| 4 | Played | IGDB | confermato |
| 5 | 24hr Peak Players | Steam | id da verificare |
| 6 | Positive Reviews | Steam | nome confermato, id da verificare |
| 7 | Negative Reviews | Steam | nome confermato, id da verificare |
| 8 | Total Reviews | Steam | nome confermato, id da verificare |
| ? | Global Top Sellers | Steam | nome confermato, id da verificare |
| ? | Most Wishlisted Upcoming | Steam | nome confermato, id da verificare |
| 34 | Ore guardate su Twitch nelle 24 ore | Twitch | segnalato da un progetto terzo, da verificare |

Per avere l'elenco reale, con la fonte di ciascun tipo:

```
POST https://api.igdb.com/v4/popularity_types
fields id, name, external_popularity_source.name; sort id asc; limit 500;
```

Il campo `popularity_source` è deprecato: la fonte si legge da `external_popularity_source`
(→ `external_game_sources`).

---

## 7. Funzioni speciali dell'API

| Funzione | Come si usa | A cosa ci serve |
|---|---|---|
| **Conteggio** | `POST /v4/{endpoint}/count` con le sole condizioni `where` → `{"count": N}` | Contatori senza scaricare dati. In alternativa leggiamo già l'header `X-Count` (`backend/src/MidnightCommit.Api/Infrastructure/Igdb/IgdbGateway.cs~36`) |
| **Multiquery** | `POST /v4/multiquery` con più blocchi `query <endpoint> "<nome>" { … };` → un array di risultati con nome | La home fa oggi 5 chiamate: con una multiquery diventano 2 (le liste semplici insieme, poi i giochi popolari). Numero massimo di blocchi per richiesta: da verificare |
| **Ricerca** | `POST /v4/search` con `search "testo"; fields name, game.name, company.name, …;` | Ricerca unica su giochi, personaggi, aziende, piattaforme, temi e saghe |
| **Webhook** | Registrazione: `POST /v4/{endpoint}/webhooks/` con `url`, `secret`, `method` (`create` · `update` · `delete`). Gestione: `GET /v4/webhooks/`, `GET` e `DELETE /v4/webhooks/{id}` | IGDB avvisa il nostro backend quando un gioco cambia: la cache si aggiorna subito. Serve un indirizzo pubblico; il segreto permette di verificare che la chiamata venga da IGDB |
| **Protobuf** | Stessi endpoint con suffisso `.pb` (`/v4/games.pb`); schema in `igdbapi.proto` | Risposte più compatte. IGDB.NET usa JSON: conviene solo con grandi volumi |
| **Data dump** | `GET /v4/dumps` e `GET /v4/dumps/{endpoint}` | Copia completa di un endpoint. Probabilmente riservato ai partner IGDB (da verificare) |
| **Immagini** | `https://images.igdb.com/igdb/image/upload/t_<formato>/<image_id>.jpg`, con `_2x` per gli schermi ad alta densità | Formati: `cover_small`, `cover_big`, `screenshot_med`, `screenshot_big`, `screenshot_huge`, `logo_med`, `thumb`, `micro`, `720p`, `1080p` (`backend/src/MidnightCommit.Api/Infrastructure/Igdb/IgdbImages.cs~12`) |

---

## 8. Query APIcalypse pronte

Ogni query va inviata con `POST https://api.igdb.com/v4/<endpoint>`. Gli id di esempio sono illustrativi.
Nel nostro codice si costruiscono con `IgdbQuery` (`backend/src/MidnightCommit.Api/Infrastructure/Igdb/IgdbQuery.cs~15`).

**Tempo per finire un gioco**
```
game_time_to_beats
fields hastily, normally, completely, count; where game_id = 1942;
```
I valori sono in secondi: `normally / 3600` = ore.

**Uscite della prossima settimana (calendario)**
```
release_dates
fields date, human, game.name, game.cover.image_id, platform.abbreviation, release_region.region, status.name;
where date >= 1794182400 & date < 1794787200; sort date asc; limit 500;
```

**Scheda arricchita in una sola chiamata**
```
games
fields name, game_status.status, game_type.type, hypes,
       release_dates.human, release_dates.platform.name, release_dates.status.name,
       age_ratings.organization.name, age_ratings.rating_category.rating,
       language_supports.language.name, language_supports.language_support_type.name,
       multiplayer_modes.*, player_perspectives.name, keywords.name,
       game_engines.name, collections.name, franchises.name,
       dlcs.name, expansions.name, remakes.name, remasters.name, parent_game.name,
       external_games.uid, external_games.url, external_games.external_game_source.name;
where id = 87622;
```

**Più attesi con data**
```
games
fields name, hypes, first_release_date, cover.image_id;
where hypes > 0 & first_release_date > 1794096000 & game_type = (0,4,8,9,10) & version_parent = null;
sort hypes desc; limit 20;
```

**Popolarità di un gioco in tutte le fonti**
```
popularity_primitives
fields popularity_type.name, external_popularity_source.name, value, calculated_at;
where game_id = 87622; limit 50;
```

**Eventi in arrivo**
```
events
fields name, start_time, end_time, time_zone, live_stream_url, event_logo.image_id, games.name;
where start_time > 1794096000; sort start_time asc; limit 20;
```

**Pagina di uno studio**
```
companies
fields name, description, country, logo.image_id, company_size.name, developed.name, published.name, websites.url;
where id = 1234;
```

**Multiquery: due liste in una richiesta**
```
multiquery
query games "Più votati" {
  fields name, cover.image_id, total_rating;
  where total_rating_count >= 200 & cover != null; sort total_rating desc; limit 12;
};
query games/count "Giochi RPG" {
  where genres = (12);
};
```

---

## 9. Metriche calcolabili incrociando i dati

Nessuna di queste esiste già in IGDB: si calcolano dai dati dell'API. Le metriche marcate **storico**
richiedono di salvare istantanee giornaliere in un database nostro.

| # | Metrica | Formula o regola | Dati |
|---|---|---|---|
| 1 | Popolarità combinata (PopScore nostro) | Σ pesoᵢ × valoreᵢ normalizzato in [0, 1] per tipo; pesi configurabili | `popularity_primitives` |
| 2 | Slancio (in crescita) — **storico** | (valore oggi − valore 7 giorni fa) ÷ valore 7 giorni fa | `popularity_primitives.calculated_at` |
| 3 | Indice di attesa | (hypes + Want to Play + desiderati Steam) ÷ giorni all'uscita | `hypes`, tipi 2 e "Most Wishlisted", `first_release_date` |
| 4 | Voto affidabile (media bayesiana) | (C·m + R·v) ÷ (C + v): R voto, v numero di voti, m media del catalogo, C soglia di fiducia | `total_rating`, `total_rating_count` |
| 5 | Divario critica-pubblico | `aggregated_rating − rating`, solo con abbastanza voti su entrambi | `aggregated_rating(_count)`, `rating(_count)` |
| 6 | Gradimento Steam | positive ÷ (positive + negative) | tipi Steam Positive e Negative Reviews (da verificare il valore per gioco) |
| 7 | Qualità per ora di gioco | voto ÷ ore "normally" | `game_time_to_beats`, `total_rating` |
| 8 | Affidabilità della durata | nascondere la stima sotto una soglia di contributi | `game_time_to_beats.count` |
| 9 | Età minima più severa | massimo fra le classificazioni delle diverse organizzazioni | `age_ratings` |
| 10 | Localizzazione italiana | completa (audio + sottotitoli + interfaccia), parziale o assente | `language_supports` |
| 11 | Esclusività | numero di famiglie di piattaforme; 1 = esclusiva | `platforms.platform_family` |
| 12 | Trova-giochi co-op | per esempio "co-op locale per 4 su Switch" | `multiplayer_modes` |
| 13 | Similarità calcolata | indice di Jaccard su generi, temi, parole chiave e prospettive | `genres`, `themes`, `keywords`, `player_perspectives` |
| 14 | Pagella degli studi | voto medio, numero di giochi, andamento per anno | `companies.developed`/`published`, `involved_companies` |
| 15 | Statistiche dei motori | giochi e voto medio per motore | `game_engines` |
| 16 | Classifica dei capitoli di una saga | ordinati per data e per voto | `collections`, `franchises` |
| 17 | Slittamenti delle uscite — **storico** | numero di cambi di data per gioco | `release_dates.updated_at`, webhook `update` |
| 18 | Effetto di un evento — **storico** | attesa dei giochi annunciati prima e dopo l'evento | `events.games` + istantanee di popolarità |
| 19 | Completezza della scheda | percentuale di campi compilati: nasconde le schede vuote e i titoli spazzatura | tutti i campi di `games` |
| 20 | Durata media per genere e per anno | media di "normally" raggruppata | `game_time_to_beats`, `genres`, `first_release_date` |

---

## 10. Cosa non è disponibile via API

| Elemento del sito | Motivo |
|---|---|
| Testo delle recensioni (utenti e critica), "Recently Reviewed" | Gli endpoint `reviews`, `pulses` e `feeds` appartengono alla vecchia API v3; nella v4 restano solo i voti aggregati |
| Distribuzione dei voti, andamento nel tempo | L'API dà solo media e numero di voti |
| Demo giocabili nel browser, IGDB TV | Servizi del sito, senza endpoint |
| Liste, tempi e cronologia dei singoli utenti | Dati personali; l'API dà solo totali (popolarità tipi 2-4, `game_time_to_beats.count`) |
| Convalida e completezza dei dati ("Pending validation", "Data completion") | Processo editoriale del sito |
| Prezzi e offerte | IGDB non li gestisce: servirebbe un'altra fonte, collegabile tramite `external_games.uid` (per esempio l'id Steam) |

---

## 11. Regole, limiti e deprecazioni

**Limiti**

- 4 richieste al secondo per Client ID, al massimo 8 richieste aperte contemporaneamente; oltre si riceve `429`.
  Nel progetto: limitatore di IGDB.NET + nuovi tentativi in `backend/src/MidnightCommit.Api/Infrastructure/Igdb/IgdbGateway.cs~63`.
- `limit` massimo 500 risultati per query (`backend/src/MidnightCommit.Api/Infrastructure/Igdb/IgdbQuery.cs~15`).
- Il browser non può chiamare IGDB (CORS): tutte le chiamate passano dal backend.

**Campi deprecati e sostituti**

| Deprecato | Usare invece |
|---|---|
| `games.category` (enum) | `games.game_type` → `game_types` |
| `games.status` (enum) | `games.game_status` → `game_statuses` |
| `games.collection` | `games.collections` |
| `games.follows` | — (nessun sostituto; per l'interesse usare `hypes` o la popolarità) |
| `age_ratings.category`, `age_ratings.rating` (enum) | `organization` → `age_rating_organizations`, `rating_category` → `age_rating_categories` |
| `age_ratings.content_descriptions` | `rating_content_descriptions` → `age_rating_content_descriptions_v2` |
| `release_dates.category` | `date_format` → `date_formats` |
| `release_dates.region` (enum) | `release_region` → `release_date_regions` |
| `external_games.category`, `external_games.media` | `external_game_source` → `external_game_sources`, `game_release_format` → `game_release_formats` |
| `platforms.category` | `platform_type` → `platform_types` |
| `websites.category`, `company_websites.category` | `type` → `website_types` |
| `companies.start_date_category`, `companies.change_date_category` | `start_date_format`, `change_date_format` → `date_formats` |
| `popularity_types.popularity_source`, `popularity_primitives.popularity_source` | `external_popularity_source` → `external_game_sources` |

L'elenco è ricavato dallo schema: nella sezione 5 tutti i campi deprecati compaiono barrati.

---

*Documento generato l'8 novembre 2026. Numeri di riga del nostro codice calcolati da `docs/tools/build_docs.py`.*
