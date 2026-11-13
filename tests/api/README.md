# Test delle API (Postman / Newman)

Verifica delle API REST richiesta dal punto **V.5** del documento: endpoint, codici di stato HTTP, forma del JSON,
validazione dei parametri e gestione degli errori. I test chiamano il sistema completo in esecuzione
(nginx → backend → PostgreSQL → IGDB), come farebbe il browser.

| File | Contenuto |
|---|---|
| `MidnightCommit.postman_collection.json` | 40 richieste in 7 cartelle, ognuna con i suoi controlli automatici |
| `local.postman_environment.json` | Variabili: `baseUrl` (`http://localhost:8080`), `gameId` (`1942`), `authCookie` (vuoto) |

## Cartelle

| Cartella | Cosa verifica | Login |
|---|---|---|
| 1. Catalogo | Ricerca per nome, filtri, ordinamento, paginazione | no |
| 2. Liste e filtri | Liste della home, generi, piattaforme | no |
| 3. Scheda gioco | Campi della scheda (IV.1.5), URL delle immagini in https | no |
| 4. Errori e validazione | 400 con Problem Details e campo sbagliato indicato; 404 su risorse inesistenti | no |
| 5. Auth senza login | 401 sulle rotte protette; il login reindirizza a Twitch con il giusto indirizzo di ritorno | no |
| 6. Preferiti (con login) | Aggiunta e rimozione idempotenti, lista, 404 su gioco inesistente | **sì** |
| 7. Rate limit | Raffica di richieste fino al 429 (120 al minuto per IP) | no |

La cartella 7 va eseguita **per ultima o da sola**: dopo il 429 il tuo IP resta bloccato per circa un minuto e
ogni altra richiesta fallirebbe.

## Da terminale (Newman in Docker)

Con il progetto avviato (`docker compose up -d`), dalla radice della repo:

```bash
scripts/test-api.sh                 # cartelle 1-5
scripts/test-api.sh --logged-in     # anche la 6: chiede il cookie di sessione (non viene mostrato)
scripts/test-api.sh --rate-limit    # solo la 7
scripts/test-api.sh --report        # salva anche un report JUnit in tests/api/results/ (ignorata da git)
scripts/test-api.sh --help
```

Lo script usa l'immagine `postman/newman`: non serve installare Node né Postman. Il codice di uscita è 0 se tutti i
controlli passano.

## In Postman

1. **Import** → seleziona i due file `.json` di questa cartella.
2. In alto a destra scegli l'environment **MidnightCommit locale (Docker)**.
3. Sulla collection: **Run** → seleziona le cartelle → **Run MidnightCommit API**.

## Il cookie per la cartella 6

Il login con Twitch passa dalla pagina di consenso nel browser e non si può automatizzare. Si usa quindi la sessione
del browser:

1. Apri `http://localhost:8080` e fai **Accedi con Twitch**.
2. F12 → **Application** (Chrome) o **Archiviazione** (Firefox) → **Cookie** → `http://localhost:8080`.
3. Copia il **valore** di `.MidnightCommit.Auth`.
4. Incollalo quando `scripts/test-api.sh --logged-in` lo chiede, oppure nella variabile `authCookie`
   dell'environment in Postman.

Il cookie dà accesso al tuo account: non salvarlo nel file dell'environment versionato.

## Cosa NON coprono

- Il ritorno da Twitch (`/signin-twitch`) e la creazione dell'utente: richiedono un login reale nel browser.
  La logica è coperta dai test unitari del backend (`AuthTests.cs`).
- Il controllo contro gli open redirect di `returnUrl`: il valore viaggia cifrato nel parametro `state` e non è
  visibile dall'esterno. È coperto da `AuthTests.SafeReturnUrl_AcceptsOnlyLocalPaths`.
