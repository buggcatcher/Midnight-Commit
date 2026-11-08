# Architettura e concetti di progettazione

Questo documento spiega le scelte di MidnightCommit collegandole ai concetti di ingegneria del software
che illustrano. Ogni sezione indica i file in cui il concetto è applicato.

---

## 1. Architettura client-server

**Definizione.** Il *client* (l'app Angular nel browser) presenta i dati e raccoglie le azioni
dell'utente; il *server* (ASP.NET Core) possiede la logica, i dati e i segreti. Comunicano solo
tramite un contratto esplicito: richieste HTTP e risposte JSON.

**Perché il browser non chiama IGDB direttamente:**

1. **Segreti.** Il Client Secret Twitch consente di ottenere token a nome dell'applicazione. Se
   fosse nel codice JavaScript, chiunque potrebbe leggerlo dagli strumenti di sviluppo del browser.
2. **CORS.** IGDB non accetta richieste dai browser.
3. **Rate limit.** Il limite è di 4 richieste/secondo **per Client ID**, cioè condiviso fra tutti
   gli utenti. Solo un punto centrale (il server) può distribuirlo e usare una cache.
4. **Disaccoppiamento.** Il frontend dipende dal *nostro* contratto, non da quello di IGDB: se
   domani cambiassimo fornitore di dati, il frontend non cambierebbe.

Questo è lo stesso principio "server-authoritative" del vecchio esempio della somma: ciò che non
deve essere manipolabile o visibile dal client vive sul server.

---

## 2. Organizzazione del backend

Il backend è organizzato **per funzionalità** (`Features/Games`) più una cartella
**infrastruttura** (`Infrastructure/Igdb`). Le dipendenze vanno in una sola direzione:

```
Endpoint HTTP  →  Servizio applicativo  →  Gateway (interfaccia)  ←  IgdbGateway (IGDB.NET)
GamesEndpoints    GameCatalogService       IIgdbGateway                Infrastructure/Igdb
```

| Concetto | Dove | Cosa insegna |
|---|---|---|
| **Separazione delle responsabilità** | `GamesEndpoints` gestisce solo HTTP (parametri, codici di stato); `GameCatalogService` solo i casi d'uso; `GameMapper` solo la conversione dei dati | Ogni classe ha un solo motivo per cambiare |
| **Dependency Injection** | `Program.cs`, `IgdbServiceCollectionExtensions` | Le classi ricevono le dipendenze dal costruttore invece di crearle: si possono sostituire (es. nei test) |
| **Pattern Gateway / Adapter** | `IIgdbGateway`, `IgdbGateway` | La libreria esterna è isolata dietro un'interfaccia nostra. `IGDBClient` è una classe `sealed` e non sarebbe sostituibile nei test |
| **DTO** | `GameDtos.cs` | Il contratto JSON è separato dai modelli di IGDB: esponiamo solo ciò che serve, già pronto (URL https, date senza orario, voti interi) |
| **Options pattern + fail fast** | `IgdbOptions` con `[Required]` e `ValidateOnStart()` | Configurazione tipizzata; se le chiavi mancano l'app non parte, invece di fallire alla prima richiesta |
| **Configurazione a strati** | `DotEnv.cs`, `Program.cs` | `appsettings.json` → `appsettings.{Ambiente}.json` → variabili d'ambiente → riga di comando: vince l'ultima. Il `.env` viene copiato nelle variabili d'ambiente prima che il builder le legga, senza sovrascrivere quelle già presenti |
| **Dipendenze esplicite** | `MidnightCommit.Api.csproj` | Se il codice usa i tipi di un pacchetto (RestEase, Polly), il pacchetto va dichiarato anche se arriva come dipendenza di un altro |
| **Ciclo di vita dei servizi** | `IGDBClient` registrato come *singleton* | Un'unica istanza condivide token OAuth e limitatore di frequenza; più istanze supererebbero il limite |
| **TimeProvider** | `GameCatalogService` | "Adesso" è una dipendenza: i test usano un orologio fisso e sono deterministici |

### Gestione degli errori

- Gli errori tecnici di IGDB (rete, timeout, 5xx, 429 persistente, credenziali Twitch rifiutate)
  diventano `IgdbUnavailableException` nel gateway, e il gestore globale
  (`Common/IgdbExceptionHandler`) li traduce in **503** con header `Retry-After`. Il client non
  riceve mai stack trace, query o credenziali; in Development riceve una descrizione utile alla
  diagnosi (es. "controllare Igdb__ClientId"), in Production un messaggio generico.
- I parametri non validi producono **400** con l'elenco degli errori per campo
  (`CatalogQuery.TryCreate`).
- Tutti gli errori usano il formato standard **Problem Details** (RFC 9457).

---

## 3. API REST

**REST** (REpresentational State Transfer) è uno stile architetturale in cui il server espone
**risorse** identificate da URL e il client le manipola con i **metodi HTTP** standard.

| Principio | Applicazione in MidnightCommit |
|---|---|
| Risorse come sostantivi al plurale | `/games`, `/games/{id}`, `/genres`, `/platforms` |
| Il metodo HTTP esprime l'azione | Solo `GET`: il catalogo è in sola lettura. `GET` è sicuro e idempotente, quindi cache-abile |
| Filtri, ordinamento e paginazione nella query string | `/games?genre=12&sort=rating&page=2&pageSize=24` |
| Codici di stato significativi | `200`, `400`, `404`, `429`, `503` |
| Stateless | Ogni richiesta contiene tutto il necessario; il server non ricorda sessioni |
| Versionamento dell'API | Prefisso `/api/v1`: un cambio incompatibile del contratto diventerà `/api/v2` senza rompere i client esistenti |
| Contratto documentato | Documento OpenAPI generato da `AddOpenApi()` su `/openapi/v1.json` |

### Paginazione

Il catalogo risponde con `{ items, page, pageSize, totalCount, totalPages }`. Il totale arriva
dall'header `X-Count` che IGDB restituisce insieme ai risultati, quindi non serve una seconda
richiesta di conteggio (`IgdbGateway.QueryWithCountAsync`).

### Rate limiting a due livelli

1. **Uscita verso IGDB**: la policy Polly di IGDB.NET (≈4 richieste/s, massimo 6 concorrenti, coda
   di 32). In più il gateway ritenta con attesa crescente (1 s, 2 s) se IGDB risponde 429.
2. **Ingresso dai nostri client**: middleware `AddRateLimiter` di ASP.NET Core, 120 richieste al
   minuto per indirizzo IP. Così un solo utente non può consumare la quota condivisa.

---

## 4. Integrazione con IGDB

### Autenticazione (OAuth2 Client Credentials)

1. `POST https://id.twitch.tv/oauth2/token?client_id=…&client_secret=…&grant_type=client_credentials`
2. La risposta contiene `access_token` ed `expires_in` (secondi).
3. Ogni richiesta a `https://api.igdb.com/v4/{endpoint}` porta gli header
   `Client-ID: …` e `Authorization: Bearer …`.

IGDB.NET esegue tutti e tre i passi: tiene il token in memoria e, se riceve un 401, ne chiede uno
nuovo e ripete la richiesta. Per rendere il token persistente fra riavvii si può implementare
`ITokenStore` (es. su database).

### APIcalypse e query builder

IGDB usa richieste `POST` con il corpo scritto in APIcalypse:

```
fields id,name,cover.image_id; where genres = (12) & total_rating_count >= 20;
sort total_rating desc; limit 24; offset 48;
```

`IgdbQuery` costruisce queste stringhe. È anche una **difesa contro la query injection**: il
termine di ricerca dell'utente passa sempre da `IgdbQuery.Quote`, che esegue l'escape di `"` e
`\` e rimuove i caratteri di controllo. Senza questa protezione, una ricerca come
`x"; fields *;` potrebbe alterare la query (è lo stesso problema della SQL injection).

Altre regole applicate:

- si richiedono **solo i campi necessari** (`GameFields`), con l'*espansione* `cover.image_id`
  per ottenere i dati collegati in una sola richiesta;
- `search` non è combinabile con `sort`: con una ricerca i risultati sono ordinati per rilevanza;
- il filtro `GameFields.MainGamesOnly` esclude DLC, bundle, mod ed edizioni alternative;
- "Popolari" usa l'endpoint `popularity_primitives` (due richieste: prima gli id ordinati per
  popolarità, poi i dati dei giochi, riordinati in memoria).

---

## 5. Gestione dei dati

- **Fonte dei dati**: IGDB è la fonte esterna e autorevole del catalogo; MidnightCommit non ne mantiene
  una copia permanente.
- **Cache** (`IMemoryCache` in `GameCatalogService`) con durate diverse in base a quanto cambiano
  i dati: catalogo 5 min, liste della home 15 min, scheda 1 h, generi/piattaforme 24 h. Con un
  limite di 4 richieste/s, la cache permette di servire molti utenti con poche chiamate a IGDB.
- **Validazione ai confini**: i dati in ingresso (query string) sono validati in `CatalogQuery`;
  quelli provenienti da IGDB sono "sanificati" nel mapper (URL solo http/https, id YouTube
  verificati con regex prima di finire in un iframe).
- **Passo successivo naturale**: i dati *dell'utente* (account, libreria, wishlist, recensioni)
  richiederanno un database proprio (es. PostgreSQL o SQL Server con Entity Framework Core),
  in cui i giochi sono referenziati tramite l'id IGDB.

---

## 6. Frontend Angular

| Concetto | Dove |
|---|---|
| **Componenti standalone** (senza NgModule) | tutti i componenti |
| **Signals** per lo stato reattivo: `signal`, `computed`, `input()` | `CatalogPage`, `GameCard`, `Pagination` |
| **`rxResource`**: stato asincrono (caricamento / errore / valore) come signal; la richiesta riparte da sola quando cambiano i parametri | `HomePage`, `CatalogPage`, `GameDetailPage` |
| **Routing con lazy loading**: il codice di ogni pagina si scarica solo quando serve | `app.routes.ts` |
| **L'URL come stato**: filtri e pagina vivono nella query string, letti come `input()` grazie a `withComponentInputBinding()` | `CatalogPage` |
| **Smart vs presentational**: le pagine caricano i dati, i componenti `shared/ui` li mostrano soltanto (input → output) | `features/*` vs `shared/ui/*` |
| **Contratto tipizzato**: le interfacce TypeScript specchiano i DTO C# | `core/models/game.models.ts` |
| **Sicurezza**: Angular blocca gli URL dinamici negli iframe; lo sblocco (`bypassSecurityTrustResourceUrl`) avviene solo per id YouTube validati | `GameDetailPage.trailerUrl` |
| **Proxy di sviluppo**: `/api` è inoltrato a `localhost:5000`, quindi frontend e API sono sulla stessa origine e il CORS non serve | `proxy.conf.json` |

### Interfacce responsive

- **Mobile-first**: gli stili base sono per schermi piccoli; le media query `min-width`
  aggiungono layout più ricchi (header su una riga, griglia filtri, sidebar della scheda).
- **CSS Grid fluida**: `repeat(auto-fill, minmax(150px, 1fr))` adatta il numero di colonne alla
  larghezza senza breakpoint espliciti.
- **Scaffali**: su mobile scorrono in orizzontale con `scroll-snap`, da 1000 px diventano griglia.
- **Unità fluide**: `clamp()` per titoli e margini, `aspect-ratio` per copertine e video (niente
  salti di layout durante il caricamento delle immagini).
- **Design token**: colori, raggi e spaziature come CSS custom properties in `styles.css`.
- **Accessibilità**: link "salta al contenuto", focus visibile, `aria-current` nella
  paginazione, testi alternativi, `prefers-reduced-motion`.
- **Prestazioni**: immagini con `loading="lazy"`, `preconnect` verso `images.igdb.com`, bundle
  iniziale ≈ 80 kB compressi.

---

## 7. Versionamento del codice (Git)

**Cosa versionare**: il codice sorgente, i file di progetto (`.csproj`, `package.json`,
`package-lock.json`), la configurazione *non sensibile* e la documentazione.
**Cosa non versionare**: output di build (`bin/`, `obj/`, `dist/`), dipendenze (`node_modules/`)
e **segreti** (vedi `.gitignore`). Le chiavi IGDB stanno in `backend/.env`, escluso da Git; nel
repository c'è solo il modello `backend/.env.template`, con i valori vuoti.

**Flusso consigliato (GitHub Flow):**

1. `main` contiene sempre codice funzionante;
2. per ogni modifica si apre un branch (`feat/wishlist`, `fix/paginazione`);
3. commit piccoli e descrittivi, ad esempio con la convenzione *Conventional Commits*:
   `feat(catalog): filtro per piattaforma`, `fix(api): escape del termine di ricerca`,
   `docs: architettura`, `test: mapper IGDB`;
4. Pull Request con revisione e test automatici prima del merge;
5. tag di rilascio con versionamento semantico (`v1.0.0`, `v1.1.0`, `v2.0.0`).

**Versionamento semantico (MAJOR.MINOR.PATCH)**: MAJOR per cambi incompatibili (es. il passaggio
a `/api/v2`), MINOR per nuove funzionalità compatibili, PATCH per correzioni. La stessa logica
spiega il versionamento delle dipendenze: `IGDB 6.1.0` nel `.csproj`, `^21.2.0` in
`package.json` (accetta aggiornamenti minor/patch, non la major 22).

**Se un segreto finisce in un commit**: va considerato compromesso e **revocato/rigenerato**
presso il fornitore. Cancellarlo con un nuovo commit non basta, perché resta nella cronologia.

---

## 8. Test

| Livello | Cosa si verifica | File |
|---|---|---|
| Unità (backend) | Costruzione ed escape delle query APIcalypse | `IgdbQueryTests` |
| Unità (backend) | Validazione e normalizzazione dei parametri | `CatalogQueryTests` |
| Unità (backend) | Conversione IGDB → DTO, filtri di sicurezza su URL e video | `GameMapperTests` |
| Unità (backend) | Casi d'uso del catalogo con un gateway finto (query generate, riordino dei popolari, cache) | `GameCatalogServiceTests` |
| Unità (frontend) | Parametri HTTP inviati dal client API | `games-api.service.spec.ts` |
| Componenti (frontend) | Comportamento della paginazione | `pagination.spec.ts` |

Grazie al gateway, i test del backend non chiamano mai IGDB: sono veloci, deterministici e non
consumano la quota.
