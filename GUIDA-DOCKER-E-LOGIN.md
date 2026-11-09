# Guida: Docker, nginx e accesso degli utenti

Come portare MidnightCommit da "due programmi sul mio computer" a un insieme di container dietro nginx,
con PostgreSQL e il login degli utenti tramite Twitch, Google e altri provider esterni.

> **Stato: progetto, non ancora implementato.** Questa guida descrive le scelte e i passi. I file
> `compose.yaml`, i Dockerfile e il codice di autenticazione non sono ancora nel repository; l'ultima sezione
> elenca cosa creare e in che ordine.

## Indice

1. [Il punto di partenza: le porte di oggi](#1-il-punto-di-partenza-le-porte-di-oggi)
2. [I servizi: quanti container servono](#2-i-servizi-quanti-container-servono)
3. [Le porte con Docker](#3-le-porte-con-docker)
4. [Lo schema completo](#4-lo-schema-completo)
5. [La struttura dei file](#5-la-struttura-dei-file)
6. [Ordine di avvio, healthcheck e migrazioni](#6-ordine-di-avvio-healthcheck-e-migrazioni)
7. [Il ruolo di .NET nei container](#7-il-ruolo-di-net-nei-container)
8. [Sviluppo locale e Docker: due modalità](#8-sviluppo-locale-e-docker-due-modalità)
9. [Buone pratiche](#9-buone-pratiche)
10. [Adattamenti necessari al backend](#10-adattamenti-necessari-al-backend)
11. [Accesso con Twitch](#11-accesso-con-twitch)
12. [Più provider: Google, GitHub, Discord, 42…](#12-più-provider-google-github-discord-42)
13. [Login dietro Docker e nginx](#13-login-dietro-docker-e-nginx)
14. [Lato Angular](#14-lato-angular)
15. [Prossimi passi](#15-prossimi-passi)
16. [Glossario](#16-glossario)

---

## 1. Il punto di partenza: le porte di oggi

In sviluppo il progetto usa due porte:

| Porta | Chi la usa | Da dove viene |
|---|---|---|
| **4200** | `ng serve`, il server di sviluppo di Angular | Porta predefinita di Angular CLI |
| **5000** | il backend avviato con `dotnet run` | `applicationUrl` in `backend/src/MidnightCommit.Api/Properties/launchSettings.json` |

Il frontend chiama sempre `/api/v1/...` senza porta: in sviluppo è `frontend/proxy.conf.json` a inoltrare le
chiamate a `localhost:5000`. Questo dettaglio permette di usare **lo stesso codice Angular** anche con Docker.

---

## 2. I servizi: quanti container servono

L'idea iniziale era di 4 servizi (db, front, back, nginx). È corretta per lo **sviluppo**, mentre in
**produzione** il frontend non ha bisogno di un container proprio: compilato, Angular è solo un insieme di file
statici (HTML, JavaScript, CSS) e non serve un programma che "giri".

| Servizio | In sviluppo | In produzione |
|---|---|---|
| **db** (PostgreSQL) | container | container |
| **back** (ASP.NET Core) | container | container |
| **front** (Angular) | container con `ng serve`, che ricompila e ricarica la pagina a ogni modifica | **nessun container**: Angular si compila durante la costruzione dell'immagine di nginx |
| **nginx** | facoltativo | container: serve i file di Angular e inoltra `/api` al backend |

La pratica standard è un **Dockerfile a due fasi per nginx**: una fase con Node installa le dipendenze e
lancia `ng build`; la fase finale, con nginx, copia solo la cartella `dist` prodotta. Node, `node_modules` e i
sorgenti non arrivano nell'immagine finale.

---

## 3. Le porte con Docker

Due concetti da distinguere:

- **porta pubblicata** (`ports:` in compose): raggiungibile dal computer che ospita Docker e, se il firewall lo
  permette, da Internet;
- **porta interna**: raggiungibile solo dagli altri container, attraverso la rete privata che compose crea da solo.

| Servizio | Porta interna | Pubblicata? | Prima (sviluppo) |
|---|---|---|---|
| **nginx** | 80, 443 | **Sì, solo lui**: 80 (reindirizza a HTTPS) e 443 | — |
| **back** | 8080 | No: lo raggiunge solo nginx, all'indirizzo `http://back:8080` | 5000 |
| **db** | 5432 | No: lo raggiunge solo il backend, all'indirizzo `db:5432` | — |
| ~~front~~ | — | Non esiste in produzione | 4200 |

Dentro la rete di compose ogni servizio si raggiunge **con il suo nome** (`back`, `db`): Docker risolve il nome
da solo.

**Le porte esposte sono quindi una o due, non tre.** In sviluppo si può pubblicare anche la porta del database
per aprirlo con un client come DBeaver, ma solo su `127.0.0.1:5432`, cioè visibile dal proprio computer e non
dalla rete. In produzione database e backend non devono avere porte pubbliche: è la prima difesa.

---

## 4. Lo schema completo

In alto la fase di build (si compila una volta), in basso i container in esecuzione.

```mermaid
flowchart TB
  subgraph build["docker compose build · si compila una volta"]
    nb["Node: ng build<br/>file statici di Angular"]
    sdk["SDK .NET: dotnet publish<br/>backend compilato"]
  end
  env["backend/.env<br/>segreti, fuori da Git"]
  browser["Browser · Internet"]
  subgraph rete["docker compose up · rete interna"]
    nginx["nginx<br/>/ → file Angular<br/>/api → back:8080<br/>parte per 3°"]
    back["back · ASP.NET Core<br/>porta 8080 · parte per 2°"]
    db[("db · PostgreSQL<br/>porta 5432 · parte per 1°")]
    vol[("volume pgdata")]
  end
  nb --> nginx
  sdk --> back
  env -.-> back
  env -.-> db
  browser -- "80 · 443" --> nginx
  nginx --> back
  back --> db
  db --- vol
```

- Solo **nginx** è raggiungibile da fuori.
- **back** e **db** parlano solo nella rete interna.
- Il file **`backend/.env`** passa i segreti a back e db; i dati di PostgreSQL vivono sul **volume** `pgdata`, quindi
  sopravvivono alla cancellazione del container.

---

## 5. La struttura dei file

```
midnightcommit/
├─ compose.yaml               servizi, reti, volumi, ordine di avvio
├─ compose.override.yaml      solo sviluppo: porte aperte, ng serve
├─ backend/
│  ├─ .env                    segreti (già esistente, fuori da Git)
│  ├─ .env.template           modello versionato (già esistente)
│  ├─ Dockerfile              sdk → dotnet publish → aspnet
│  └─ .dockerignore
├─ frontend/
│  ├─ Dockerfile              node → ng build → nginx
│  ├─ nginx.conf              statici + proxy verso back
│  └─ .dockerignore
└─ docs/
```

- Compose riusa il file dei segreti che esiste già: `env_file: backend/.env`. Al template vanno aggiunte le
  variabili nuove, per esempio quelle di PostgreSQL e la stringa di connessione `ConnectionStrings__Default`.
- Il file si chiama preferibilmente **`compose.yaml`**; il nome `docker-compose.yaml` funziona ancora.
- Il comando è **`docker compose`** (con lo spazio), non il vecchio `docker-compose`.
- Il Dockerfile di nginx può stare in `frontend/` (nginx "appartiene" al sito) oppure in una cartella `nginx/`
  separata: in quel caso deve poter leggere anche i sorgenti di Angular.

---

## 6. Ordine di avvio, healthcheck e migrazioni

L'ordine logico è **db → back → nginx**. Compose però avvia tutto insieme, salvo indicazioni diverse. Gli
strumenti per imporre l'ordine sono due, da usare insieme:

1. **`depends_on`**: `back` dipende da `db`, `nginx` dipende da `back`.
2. **`healthcheck` + `condition: service_healthy`**: senza la condizione compose aspetta solo che il container sia
   *partito*, non che sia *pronto*. PostgreSQL impiega qualche secondo ad accettare connessioni.
   - healthcheck del database: `pg_isready`;
   - healthcheck del backend: il nostro `GET /health`.

C'è poi il passaggio delle **migrazioni** (creazione e aggiornamento delle tabelle): vanno eseguite dopo che il
db è pronto e prima che il backend serva richieste. Due modi:

| Modo | Quando sceglierlo |
|---|---|
| All'avvio del backend | Semplice: va bene per questo progetto |
| Servizio `migrate` separato, che gira una volta e termina | Più pulito con più istanze del backend |

Sequenza completa: **db pronto → migrazioni → back pronto → nginx**.

---

## 7. Il ruolo di .NET nei container

**Sul server .NET non va installato**: vive dentro le immagini.

| Momento | Cosa succede | Immagine |
|---|---|---|
| Costruzione (`docker compose build`) | `dotnet restore` scarica i pacchetti NuGet, `dotnet publish` compila il backend | `mcr.microsoft.com/dotnet/sdk`: pesante, solo per compilare |
| Esecuzione (`docker compose up`) | Si avvia la DLL compilata; il server web interno di .NET (Kestrel) ascolta su 8080 | `mcr.microsoft.com/dotnet/aspnet`: solo il runtime, molto più leggera |

Dentro il container .NET:

- **Fa girare l'API.** Kestrel riceve le richieste da nginx: nginx è il "portiere" verso Internet, Kestrel il
  server applicativo dietro di lui.
- **Legge la configurazione dalle variabili d'ambiente**, passate da compose con `env_file: backend/.env`: le chiavi
  IGDB (`Igdb__ClientId`, `Igdb__ClientSecret`) e la stringa di connessione al database
  (`ConnectionStrings__Default`, con `Host=db`). Il nostro caricatore del `.env`
  (`Infrastructure/Configuration/DotEnv.cs`) nel container non trova nessun file e non fa nulla, perché le
  variabili sono già impostate: è previsto così.
- **Gestisce il database con EF Core**: le tabelle si descrivono in C# e si creano con le migrazioni.

**Perché 5000 diventa 8080.** `launchSettings.json` viene letto solo da `dotnet run` e da Visual Studio, non
quando il container avvia la DLL compilata. Nel container la porta la decide la variabile
`ASPNETCORE_HTTP_PORTS`, che nelle immagini ufficiali vale già 8080. Le stesse immagini usano già un utente non
amministratore chiamato `app`: conviene non cambiare nessuna delle due impostazioni.

---

## 8. Sviluppo locale e Docker: due modalità

Le due modalità convivono:

| Modalità | Come si avvia | Porte |
|---|---|---|
| **Locale**, come oggi | `dotnet run` + `npm start` | 5000 e 4200 |
| **Docker** | `docker compose up` | 80 e 443 (più 5432 su `127.0.0.1`, solo in sviluppo) |

Si può continuare a sviluppare in locale e usare Docker per provare o pubblicare la versione finale.

**Un tranello se si porta in Docker anche lo sviluppo** (container `front` con `ng serve`): dentro un container
`localhost` indica il container stesso, non il computer. In quel caso il proxy di Angular deve puntare a
`http://back:8080`, non a `http://localhost:5000`. Si gestisce con un file proxy dedicato a Docker o con una
variabile.

**Il CORS diventa inutile.** In `appsettings.json` il CORS ammette `http://localhost:4200`: serve solo in
sviluppo. Dietro nginx frontend e API hanno la stessa origine.

---

## 9. Buone pratiche

### Immagini
- [ ] **Build in due fasi** per back e nginx: le immagini finali contengono solo ciò che serve a eseguire.
- [ ] **`.dockerignore`** in ogni cartella: esclude `bin/`, `obj/`, `node_modules/`, `.env`, `.git`. Build più
      veloci e nessun segreto nelle immagini.
- [ ] **Versioni fissate** delle immagini base (una versione precisa, non `latest`): la build di domani dà lo
      stesso risultato di quella di oggi.
- [ ] **Prima i file delle dipendenze, poi il codice** (`.csproj` e `package-lock.json` prima dei sorgenti):
      Docker riusa la cache e non riscarica tutto a ogni modifica.
- [ ] **Utente non amministratore** nei container.

### Configurazione e segreti
- [ ] **Segreti solo in `backend/.env`**, letto da compose, mai nelle immagini o nei Dockerfile. Il file resta
      fuori da Git; nel repository c'è `backend/.env.template` con i valori vuoti.
- [ ] **Stesse immagini per sviluppo e produzione**: le differenze vanno in `compose.override.yaml` (sviluppo)
      o in un `compose.prod.yaml`.

### Dati
- [ ] **Volume con nome per PostgreSQL**: senza volume, cancellando il container si perde il database.
- [ ] **Volume per le chiavi di protezione di .NET**: firmano i cookie di login; senza volume si rigenerano a
      ogni riavvio e gli utenti risultano scollegati.
- [ ] **Backup periodico** del database con `pg_dump`.

### Affidabilità
- [ ] **`restart: unless-stopped`**: i container ripartono da soli dopo un crash o un riavvio del server.
- [ ] **Healthcheck su tutti i servizi.** L'immagine `aspnet` non contiene `curl`: per il healthcheck del
      backend va installato nell'immagine, oppure il controllo va fatto in un altro modo.
- [ ] **Log sullo standard output**, niente file di log nei container: si leggono con `docker compose logs`.

### Rete e sicurezza
- [ ] **Porte pubbliche solo su nginx**; HTTPS su nginx con i certificati montati in sola lettura.
- [ ] **In nginx, `try_files` che rimanda a `index.html`**: ricaricare `/games/1942` non deve dare 404, perché le
      rotte di Angular esistono solo nel browser.

---

## 10. Adattamenti necessari al backend

Dietro un proxy il backend si comporta diversamente. Quattro modifiche da fare:

| Problema | Perché | Soluzione |
|---|---|---|
| Il limite di 120 richieste al minuto per IP diventa un limite unico per tutti | Il backend vede l'IP di nginx, non quello dell'utente | `UseForwardedHeaders`, per leggere `X-Forwarded-For` impostato da nginx |
| Il backend crede di essere in HTTP | HTTPS termina su nginx | Stesso middleware, con `X-Forwarded-Proto` |
| Dopo ogni riavvio gli utenti risultano scollegati | Le chiavi che proteggono i cookie vengono rigenerate | Salvarle su un volume o nel database (Data Protection) |
| L'app non risponde nel container | Oggi ascolta su `localhost:5000` | Ascolto su `0.0.0.0:8080` (predefinito nelle immagini ufficiali) |

---

## 11. Accesso con Twitch

### Il principio

**L'utente non dà mai la password a noi.** La dà a Twitch, e Twitch comunica al backend: "questa persona è
l'utente Twitch numero 12345, con questo nome ed eventualmente questa email". Il protocollo è
**OpenID Connect**, costruito sopra OAuth 2.0; il flusso è l'**authorization code flow**, quello indicato da
Twitch per le applicazioni con un server in grado di custodire il Client Secret.

### Il flusso

```mermaid
sequenceDiagram
  participant B as Browser (Angular)
  participant API as Backend (.NET)
  participant T as Twitch
  B->>API: 1. GET /api/v1/auth/login/twitch
  API-->>B: 2. redirect a id.twitch.tv/oauth2/authorize
  B->>T: 3. login e consenso
  T-->>API: 4. redirect a /signin-twitch con il code (passando dal browser)
  API->>T: 5. code + Client Secret (da server a server)
  T-->>API: 6. id, nome, avatar, email
  API->>API: 7. trova o crea l'utente in PostgreSQL
  API-->>B: 8. cookie di sessione e ritorno all'app
```

1. **Il clic.** Il pulsante in Angular è un normale link verso `/api/v1/auth/login/twitch`. Non è una chiamata
   HTTP fatta da Angular, perché l'intera pagina deve spostarsi su Twitch.
2. **Il rimando a Twitch.** Il backend risponde con un *redirect* verso `id.twitch.tv/oauth2/authorize`, con il
   Client ID, l'indirizzo di ritorno e un valore casuale anti-falsificazione (`state`).
3. **Il login.** L'utente entra su Twitch e accetta di condividere il profilo; se è già collegato basta un clic.
4. **Il ritorno.** Twitch rimanda il browser al backend (`/signin-twitch`) con un **codice monouso**.
5. **Lo scambio.** Il backend scambia il codice con Twitch **usando il Client Secret**: avviene da server a
   server, quindi il segreto non passa mai dal browser.
6. **L'identità.** Twitch restituisce un id stabile (`sub`), il nome, l'avatar ed eventualmente l'email.
7. **L'utente nel database.** Il backend cerca in PostgreSQL un utente collegato a "Twitch 12345"; se non esiste
   lo crea.
8. **La sessione.** Il backend imposta un **cookie di sessione HttpOnly** e rimanda all'app. Angular chiama
   `GET /api/v1/auth/me` per sapere chi è collegato.

In ASP.NET Core i passi da 2 a 6 li gestisce il pacchetto `AspNet.Security.OAuth.Twitch`; il passo 7 lo gestisce
ASP.NET Core Identity. Da scrivere restano soprattutto la configurazione e le rotte `/auth/login/{provider}`,
`/auth/me` e `/auth/logout`.

### Configurazione su Twitch

- **La stessa app usata per IGDB va bene.** Una sola app Twitch supporta sia il flusso attuale per IGDB (senza
  utente) sia quello con l'utente: stesso Client ID, stesso Client Secret.
- **Indirizzi di ritorno ("OAuth Redirect URLs")** da aggiungere nella
  [Twitch Developer Console](https://dev.twitch.tv/console/apps):
  - sviluppo: `http://localhost:5000/signin-twitch`
  - produzione: `https://<dominio>/signin-twitch`

  Twitch accetta solo indirizzi registrati, carattere per carattere.
- **Scope**: `openid` e `user:read:email`.
- **L'email è facoltativa.** Nel token di OpenID Connect l'email arriva solo se richiesta esplicitamente come
  *claim*; il pacchetto .NET la legge dal profilo Twitch, ma non va data per garantita. L'**id Twitch** è l'unico
  dato su cui contare.

---

## 12. Più provider: Google, GitHub, Discord, 42…

Si possono aggiungere altri provider: ASP.NET Core Identity è pensato perché **un utente abbia più login
esterni**. Ogni provider aggiunge un blocco di configurazione e un pulsante.

| Provider | Pacchetto per ASP.NET Core | Note |
|---|---|---|
| **Twitch** | `AspNet.Security.OAuth.Twitch` (aspnet-contrib) | Stessa app di IGDB |
| **Google** | `Microsoft.AspNetCore.Authentication.Google` (ufficiale Microsoft) | App da creare su Google Cloud Console; email verificata |
| **Microsoft, Facebook, X** | Pacchetti ufficiali Microsoft | — |
| **GitHub, Discord, Apple, Battle.net…** | Raccolta [aspnet-contrib](https://github.com/aspnet-contrib/AspNet.Security.OAuth.Providers) | — |
| **Steam** | Raccolta aspnet-contrib "OpenId" | Protocollo più vecchio (OpenID 2.0): restituisce **solo** lo SteamID, senza nome né email. Utile per collegare l'account Steam vero |
| **42 (intra)** | Pacchetto pronto da verificare | Si può usare il gestore OAuth generico di ASP.NET Core (`AddOAuth`) con gli indirizzi di autorizzazione e token dell'intra |

In alternativa ad aspnet-contrib esiste **OpenIddict**, con più provider e più flussi supportati; per questo
progetto aspnet-contrib è più semplice.

### Come si memorizza

Identity crea da solo questa struttura in PostgreSQL:

```
AspNetUsers        Id, UserName, Email, ...              ← la persona (una riga)
AspNetUserLogins   LoginProvider, ProviderKey, UserId
                   "Twitch", "12345",  → utente 7
                   "Google", "1088…",  → utente 7        ← stessa persona, due modi di entrare
```

Le tabelle dell'applicazione (libreria, wishlist, voti) si collegano all'utente (`Id`), non al provider: chi entra
con Twitch o con Google ritrova gli stessi dati. I giochi restano su IGDB; nel database si salva solo
`igdb_game_id`.

```
library_entries  user_id, igdb_game_id, status (want/playing/played/dropped), hours, updated_at
wishlist         user_id, igdb_game_id, added_at
ratings          user_id, igdb_game_id, score, review_text, created_at
```

### Collegare gli account

Se una persona entra la prima volta con Twitch e poi con Google, va riconosciuta come la stessa persona:

| Approccio | Pro | Contro |
|---|---|---|
| **Collegamento manuale** dal profilo ("Collega Google") | Sicuro: l'utente è già autenticato | Un passaggio in più per l'utente |
| Collegamento automatico per email | Comodo | Rischioso se un provider restituisce email non verificate: qualcuno potrebbe impossessarsi di un account. Solo con email verificate e con conferma |
| Account separati | Il più semplice da costruire | L'utente si ritrova con due profili |

**Scelta consigliata: collegamento manuale.**

---

## 13. Login dietro Docker e nginx

- **Indirizzi di ritorno pubblici.** Devono essere quelli di nginx (`https://<dominio>/signin-twitch`), e nginx
  deve inoltrare al backend anche `/signin-*`, oltre a `/api`.
- **HTTPS riconosciuto.** Il backend deve sapere di essere dietro HTTPS (`UseForwardedHeaders`). Altrimenti
  costruisce l'indirizzo di ritorno con `http://` e Twitch lo rifiuta perché non coincide con quello registrato. È
  l'errore più comune in questa configurazione.
- **Chiavi dei cookie persistenti**, su un volume (sezione 10).
- **In sviluppo** anche `proxy.conf.json` deve inoltrare `/signin-*` al backend.

### Sessione: cookie o token

Con nginx davanti e un solo dominio, la scelta più semplice e sicura è il **cookie di sessione HttpOnly**
(`SameSite=Lax`, solo HTTPS):

- il JavaScript non può leggerlo, quindi un attacco XSS non può rubarlo;
- Angular non deve gestire token: basta `withCredentials` nelle chiamate.

I token JWT nel `localStorage` hanno senso solo se la stessa API deve servire anche app mobili o altri client.

---

## 14. Lato Angular

| Elemento | Ruolo |
|---|---|
| Pagina di login | Solo pulsanti-link (`Accedi con Twitch`, `Accedi con Google`…) verso `/api/v1/auth/login/{provider}`. Nessun segreto e nessuna libreria OAuth nel frontend |
| `AuthService` | Un signal `user`, riempito chiamando `/api/v1/auth/me` all'avvio |
| Route guard | Protegge le pagine riservate (libreria, wishlist, profilo) |
| Interceptor | Gestisce il `401` (sessione scaduta) riportando al login |
| Logout | `POST /api/v1/auth/logout`, che cancella il cookie |

---

## 15. Prossimi passi

Ordine consigliato, dal più semplice da verificare al più delicato.

**Fase A · Containerizzare l'esistente**
- [ ] `backend/Dockerfile` a due fasi e `.dockerignore`
- [ ] `frontend/Dockerfile` (Node → nginx), `nginx.conf` con `try_files` e proxy di `/api` e `/signin-*`
- [ ] `compose.yaml` con `back` e `nginx`, che legge `backend/.env`
- [ ] `UseForwardedHeaders` nel backend
- [ ] Prova: `docker compose up --build`, poi `http://localhost`

**Fase B · Database**
- [ ] Servizio `db` (PostgreSQL) con volume, healthcheck `pg_isready`, `depends_on` con `service_healthy`
- [ ] EF Core con il provider Npgsql, stringa di connessione da variabile d'ambiente
- [ ] Prima migrazione e strategia di applicazione (all'avvio o servizio `migrate`)
- [ ] Volume per le chiavi di Data Protection

**Fase C · Login con Twitch**
- [ ] ASP.NET Core Identity sulle tabelle in PostgreSQL
- [ ] `AspNet.Security.OAuth.Twitch`, redirect URL registrati nella Twitch Developer Console
- [ ] Rotte `/api/v1/auth/login/{provider}`, `/api/v1/auth/me`, `/api/v1/auth/logout`
- [ ] Angular: pagina di login, `AuthService`, guard, interceptor

**Fase D · Funzioni per gli utenti e altri provider**
- [ ] Tabelle `library_entries`, `wishlist`, `ratings` e relativi endpoint
- [ ] Google (pacchetto ufficiale) ed eventualmente 42 o Steam
- [ ] Collegamento manuale degli account dal profilo

**Fase E · Produzione**
- [ ] HTTPS su nginx (certificati Let's Encrypt, o solo HTTP in locale)
- [ ] Backup periodico del database
- [ ] `restart: unless-stopped` e controllo dei log

---

## 16. Glossario

| Termine | Significato |
|---|---|
| **Immagine** | Il "pacchetto" pronto di un'applicazione: sistema minimo, programma e dipendenze. Si costruisce con un Dockerfile |
| **Container** | Un'immagine in esecuzione. Si può cancellare e ricreare: i dati da conservare vanno nei volumi |
| **Volume** | Spazio su disco gestito da Docker che sopravvive ai container |
| **Build a due fasi** | Dockerfile che compila in un'immagine pesante e copia solo il risultato in una leggera |
| **Healthcheck** | Comando che Docker esegue per sapere se un servizio è pronto, non solo avviato |
| **Reverse proxy** | Server (nginx) che riceve le richieste dall'esterno e le inoltra ai servizi interni |
| **Kestrel** | Il server web integrato in ASP.NET Core |
| **Migrazione** | File versionato che descrive un cambiamento dello schema del database |
| **OAuth 2.0** | Protocollo con cui un'app ottiene da un servizio (Twitch, Google) il permesso di agire per conto dell'utente |
| **OpenID Connect** | Estensione di OAuth 2.0 che aggiunge l'identità: chi è l'utente |
| **Authorization code flow** | Il flusso in cui il browser porta solo un codice monouso, e il server lo scambia con il segreto |
| **Claim** | Un'informazione sull'utente contenuta in un token (id, nome, email) |
| **Cookie HttpOnly** | Cookie che il JavaScript della pagina non può leggere: protegge la sessione dagli attacchi XSS |
| **Data Protection** | Il sistema di .NET che firma e cifra i cookie; le sue chiavi vanno conservate tra un riavvio e l'altro |

---

**Fonti**

- Twitch, [Getting OAuth Access Tokens · OIDC](https://dev.twitch.tv/docs/authentication/getting-tokens-oidc/)
- [AspNet.Security.OAuth.Providers](https://github.com/aspnet-contrib/AspNet.Security.OAuth.Providers) (aspnet-contrib)
- Microsoft, [Immagini container di .NET](https://mcr.microsoft.com/en-us/catalog?search=dotnet)
- Docker, [Docker Compose](https://docs.docker.com/compose/)
