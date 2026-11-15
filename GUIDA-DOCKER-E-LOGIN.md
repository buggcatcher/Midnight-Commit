# MidnightCommit con Docker

Guida per costruire ed eseguire MidnightCommit **solo con Docker**: nessun .NET, Node o PostgreSQL da
installare sul computer. Per lo sviluppo senza Docker (`dotnet run`, `npm start`) vedi `README.md`.

## Indice

1. [Cosa ottieni](#1-cosa-ottieni)
2. [Avvio rapido](#2-avvio-rapido)
3. [Servizi e porte](#3-servizi-e-porte)
4. [I file, uno per uno](#4-i-file-uno-per-uno)
5. [Ordine di avvio](#5-ordine-di-avvio)
6. [Configurazione e segreti](#6-configurazione-e-segreti)
7. [Il ruolo di .NET nel container](#7-il-ruolo-di-net-nel-container)
8. [Comandi di tutti i giorni](#8-comandi-di-tutti-i-giorni)
9. [Buone pratiche applicate](#9-buone-pratiche-applicate)
10. [HTTPS](#10-https)
11. [Prossimo passo: utenti e login esterni](#11-prossimo-passo-utenti-e-login-esterni)
12. [Risoluzione dei problemi](#12-risoluzione-dei-problemi)

---

## 1. Cosa ottieni

```
                         ┌──────────────── docker compose ─────────────────────────┐
                         │                                                          │
 Browser ──── :80 ────▶  │  nginx  ──── /api/ ────▶  back (.NET) ────▶  db         │
 (unica porta aperta)    │  └ file di Angular        :8080              (Postgres)  │
                         │                              │               :5432       │
                         │      rete "web"              │   rete "data" (isolata)   │
                         └──────────────────────────────┼───────────────────────────┘
                                                        ▼
                                              IGDB e Twitch (Internet)
```

- **Un solo indirizzo** per il sito e per l'API: `http://localhost/` (frontend) e `http://localhost/api/v1/...` (backend).
- **Una sola porta pubblicata**, quella di nginx. Backend e database sono raggiungibili solo dentro Docker.
- **Il database non ha accesso a Internet**: sta su una rete interna isolata.

## 2. Avvio rapido

Prerequisiti: **Docker Engine** con il plugin **Compose** (`docker compose version` deve rispondere).

```bash
cd midnightcommit
cp .env.template .env          # poi apri .env e compila i tre valori obbligatori
docker compose up -d --build   # costruisce le immagini e avvia tutto in background
docker compose ps              # attendi che i tre servizi siano "healthy"
```

Apri **http://localhost/**. La prima build richiede qualche minuto (scarica le immagini base, i pacchetti
NuGet e npm); le successive riusano la cache e sono molto più rapide.

Se la porta 80 è occupata, imposta per esempio `HTTP_PORT=8080` in `.env` e apri `http://localhost:8080/`.

## 3. Servizi e porte

| Servizio | Immagine | Ruolo | Porta interna | Porta pubblicata |
|---|---|---|---|---|
| `db` | `postgres:17-alpine` | Database degli utenti (vedi sezione 11) | 5432 | **nessuna** |
| `back` | costruita da `backend/Dockerfile` | API ASP.NET Core | 8080 | **nessuna** |
| `nginx` | costruita da `nginx/Dockerfile` | Serve il frontend, inoltra `/api` al backend | 80 | `80` (o `HTTP_PORT`) |

**Dov'è il frontend?** Non ha un container suo. Angular, una volta compilato, è un insieme di file statici
(HTML, JavaScript, CSS): li compila Node **durante la build dell'immagine nginx** e nginx li serve. Nell'immagine
finale non c'è Node, né `node_modules`, né il codice sorgente.

**Porta interna e porta pubblicata.** La porta *pubblicata* (`ports:` in `compose.yaml`) è raggiungibile dal
computer e dalla rete. La porta *interna* è raggiungibile solo dagli altri container, che si chiamano per nome:
nginx raggiunge il backend a `http://back:8080`, il backend raggiunge il database a `db:5432`.

**E le porte 4200 e 5000?** Appartengono allo sviluppo locale (`ng serve` e `dotnet run`) e con Docker non si
usano. Il frontend chiama sempre `/api/v1/...` senza porta: in sviluppo lo inoltrava `proxy.conf.json`, qui lo
inoltra nginx. Il codice Angular non cambia.

## 4. I file, uno per uno

```
midnightcommit/
├─ compose.yaml               servizi, reti, volumi, ordine di avvio
├─ .env.template              modello della configurazione (copialo in .env)
├─ .env                       i tuoi valori e segreti — creato da te, escluso da Git
├─ .dockerignore              cosa NON inviare alla build di nginx
├─ backend/
│  ├─ Dockerfile              SDK .NET → publish → runtime ASP.NET Core
│  └─ .dockerignore           cosa NON inviare alla build del backend
└─ nginx/
   ├─ Dockerfile              Node → ng build → nginx
   ├─ nginx.conf              sito Angular + inoltro di /api
   └─ proxy_headers.inc       intestazioni inoltrate al backend
```

### `compose.yaml`

Descrive i tre servizi e come sono collegati. I punti principali:

- **`build:`** indica da quale Dockerfile costruire l'immagine; **`image:`** usa un'immagine già pronta (solo `db`).
- **`environment:`** passa la configurazione ai container. I valori `${...}` vengono presi dal file `.env`.
  La forma `${NOME:?messaggio}` rende la variabile obbligatoria: se manca, compose si ferma con quel messaggio.
- **`depends_on` con `condition: service_healthy`**: un servizio parte solo quando quello da cui dipende è
  *pronto*, non solo *avviato* (sezione 5).
- **`healthcheck:`** è il comando con cui Docker verifica che il servizio funzioni: `pg_isready` per il
  database, una richiesta a `/health` per il backend, una richiesta alla home per nginx.
- **`networks:`** due reti. `data` è `internal: true`, quindi senza accesso a Internet: ci sono solo `db` e `back`.
  `web` collega nginx e backend, e da lì il backend raggiunge IGDB.
- **`volumes: pgdata`** conserva i dati di PostgreSQL fuori dal container.
- **`restart: unless-stopped`**: i container ripartono da soli dopo un crash o un riavvio del computer.

### `backend/Dockerfile`

Build in **due fasi**:

1. **`sdk:10.0`**: copia prima il solo `.csproj` ed esegue `dotnet restore` (scarica i pacchetti NuGet), poi
   copia il codice ed esegue `dotnet publish` in modalità Release. Copiare prima il `.csproj` permette a Docker
   di riusare la cache: se modifichi solo il codice, i pacchetti non vengono riscaricati.
2. **`aspnet:10.0`**: contiene solo il runtime. Riceve la cartella pubblicata, installa `curl` (serve al
   healthcheck, l'immagine non lo include) e avvia l'API con l'utente non amministratore `$APP_UID`.

### `nginx/Dockerfile`

Stesso schema:

1. **`node:22-alpine`**: `npm ci` installa le dipendenze esattamente come in `package-lock.json`, poi
   `ng build --configuration production` produce i file in `dist/midnightcommit/browser`.
2. **`nginx:1.28-alpine`**: riceve solo quei file e la configurazione.

Il contesto di build è la **radice del progetto**, perché servono sia `frontend/` sia `nginx/`. Il
`.dockerignore` della radice esclude `node_modules`, `backend/`, `.git` e i segreti.

### `nginx/nginx.conf`

| Regola | Cosa fa |
|---|---|
| `location /api/` | Inoltra al backend, aggiungendo le intestazioni di `proxy_headers.inc` |
| `location ^~ /signin-` | Inoltra al backend il ritorno dai login esterni (servirà con la sezione 11) |
| `location ~* \.(js\|css\|…)$` | File di Angular con un hash nel nome: in cache per un anno |
| `location /` | `try_files … /index.html`: ogni rotta di Angular (`/games/1942`) restituisce `index.html`. Senza, ricaricare la pagina darebbe 404 |
| `resolver 127.0.0.11` + `set $backend` | Il nome `back` viene risolto dal DNS interno di Docker a ogni richiesta: nginx parte anche se il backend non è ancora pronto, e lo ritrova se il container viene ricreato con un altro IP |
| `gzip` | Comprime HTML, CSS, JavaScript e JSON |
| `add_header` di sicurezza | `X-Content-Type-Options` e `Referrer-Policy` su tutte le risposte |

### `.dockerignore`

Funziona come `.gitignore`, ma per Docker: tutto ciò che è elencato non viene inviato alla build. Così le build
sono più veloci, le immagini più piccole, e un `.env` dimenticato in una cartella non finisce mai in un'immagine.

## 5. Ordine di avvio

```
db ──(pg_isready ok)──▶ back ──(/health ok)──▶ nginx
```

`docker compose up` avvia tutti i servizi, ma `depends_on` con `condition: service_healthy` impone l'attesa:

1. **db** parte. Quando `pg_isready` risponde, diventa *healthy* (di solito in pochi secondi).
2. **back** parte. Dopo il periodo iniziale (`start_period`), il healthcheck chiama `/health`; quando risponde
   200, diventa *healthy*.
3. **nginx** parte e inizia a servire il sito.

Senza la condizione `service_healthy` compose aspetterebbe solo l'*avvio* del container, e il backend potrebbe
provare a collegarsi a un database che sta ancora inizializzando.

Il frontend non compare in questa sequenza: viene compilato **prima**, durante `docker compose build`.

Con l'arrivo del database degli utenti si aggiungerà un passo fra `db` e `back`: le **migrazioni**, cioè la
creazione e l'aggiornamento delle tabelle (sezione 11).

## 6. Configurazione e segreti

Tutta la configurazione sta in **un file `.env` accanto a `compose.yaml`**. compose lo legge da solo e sostituisce
le variabili `${...}`.

| Variabile | Obbligatoria | A cosa serve |
|---|---|---|
| `IGDB_CLIENT_ID` | sì | Client ID dell'app Twitch, passato al backend come `Igdb__ClientId` |
| `IGDB_CLIENT_SECRET` | sì | Client Secret dell'app Twitch, passato come `Igdb__ClientSecret` |
| `POSTGRES_PASSWORD` | sì | Password del database |
| `POSTGRES_DB`, `POSTGRES_USER` | no | Nome del database e dell'utente (predefinito `midnightcommit`) |
| `HTTP_PORT` | no | Porta del computer su cui pubblicare nginx (predefinita 80) |

Regole:

- **`.env` non va su Git**: è già escluso da `.gitignore`. Su Git c'è solo `.env.template`, con i valori vuoti.
- **I segreti non entrano mai nelle immagini**: arrivano ai container solo quando partono, come variabili
  d'ambiente.
- **Ogni servizio riceve solo le variabili che gli servono**: il database non conosce le chiavi di IGDB.
- Nei container il file `backend/.env` dello sviluppo locale non viene usato: il backend trova già le variabili
  impostate da compose.

## 7. Il ruolo di .NET nel container

**.NET non va installato sul computer**: vive dentro le immagini.

| Momento | Cosa succede | Immagine |
|---|---|---|
| `docker compose build` | `dotnet restore` e `dotnet publish` compilano il backend | `mcr.microsoft.com/dotnet/sdk:10.0` (solo per compilare) |
| `docker compose up` | `dotnet MidnightCommit.Api.dll` avvia l'API; il server web integrato di .NET, **Kestrel**, ascolta su 8080 | `mcr.microsoft.com/dotnet/aspnet:10.0` (solo il runtime) |

Nel container .NET:

- **Fa girare l'API.** nginx è il "portiere" verso l'esterno, Kestrel il server applicativo dietro.
- **Legge la configurazione dalle variabili d'ambiente.** Il doppio underscore indica le sezioni:
  `Igdb__ClientId` corrisponde a `Igdb:ClientId` in `appsettings.json`.
- **Ascolta su 8080 per convenzione delle immagini ufficiali** (variabile `ASPNETCORE_HTTP_PORTS`).
  `launchSettings.json`, con la porta 5000, serve solo a `dotnet run` e qui non viene letto.
- **Sa di essere dietro un proxy** grazie a `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`: legge da nginx l'IP reale
  dell'utente (`X-Forwarded-For`) e il protocollo originale (`X-Forwarded-Proto`). Senza, il limite di 120
  richieste al minuto per IP diventerebbe un limite unico per tutti gli utenti, perché vedrebbe sempre l'IP di
  nginx. Fidarsi di queste intestazioni è sicuro perché il backend non è raggiungibile da fuori: può parlargli
  solo nginx.
- **Gira in modalità `Production`**: il documento OpenAPI non viene esposto e i messaggi d'errore verso il
  browser restano generici.

## 8. Comandi di tutti i giorni

| Comando | Cosa fa |
|---|---|
| `docker compose up -d --build` | Ricostruisce ciò che è cambiato e (ri)avvia tutto in background |
| `docker compose ps` | Stato e salute dei servizi |
| `docker compose logs -f back` | Log del backend in tempo reale (`Ctrl+C` per uscire) |
| `docker compose restart back` | Riavvia solo il backend |
| `docker compose up -d --build back` | Ricostruisce e riavvia solo il backend, dopo una modifica al codice |
| `docker compose exec db psql -U midnightcommit` | Console SQL nel database |
| `docker compose exec db pg_dump -U midnightcommit midnightcommit > backup.sql` | Backup del database |
| `docker compose down` | Ferma e rimuove i container. **I dati del database restano** nel volume `pgdata` |
| `docker compose down -v` | Come sopra, ma **cancella anche il database**. Da usare solo per ripartire da zero |
| `docker compose config` | Mostra la configurazione finale con le variabili sostituite: utile per controllare `.env` |

## 9. Buone pratiche applicate

- [x] **Build in due fasi**: le immagini finali contengono solo ciò che serve a eseguire.
- [x] **Cache delle dipendenze**: `.csproj` e `package-lock.json` copiati prima del codice.
- [x] **`.dockerignore`** per entrambe le build: niente `bin/`, `node_modules/`, `.git`, segreti.
- [x] **Versioni delle immagini base fissate** (`postgres:17`, `node:22`, `nginx:1.28`, `dotnet 10.0`): la build di
      domani dà lo stesso risultato di quella di oggi. Si aggiornano consapevolmente, modificando i Dockerfile.
- [x] **Utente non amministratore** nel container del backend.
- [x] **Una sola porta pubblicata**; database su una rete senza accesso a Internet.
- [x] **Segreti solo nel `.env`**, mai nelle immagini o su Git; variabili obbligatorie controllate da compose.
- [x] **Healthcheck** su tutti i servizi e avvio ordinato con `service_healthy`.
- [x] **Volume con nome** per i dati del database.
- [x] **Riavvio automatico** (`restart: unless-stopped`).
- [x] **Log sull'output standard**: si leggono con `docker compose logs`, nessun file di log nei container.
- [x] **Intestazioni inoltrate** e backend configurato per leggerle.
- [ ] **HTTPS**: da aggiungere quando il sito sarà raggiungibile da Internet (sezione 10).
- [ ] **Backup periodici** del database: da pianificare insieme agli utenti (sezione 11).

## 10. HTTPS

In locale o nella rete della scuola HTTP è sufficiente. Su un server pubblico serve HTTPS, che si attiva **solo su
nginx**: il traffico interno fra nginx e backend resta HTTP dentro la rete di Docker.

I passi:

1. Ottenere un certificato per il dominio (per esempio con Let's Encrypt e `certbot`).
2. Montare i file del certificato nel container nginx in sola lettura, con un volume in `compose.yaml`.
3. Aggiungere a `nginx.conf` un blocco `server` su `listen 443 ssl;` con i percorsi del certificato, e far
   rispondere il blocco su 80 con un rimando a HTTPS.
4. Pubblicare anche la porta 443 in `compose.yaml`.

Il backend non va toccato: grazie a `X-Forwarded-Proto` sa già che la richiesta originale era HTTPS.

## 11. Prossimo passo: utenti e login esterni

Questa parte è **progettata ma non ancora implementata**. Il `compose.yaml` è già pronto a ospitarla: il database
esiste e la stringa di connessione viene già passata al backend.

### Come funziona "Accedi con Twitch"

L'utente non dà mai la password a noi: la dà a Twitch, e Twitch conferma al backend chi è.

1. Angular mostra un link "Accedi con Twitch" verso `/api/v1/auth/login/twitch`.
2. Il backend rimanda il browser alla pagina di autorizzazione di Twitch (`id.twitch.tv/oauth2/authorize`).
3. L'utente fa login su Twitch e accetta.
4. Twitch rimanda il browser a `/signin-twitch` con un **codice monouso**. nginx lo inoltra al backend: la regola
   `location ^~ /signin-` è già presente.
5. Il backend scambia il codice con Twitch **usando il Client Secret**, da server a server.
6. Twitch restituisce l'identità dell'utente: id stabile, nome, avatar, eventualmente l'email.
7. Il backend cerca o crea l'utente in PostgreSQL.
8. Il backend imposta un **cookie di sessione HttpOnly** e rimanda ad Angular, che chiede `/api/v1/auth/me`
   per sapere chi è collegato.

In ASP.NET Core i passi 2-6 sono gestiti dal pacchetto `AspNet.Security.OAuth.Twitch`, il passo 7 da **ASP.NET Core
Identity** con **EF Core** e il driver PostgreSQL **Npgsql**.

### Altri provider

Ogni provider aggiunge un pulsante e un blocco di configurazione. Un utente può collegare più provider al
**stesso account**: Identity salva ogni accesso esterno nella tabella `AspNetExternalLogins` (provider + id esterno →
utente), quindi libreria e wishlist restano le stesse qualunque sia il modo in cui si entra.

| Provider | Pacchetto | Note |
|---|---|---|
| Twitch | `AspNet.Security.OAuth.Twitch` | Stessa app Twitch usata per IGDB |
| Google | `Microsoft.AspNetCore.Authentication.Google` (ufficiale) | Email sempre verificata |
| GitHub, Discord, Apple… | raccolta `AspNet.Security.OAuth.*` | — |
| Steam | raccolta `AspNet.Security.OpenId.*` | Restituisce solo lo SteamID |
| 42 (intra) | gestore OAuth generico (`AddOAuth`) | Pacchetto dedicato da verificare |

Il collegamento fra provider va fatto **dal profilo** ("Collega Google"), quando l'utente è già autenticato.
Collegare automaticamente due account solo perché hanno la stessa email è rischioso, se un provider non verifica
le email.

### Cosa cambierà nei file Docker

| File | Modifica |
|---|---|
| Console degli sviluppatori di ogni provider | Registrare l'indirizzo di ritorno pubblico, per esempio `https://tuodominio/signin-twitch` |
| `compose.yaml` | Un volume per le **chiavi di protezione dei dati** di .NET, che firmano i cookie di login: senza, a ogni riavvio del container tutti gli utenti verrebbero scollegati. Le chiavi dei provider (per esempio `GOOGLE_CLIENT_ID`) da `.env` |
| `compose.yaml` | Le **migrazioni** del database prima dell'avvio del backend: all'avvio del backend stesso oppure con un servizio `migrate` che gira una volta e termina |
| `.env.template` | Le variabili dei nuovi provider |
| `nginx.conf` | Nessuna: `/api/` e `/signin-` sono già inoltrati |

## 12. Risoluzione dei problemi

| Sintomo | Causa probabile | Soluzione |
|---|---|---|
| `required variable IGDB_CLIENT_ID is missing a value` | `.env` assente o incompleto | `cp .env.template .env` e compila i valori obbligatori |
| `bind: address already in use` su `:80` | La porta 80 del computer è già occupata | `HTTP_PORT=8080` in `.env`, poi `docker compose up -d` |
| `back` resta `unhealthy` | Il backend non si avvia o non risponde su `/health` | `docker compose logs back`: di solito chiavi IGDB mancanti o errate |
| Il sito si apre ma i giochi non si caricano (503) | IGDB non raggiungibile o credenziali Twitch rifiutate | `docker compose logs back` mostra la causa precisa |
| Ricaricando `/games/1942` compare 404 | `try_files` mancante in `nginx.conf` | Verifica il blocco `location /` |
| Dopo `down -v` il database è vuoto | `-v` cancella i volumi | Ripristina un backup: `docker compose exec -T db psql -U midnightcommit midnightcommit < backup.sql` |
| Le modifiche al codice non compaiono | Container avviato con l'immagine vecchia | `docker compose up -d --build` |

---

*Configurazione verificata: `compose.yaml` con `docker compose config`; `nginx.conf` con `nginx -t` e con prove
reali (sito, rotte di Angular, cache, inoltro di `/api`, compressione). La build delle immagini non è stata
eseguita nell'ambiente in cui sono stati scritti questi file, perché senza accesso ai registri delle immagini:
la prima `docker compose up --build` sul tuo computer è anche la verifica finale dei Dockerfile.*
