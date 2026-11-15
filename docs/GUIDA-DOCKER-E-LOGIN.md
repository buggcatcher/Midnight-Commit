# MidnightCommit con Docker

Guida per costruire ed eseguire MidnightCommit **solo con Docker**: nessun .NET, Node o PostgreSQL da
installare sul computer. Per l'avvio in breve vedi il [README](../README.md); per l'architettura, con il
codice citato riga per riga, la [guida HTML](https://infocorner.neocities.org/README).

## Indice

1. [Cosa ottieni](#1-cosa-ottieni)
2. [Avvio rapido](#2-avvio-rapido)
3. [Servizi e porte](#3-servizi-e-porte)
4. [I file, uno per uno](#4-i-file-uno-per-uno)
5. [Ordine di avvio](#5-ordine-di-avvio)
6. [Configurazione e segreti](#6-configurazione-e-segreti)
7. [Il ruolo di .NET nel container](#7-il-ruolo-di-net-nel-container)
8. [Login con Twitch](#8-login-con-twitch)
9. [Comandi di tutti i giorni](#9-comandi-di-tutti-i-giorni)
10. [Buone pratiche: fatte e da fare](#10-buone-pratiche-fatte-e-da-fare)
11. [HTTPS](#11-https)
12. [Risoluzione dei problemi](#12-risoluzione-dei-problemi)

---

## 1. Cosa ottieni

```
                       ┌──────────────────── docker compose ─────────────────────┐
                       │                                                          │
 Browser ── :8080 ──▶  │  frontend (nginx :80) ── /api/, /signin- ──▶ backend     │
                       │  └ file di Angular                          (.NET :8080) │
                       │                                                  │       │
                       │                              db (Postgres :5432) ◀┘       │
                       └──────────────────────────────────────────────────┼───────┘
 DBeaver ── 127.0.0.1:5432 ──▶ db                                         ▼
                                                              IGDB e Twitch (Internet)
```

- **Un solo indirizzo** per sito e API: `http://localhost:8080/` (frontend) e `http://localhost:8080/api/v1/...` (backend).
- **Il backend non ha porte pubblicate**: lo raggiunge solo nginx, dentro la rete di Compose.
- **Il database è pubblicato solo su `127.0.0.1:5432`**: raggiungibile da DBeaver sul tuo computer, non dalla rete.
- **Dati persistenti** su due volumi: `pgdata` (database) e `dpkeys` (chiavi che firmano il cookie di login).

## 2. Avvio rapido

Prerequisiti: **Docker Engine** con il plugin **Compose** (`docker compose version` deve rispondere).

Servono due file `.env`, esclusi da Git (sezione 6). Il modello commentato di entrambi è `.fake_env`:

```bash
cd Midnight-Commit
cp .fake_env .env              # tieni le righe POSTGRES_*
cp .fake_env backend/.env      # compila Igdb__ClientId e Igdb__ClientSecret
sudo docker compose up -d --build --wait && echo "→ http://localhost:8080"
```

Nella consegna i due file sono già pronti in `env-compose/` e `env-backend/`, accanto alla repo: vedi il README.

`--wait` aspetta che i tre servizi siano *healthy*; se un servizio non lo diventa, il comando fallisce e l'URL non
viene stampato. La prima build richiede qualche minuto (immagini base, pacchetti NuGet e npm); le successive
riusano la cache.

## 3. Servizi e porte

| Servizio | Immagine | Ruolo | Porta interna | Porta pubblicata |
|---|---|---|---|---|
| `db` | `postgres:16` | Utenti, account Twitch collegati, preferiti | 5432 | `127.0.0.1:5432` |
| `backend` | costruita da `backend/Dockerfile` | API ASP.NET Core, login, migrazioni | 8080 | **nessuna** |
| `frontend` | costruita da `frontend/Dockerfile` | nginx: serve Angular, inoltra `/api` e `/signin-` | 80 | `8080` |

**Il frontend è nginx.** Angular, una volta compilato, è un insieme di file statici: li compila Node **durante la
build dell'immagine** e nginx li serve. Nell'immagine finale non c'è Node, né `node_modules`, né il codice sorgente.

**Porta interna e porta pubblicata.** La porta *pubblicata* (`ports:`) è raggiungibile dal computer. La porta
*interna* solo dagli altri container, che si chiamano per nome: nginx raggiunge il backend a `http://backend:8080`,
il backend il database a `db:5432`.

**E la porta 4200?** È di `ng serve`, cioè dello sviluppo senza Docker, che noi non usiamo. Il frontend chiama
sempre `/api/v1/...` senza porta: qui lo inoltra nginx.

## 4. I file, uno per uno

```
Midnight-Commit/
├─ docker-compose.yaml        servizi, volumi, healthcheck, ordine di avvio
├─ .fake_env                  modello commentato delle variabili (su Git)
├─ .env                       POSTGRES_* — creato da te, escluso da Git
├─ backend/
│  ├─ Dockerfile              SDK .NET → publish → runtime ASP.NET Core (+ curl)
│  ├─ .dockerignore           cosa NON inviare alla build del backend
│  └─ .env                    credenziali IGDB/Twitch — creato da te, escluso da Git
└─ frontend/
   ├─ Dockerfile              Node → npm run build → nginx
   ├─ .dockerignore           cosa NON inviare alla build del frontend
   ├─ nginx.conf              sito Angular + inoltro di /api e /signin-
   └─ proxy_headers.inc       intestazioni inoltrate al backend
```

### `docker-compose.yaml`

- **`build:`** indica la cartella con il Dockerfile; **`image:`** usa un'immagine già pronta (solo `db`).
- **`environment:`** passa la configurazione ai container. I valori `${...}` vengono dal `.env` della root.
- **`env_file: ./backend/.env`** passa al backend tutte le variabili di quel file.
- **`depends_on` con `condition: service_healthy`**: un servizio parte solo quando quello da cui dipende è
  *pronto*, non solo *avviato* (sezione 5).
- **`healthcheck:`** il comando con cui Docker verifica che il servizio funzioni: `pg_isready` per il database,
  `curl /health` per il backend, `wget` sulla home per nginx.
- **`volumes:`** `pgdata` per il database, `dpkeys` per le chiavi del cookie (sezione 8).
- **`restart: unless-stopped`**: i container ripartono da soli dopo un crash o un riavvio del computer.

Una sola rete, quella predefinita di Compose: i servizi si vedono per nome.

### `backend/Dockerfile`

Build in **due fasi**:

1. **`sdk:10.0`**: copia prima il solo `.csproj` ed esegue `dotnet restore`, poi copia il codice ed esegue
   `dotnet publish` in Release. Copiare prima il `.csproj` permette a Docker di riusare la cache: se cambi solo
   il codice, i pacchetti non vengono riscaricati.
2. **`aspnet:10.0`**: solo il runtime. Riceve la cartella pubblicata, installa `curl` (serve all'healthcheck,
   l'immagine non lo include) e avvia l'API su `8080` (`ASPNETCORE_URLS`).

### `frontend/Dockerfile`

Stesso schema:

1. **`node:22-alpine`**: `npm ci` installa le dipendenze esattamente come in `package-lock.json`, poi
   `npm run build` produce i file in `dist/midnightcommit/browser`.
2. **`nginx:alpine`**: riceve solo quei file, `nginx.conf` e `proxy_headers.inc`.

Il contesto di build è `./frontend`: vale `frontend/.dockerignore`, non quello della root. Esclude soprattutto
`node_modules` del computer, i cui binari nativi (compilati per glibc) non girano su Alpine (musl).

### `frontend/nginx.conf`

| Regola | Cosa fa |
|---|---|
| `location /` | `try_files … /index.html`: ogni rotta di Angular (`/games/1942`) restituisce `index.html`. Senza, ricaricare la pagina darebbe 404 |
| `location /api/` | Inoltra al backend con le intestazioni di `proxy_headers.inc` |
| `location ^~ /signin-` | Inoltra al backend il ritorno dal login con Twitch (`/signin-twitch`) |
| `resolver 127.0.0.11` + `set $backend` | Il nome `backend` viene risolto dal DNS interno di Docker a ogni richiesta: nginx parte anche se il backend non è ancora pronto, e lo ritrova se il container viene ricreato con un altro IP |

### `frontend/proxy_headers.inc`

| Intestazione | Perché |
|---|---|
| `Host $http_host` | Conserva la porta (`localhost:8080`). Con `$host` il backend costruirebbe per Twitch l'indirizzo di ritorno sbagliato `http://localhost/signin-twitch` |
| `X-Forwarded-For` | IP reale dell'utente, per il rate limit per IP (sezione 7) |
| `X-Forwarded-Proto` | Schema originale (`http`/`https`), per i cookie e l'indirizzo di ritorno di Twitch |

### `.dockerignore`

Come `.gitignore`, ma per Docker: ciò che è elencato non viene inviato alla build. Build più veloci, immagini più
piccole, e nessun file indesiderato nelle immagini.

## 5. Ordine di avvio

```
db ──(pg_isready ok)──▶ backend ──(migrazioni, poi /health ok)──▶ frontend
```

1. **db** parte. Quando `pg_isready` risponde, diventa *healthy*. L'healthcheck usa `-h 127.0.0.1` per passare
   dalla rete: così ignora il server temporaneo che Postgres avvia durante la prima inizializzazione.
2. **backend** parte e, prima di accettare richieste, applica le **migrazioni** (crea o aggiorna le tabelle,
   `MigrateDatabase()` in `Program.cs`). Solo dopo `/health` risponde 200 e il servizio diventa *healthy*.
   `start_period: 30s` dà tempo all'avvio: i fallimenti in quella finestra non contano.
3. **frontend** parte quando l'API risponde: niente `502` nei primi secondi.

Senza `service_healthy` Compose aspetterebbe solo l'*avvio* del container, e il backend proverebbe a collegarsi
a un database ancora in inizializzazione.

## 6. Configurazione e segreti

Due file `.env`, entrambi esclusi da Git. Il modello commentato è `.fake_env`.

| File | Chi lo legge | Variabili |
|---|---|---|
| `.env` (root) | Docker Compose, per sostituire `${...}` in `docker-compose.yaml` | `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_DB` |
| `backend/.env` | il backend, tramite `env_file` | `Igdb__ClientId`, `Igdb__ClientSecret` (obbligatorie); facoltative `Auth__Twitch__ClientId`/`Secret`, `Igdb__PopularityTypeId`, `Cors__AllowedOrigins__0` |

- **La connection string la costruisce Compose** con i valori `POSTGRES_*` e host `db`: una
  `ConnectionStrings__Default` scritta in `backend/.env` viene sostituita da quella di `environment:`.
- **Il doppio underscore indica le sezioni**: `Igdb__ClientId` corrisponde a `Igdb:ClientId` in `appsettings.json`.
- **Una variabile già presente nell'ambiente vince sul file**: per questo quelle di `environment:` hanno la precedenza.
- **I segreti non entrano nelle immagini**: arrivano ai container solo all'avvio, come variabili d'ambiente.
  Il Dockerfile del backend copia solo `src/`, quindi `backend/.env` non finisce nell'immagine.
- **Non si usano i user-secrets di .NET**: tutto sta nei file `.env`. Non serve `dotnet build` prima di `compose up`.

## 7. Il ruolo di .NET nel container

**.NET non va installato sul computer**: vive dentro le immagini.

| Momento | Cosa succede | Immagine |
|---|---|---|
| `docker compose build` | `dotnet restore` e `dotnet publish` compilano il backend | `mcr.microsoft.com/dotnet/sdk:10.0` (solo per compilare) |
| `docker compose up` | `dotnet MidnightCommit.Api.dll` avvia l'API; il server web di .NET, **Kestrel**, ascolta su 8080 | `mcr.microsoft.com/dotnet/aspnet:10.0` (solo il runtime) |

Nel container .NET:

- **Fa girare l'API.** nginx è il "portiere" verso l'esterno, Kestrel il server applicativo dietro.
- **Sa di essere dietro un proxy** grazie a `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`: legge da nginx l'IP reale
  (`X-Forwarded-For`) e lo schema originale (`X-Forwarded-Proto`). Senza, il limite di **120 richieste al minuto
  per IP** diventerebbe un limite unico per tutti, perché il backend vedrebbe sempre l'IP di nginx. Fidarsi di
  queste intestazioni è sicuro perché il backend non è raggiungibile da fuori: può parlargli solo nginx.
- **Gira in modalità `Development`** (`ASPNETCORE_ENVIRONMENT` in `docker-compose.yaml`): il documento OpenAPI
  è esposto su `/openapi/v1.json` e gli errori di IGDB includono il dettaglio. Utile per i test; su un server
  pubblico andrebbe `Production` (sezione 10).

## 8. Login con Twitch

L'utente non dà mai la password a noi: la dà a Twitch, e Twitch conferma al backend chi è.

1. Angular mostra "Accedi" con un link a `/api/v1/auth/login/twitch`.
2. Il backend rimanda il browser alla pagina di autorizzazione di Twitch (`id.twitch.tv/oauth2/authorize`).
3. L'utente fa login su Twitch e accetta.
4. Twitch rimanda il browser a `/signin-twitch` con un **codice monouso**; nginx lo inoltra al backend.
5. Il backend scambia il codice con Twitch **usando il Client Secret**, da server a server.
6. Twitch restituisce l'identità dell'utente (id stabile, nome, avatar, email se presente).
7. Il backend cerca o crea l'utente in PostgreSQL (`Users` + `ExternalLogins`). I token di Twitch non vengono conservati.
8. Il backend imposta un **cookie di sessione** e rimanda ad Angular, che chiede `/api/v1/auth/me` per sapere chi è collegato.

Implementazione: gestore OAuth generico di ASP.NET Core (`AddOAuth`), ASP.NET Core Identity per l'entità utente,
EF Core con il driver PostgreSQL **Npgsql**. Il dettaglio passo per passo, con i formati dei dati, è nella
[guida HTML](https://infocorner.neocities.org/README#login).

**Credenziali.** Se `Auth__Twitch__ClientId`/`Secret` sono vuote si usano quelle di IGDB: è la stessa app su
[dev.twitch.tv](https://dev.twitch.tv/console/apps). In quella app, alla voce **OAuth Redirect URLs**, deve esserci
`http://localhost:8080/signin-twitch`. Se cambi porta o dominio, va aggiunto il nuovo indirizzo.

**Il cookie** `.MidnightCommit.Auth`:

| Proprietà | Valore | Perché |
|---|---|---|
| `HttpOnly` | sì | JavaScript non lo legge: un eventuale XSS non può rubarlo |
| `SameSite` | `Lax` | Non viene inviato da richieste partite da altri siti (difesa da CSRF), ma sì al ritorno da Twitch |
| `Secure` | come la richiesta | In HTTPS solo su HTTPS; in locale funziona anche su HTTP |
| Durata | 14 giorni, rinnovata con l'uso | `SlidingExpiration` |

Il cookie è cifrato e firmato con le **chiavi di Data Protection**, salvate nel volume `dpkeys`
(`DataProtection__KeysPath=/keys`): sopravvivono a rebuild e riavvii, quindi gli utenti restano collegati.
`docker compose down -v` le cancella e scollega tutti.

## 9. Comandi di tutti i giorni

| Comando | Cosa fa |
|---|---|
| `docker compose up -d --build --wait` | Ricostruisce ciò che è cambiato, (ri)avvia tutto e aspetta che sia *healthy* |
| `docker compose ps` | Stato e salute dei servizi |
| `docker compose logs -f backend` | Log del backend in tempo reale (`Ctrl+C` per uscire) |
| `docker compose up -d --build backend` | Ricostruisce e riavvia solo il backend, dopo una modifica al codice |
| `docker compose exec db psql -U <POSTGRES_USER> -d <POSTGRES_DB>` | Console SQL nel database |
| `docker compose exec db pg_dump -U <POSTGRES_USER> <POSTGRES_DB> > backup.sql` | Backup del database |
| `docker compose down` | Ferma e rimuove i container. **Database e chiavi restano** nei volumi |
| `docker compose down -v` | Come sopra, ma **cancella anche database e chiavi del cookie**. Solo per ripartire da zero |
| `docker compose config` | Configurazione finale con le variabili sostituite: utile per controllare i `.env` |
| `./scripts/test-api.sh` | Test delle API con Newman, in Docker (`--logged-in` per i preferiti) |

Davanti a ogni comando `docker` serve `sudo`, a meno che il tuo utente sia nel gruppo `docker`.

## 10. Buone pratiche: fatte e da fare

- [x] **Build in due fasi**: le immagini finali contengono solo ciò che serve a eseguire.
- [x] **Cache delle dipendenze**: `.csproj` e `package*.json` copiati prima del codice.
- [x] **`.dockerignore`** per entrambe le build.
- [x] **Segreti solo nei `.env`**, mai nelle immagini o su Git.
- [x] **Backend senza porte pubblicate**; database solo su `127.0.0.1`.
- [x] **Healthcheck** su tutti i servizi e avvio ordinato con `service_healthy`.
- [x] **Migrazioni all'avvio**, prima che `/health` risponda.
- [x] **Volumi con nome** per database e chiavi del cookie.
- [x] **Riavvio automatico** (`restart: unless-stopped`).
- [x] **Intestazioni inoltrate** da nginx e backend configurato per leggerle.
- [x] **Log sull'output standard**: si leggono con `docker compose logs`.
- [ ] **`ASPNETCORE_ENVIRONMENT=Production`** fuori dallo sviluppo: niente OpenAPI pubblico né dettagli degli errori.
- [ ] **Utente non amministratore** nel container del backend (`USER $APP_UID` nel Dockerfile).
- [ ] **Versione di nginx fissata** (`nginx:1.x-alpine` invece di `nginx:alpine`), perché la build di domani dia lo stesso risultato.
- [ ] **Cache e compressione** dei file di Angular in `nginx.conf` (`gzip`, `expires` sui file con hash nel nome).
- [ ] **Porta 5432 non pubblicata** quando DBeaver non serve più.
- [ ] **HTTPS** quando il sito sarà raggiungibile da Internet (sezione 11).
- [ ] **Backup periodici** del database.

## 11. HTTPS

In locale HTTP è sufficiente. Su un server pubblico serve HTTPS, che si attiva **solo su nginx**: il traffico fra
nginx e backend resta HTTP dentro la rete di Docker.

1. Ottenere un certificato per il dominio (per esempio con Let's Encrypt e `certbot`).
2. Montare i file del certificato nel container `frontend` in sola lettura, con un volume in `docker-compose.yaml`.
3. Aggiungere a `nginx.conf` un blocco `server` su `listen 443 ssl;` con i percorsi del certificato, e far
   rispondere quello su 80 con un rimando a HTTPS.
4. Pubblicare anche la porta 443.
5. Aggiungere `https://tuodominio/signin-twitch` ai redirect URL dell'app Twitch.

Il backend non va toccato: grazie a `X-Forwarded-Proto` sa che la richiesta originale era HTTPS, e il cookie
diventa `Secure` da solo.

## 12. Risoluzione dei problemi

| Sintomo | Causa probabile | Soluzione |
|---|---|---|
| `Bind for 0.0.0.0:8080 failed: port is already allocated` (o `5432`) | La porta è occupata da un altro container o programma | `docker ps` per trovarlo, poi `docker stop <nome>`; oppure cambia la porta in `ports:` |
| Dopo un `up` fallito per la porta, `502 Bad Gateway` o `Name or service not known` nei log | Un container è rimasto senza rete | `docker compose down`, poi `docker compose up -d --build --wait` |
| `--wait` fallisce, `backend` resta `unhealthy` | Il backend non si avvia: credenziali IGDB mancanti, database non raggiungibile, migrazione fallita | `docker compose logs backend` |
| "Accedi" non porta a Twitch, o Twitch risponde `redirect_mismatch` | Redirect URL non registrato, o porta diversa da 8080 | Aggiungi `http://localhost:8080/signin-twitch` nella console di Twitch |
| Torni da Twitch su `/?login=failed` | Login annullato, o credenziali Twitch errate | `docker compose logs backend` mostra la causa |
| I giochi non si caricano (`503`) | IGDB non raggiungibile o credenziali rifiutate | `docker compose logs backend` |
| `failed to solve: …dotnet/aspnet:10.0 … connection reset by peer` | Download dell'immagine base interrotto dalla rete | Rilancia la build; se si ripete, `docker pull mcr.microsoft.com/dotnet/aspnet:10.0` |
| Dopo `down -v` il database è vuoto e sei scollegato | `-v` cancella i volumi | Ripristina un backup: `docker compose exec -T db psql -U <POSTGRES_USER> <POSTGRES_DB> < backup.sql` |
| Le modifiche al codice non compaiono | Container avviato con l'immagine vecchia | `docker compose up -d --build --wait` |
