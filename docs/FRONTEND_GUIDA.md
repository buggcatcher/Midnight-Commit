# Guida al frontend di MidnightCommit

Questa guida descrive il frontend Angular e collega ogni responsabilità al file in cui
va modificata. Il progetto usa componenti standalone, signal Angular e caricamento lazy
delle pagine.

## 1. Mappa rapida del progetto

```text
src/
├── main.ts                         Avvio dell'applicazione
├── styles.css                      Tema e componenti CSS globali
└── app/
    ├── app.ts                      Layout radice
    ├── app.config.ts               Provider Angular, router e HTTP
    ├── app.routes.ts               URL e pagine
    ├── core/
    │   ├── api/                    Chiamate al backend e gestione errori
    │   └── models/                 Contratti TypeScript dei dati
    ├── features/                   Pagine complete dell'applicazione
    │   ├── home/
    │   ├── catalog/
    │   ├── game-detail/
    │   └── not-found.page.ts
    ├── layout/                     Header e footer comuni
    └── shared/ui/                  Componenti riutilizzabili
```

Il frontend non chiama IGDB direttamente. Chiama il backend tramite `/api/v1`; in
sviluppo [proxy.conf.json](./proxy.conf.json) inoltra `/api` a
`http://localhost:5000`.

## 2. Avvio dell'applicazione

| Codice | Responsabilità | Cosa cambia se lo modifichi |
|---|---|---|
| [main.ts](./src/main.ts) | Esegue `bootstrapApplication(App, appConfig)`. | Cambia il punto di ingresso o il comportamento in caso di errore durante il bootstrap. |
| [app.config.ts](./src/app/app.config.ts) | Registra locale italiana, HTTP con `fetch`, router, binding degli input di rotta e ripristino dello scroll. | Modifica provider globali, localizzazione, opzioni del router o configurazione HTTP. |
| [app.ts](./src/app/app.ts) | Monta skip link, header, contenuto dinamico (`router-outlet`) e footer. | Cambia il layout presente in tutte le pagine. |
| [index.html](./src/index.html) | Documento HTML iniziale e host dell'app Angular. | Cambia metadati globali, titolo iniziale, font esterni o elementi caricati prima di Angular. |

`withComponentInputBinding()` è importante: permette alle pagine di ricevere i
parametri dell'URL direttamente con `input()`. Per esempio `?search=zelda` arriva in
`CatalogPage.search`, mentre `/games/42` arriva in `GameDetailPage.id`.

## 3. Routing e pagine

I percorsi sono definiti in [app.routes.ts](./src/app/app.routes.ts):

| URL | Pagina | Funzione |
|---|---|---|
| `/` | [home.page.ts](./src/app/features/home/home.page.ts) | Hero e scaffali: popolari, in arrivo, nuove uscite e più votati. |
| `/games` | [catalog.page.ts](./src/app/features/catalog/catalog.page.ts) | Ricerca, filtri, ordinamento e paginazione. |
| `/games/:id` | [game-detail.page.ts](./src/app/features/game-detail/game-detail.page.ts) | Dettaglio, trailer, screenshot e giochi simili. |
| qualunque altro percorso | [not-found.page.ts](./src/app/features/not-found.page.ts) | Pagina 404. |

Le pagine sono caricate con `loadComponent()`: il loro codice viene scaricato solo
quando serve. Per aggiungere una nuova pagina:

1. crea il componente in `src/app/features`;
2. aggiungi una rotta in `app.routes.ts`;
3. importa nel componente solo le dipendenze usate dal suo template;
4. aggiungi gli stili in un file `.css` associato, se non sono globali.

Per cambiare il titolo della pagina modifica la proprietà `title` della rotta.
Il dettaglio aggiorna inoltre il titolo dinamicamente con `Title` quando riceve il gioco.

## 4. Dati, API e gestione degli errori

### Modello dei dati

[game.models.ts](./src/app/core/models/game.models.ts) contiene i contratti TypeScript
restituiti dal backend:

- `GameSummary`: dati brevi usati nelle card e negli scaffali;
- `GameDetail`: dati completi della pagina dettaglio;
- `PagedResult<T>`: risultati paginati;
- `CatalogQuery`: parametri di ricerca;
- `CatalogSort` e `GameListKind`: valori ammessi per ordinamento e liste.

Se il backend cambia un DTO, questo è il primo file da aggiornare. Un tipo non cambia
il JSON ricevuto a runtime: serve a mantenere coerenza e controllo durante la
compilazione.

### Client HTTP

[games-api.service.ts](./src/app/core/api/games-api.service.ts) centralizza le richieste:

| Metodo | Endpoint | Usato da |
|---|---|---|
| `search(query)` | `GET /api/v1/games` | Catalogo |
| `list(kind, limit)` | `GET /api/v1/games/lists/:kind` | Home |
| `getById(id)` | `GET /api/v1/games/:id` | Dettaglio |
| `genres()` | `GET /api/v1/genres` | Filtro genere |
| `platforms()` | `GET /api/v1/platforms` | Filtro piattaforma |

La funzione privata `toParams()` elimina valori `null`, `undefined` e stringhe vuote.
Se si aggiunge un parametro al catalogo, aggiungerlo a `CatalogQuery` è sufficiente
perché venga trasformato in query string dal client.

### Stato asincrono

Le pagine usano `rxResource()` per esporre stato di caricamento, valore ed errore come
signal:

```ts
protected readonly results = rxResource({
  params: () => this.query(),
  stream: ({ params }) => this.api.search(params),
});
```

Gli helper in [api-error.ts](./src/app/core/api/api-error.ts) uniformano il comportamento:

- `errorOf(resource)` produce un messaggio leggibile;
- `valueOr(resource, fallback)` evita di leggere un valore quando la richiesta è in errore.

Se il backend introduce nuovi codici HTTP con messaggi speciali, aggiungere la regola
in `describeApiError()`. Non bisogna nascondere l'errore restituendo un risultato
valido fittizio.

## 5. Home page

La logica è in [home.page.ts](./src/app/features/home/home.page.ts), il markup in
[home.page.html](./src/app/features/home/home.page.html), lo stile in
[home.page.css](./src/app/features/home/home.page.css).

Le quattro `rxResource` partono in parallelo. La lista dei popolari contiene 13 elementi:
il primo diventa `featured`, gli altri 12 vengono passati a `popularRest`.
Per cambiare il gioco in evidenza o il numero di card modificare questa logica, non il
template.

Per cambiare una sezione:

1. modifica il titolo e gli input di `app-game-shelf` in `home.page.html`;
2. modifica il tipo di lista o il limite nella resource corrispondente in `home.page.ts`;
3. per cambiare layout hero intervieni in `home.page.css`.

## 6. Catalogo, filtri e URL

Il catalogo è diviso in:

- [catalog.page.ts](./src/app/features/catalog/catalog.page.ts): stato, query string e
  navigazione;
- [catalog.page.html](./src/app/features/catalog/catalog.page.html): form e stati
  visuali;
- [catalog.page.css](./src/app/features/catalog/catalog.page.css): disposizione dei
  filtri e griglia.

L'URL è la fonte di verità. Esempio:

```text
/games?search=zelda&genre=12&platform=6&sort=rating&page=2
```

Il percorso viene tradotto da `query` in:

```ts
{
  search: 'zelda',
  genre: 12,
  platform: 6,
  sort: 'rating',
  page: 2,
  pageSize: 24
}
```

Associazioni utili:

| Se vuoi... | Modifica... |
|---|---|
| Cambiare il numero di risultati | `PAGE_SIZE` in `catalog.page.ts`. |
| Aggiungere un ordinamento | `CatalogSort` e `CATALOG_SORTS` in `game.models.ts`, poi il backend se non lo supporta. |
| Aggiungere un filtro | input URL, `query`, template del form e `CatalogQuery`. |
| Cambiare la ricerca dell'header | `submit()` in `site-header.ts`; oggi porta a `/games?search=...`. |
| Cambiare il numero di pagine visibili | input `window` in `pagination.ts`. |
| Cambiare la griglia | `.game-grid` in `styles.css`, non nel componente catalogo. |

Ogni cambio di filtro azzera la pagina con `update()`, così non si rimane sulla pagina
2 dopo aver selezionato un filtro incompatibile con i risultati precedenti.

## 7. Pagina dettaglio

[game-detail.page.ts](./src/app/features/game-detail/game-detail.page.ts) gestisce la
logica e [game-detail.page.html](./src/app/features/game-detail/game-detail.page.html)
la presentazione.

Flusso principale:

1. `id` riceve il parametro `:id` come stringa;
2. `gameId` lo converte in intero positivo;
3. `rxResource` chiama `GamesApi.getById()`;
4. il template mostra loading, errore o contenuto;
5. `selectedVideo` cambia il trailer senza rifare la richiesta;
6. `lightbox` apre lo screenshot completo in un `<dialog>`.

`trailerUrl` accetta solo ID YouTube di 11 caratteri tramite `YOUTUBE_ID` prima di
creare un URL sicuro per l'iframe. Se si cambia il provider video, vanno aggiornati
insieme regex, URL generato, template iframe e modello `Video`.

Per aggiungere un campo al dettaglio:

1. aggiungilo a `GameDetail` in `game.models.ts`;
2. visualizzalo nel template con una condizione se può essere nullo o vuoto;
3. aggiungi lo stile in `game-detail.page.css`;
4. verifica che il DTO backend lo restituisca.

## 8. Componenti condivisi

| File | Cosa fa | Cosa modifica |
|---|---|---|
| [game-card.ts](./src/app/shared/ui/game-card.ts) | Card cliccabile con copertina, fallback iniziale, voto, anno e piattaforme. | Aspetto e dati mostrati in home, catalogo e giochi simili. |
| [game-shelf.ts](./src/app/shared/ui/game-shelf.ts) | Sezione riutilizzabile con loading, errore, vuoto e lista di card. | Tutti gli scaffali; cambia qui invece di duplicare markup nelle pagine. |
| [rating-badge.ts](./src/app/shared/ui/rating-badge.ts) | Voto 0-100 con colore: verde da 75, giallo da 50, rosso sotto 50. | Tutti i badge voto e le soglie semantiche. |
| [pagination.ts](./src/app/shared/ui/pagination.ts) | Pulsanti precedente, pagine vicine e successiva. | Navigazione paginata del catalogo e accessibilità della paginazione. |

`GameCard` usa `input.required<GameSummary>()`: chi lo utilizza deve sempre passare
`[game]`. `GameShelf` invece ha valori predefiniti per `games`, `loading`, `error` e
`moreLink`, quindi può essere riutilizzato con il minimo numero di input.

## 9. Layout e stile

[site-header.ts](./src/app/layout/site-header.ts) contiene brand, navigazione e ricerca
globale. La ricerca è sincronizzata con `?search=` tramite `toSignal()` e
`linkedSignal()`.

[site-footer.ts](./src/app/layout/site-footer.ts) contiene il footer comune e il
riferimento a IGDB.

[styles.css](./src/styles.css) è il punto centrale per:

- colori e token (`--bg`, `--surface`, `--accent`, ecc.);
- raggi, ombre, larghezza del contenitore e gutter;
- reset base, bottoni, chip, griglie, skeleton e messaggi di stato;
- accessibilità (`:focus-visible`, skip link, `prefers-reduced-motion`).

Quindi:

- cambia un colore condiviso in `:root`;
- cambia il layout di tutte le griglie in `.game-grid`;
- cambia un solo componente in un CSS della feature o in `styles` del componente;
- evita di mettere in CSS globale regole specifiche di una sola pagina.

Il progetto è mobile-first: gli stili base valgono per schermi piccoli e le media query
con `min-width` aggiungono colonne o layout più ampi.

## 10. Configurazione, build e test

I comandi sono definiti in [package.json](./package.json):

```bash
npm start       # server di sviluppo
npm run build   # build di produzione
npm test        # test unitari senza watch
```

[angular.json](./angular.json) configura entrypoint, asset `public/`, CSS globale,
budget di produzione e proxy del server di sviluppo.

I test più importanti per il flusso dati sono:

- `core/api/*.spec.ts`: API e trasformazione degli errori;
- `shared/ui/pagination.spec.ts`: comportamento della paginazione.

Quando si modifica una regola di query, un componente condiviso o la gestione degli
errori, aggiornare anche il test relativo invece di verificare solo visivamente la
pagina.

## 11. Ricette rapide

### Cambiare il tema

Modifica le variabili in `:root` dentro [styles.css](./src/styles.css). Esempio:

```css
:root {
  --accent: #ff8a00;
  --accent-strong: #e05d00;
}
```

### Cambiare il testo di una sezione della home

Modifica `title="..."` in [home.page.html](./src/app/features/home/home.page.html).
Il titolo alimenta anche l'ID accessibile generato da `GameShelf`.

### Aggiungere un link di navigazione

Modifica il template di [site-header.ts](./src/app/layout/site-header.ts) e aggiungi
la rotta corrispondente in [app.routes.ts](./src/app/app.routes.ts).

### Aggiungere un endpoint

1. definisci i tipi in [game.models.ts](./src/app/core/models/game.models.ts);
2. aggiungi un metodo in [games-api.service.ts](./src/app/core/api/games-api.service.ts);
3. crea una `rxResource` nella pagina che lo usa;
4. gestisci nel template loading, errore, valore e stato vuoto.

### Cambiare il backend di sviluppo

Modifica `target` in [proxy.conf.json](./proxy.conf.json). Non cambiare i path delle
chiamate TypeScript se il backend continua a esporre `/api/v1`.

## 12. Nota sugli asset grafici

Il frontend attuale usa un brand testuale (`◆ MidnightCommit`) in
[site-header.ts](./src/app/layout/site-header.ts) e non usa automaticamente loghi o
immagini aggiunti alla chat. Per inserire un logo nel sito, copia un asset del progetto
in `public/`, poi collegalo con un percorso come `/logo.png` nel template e aggiungi un
`alt` descrittivo.
