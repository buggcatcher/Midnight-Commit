### yo
### 
### come avviare:
### 

sudo docker compose up -d --build --wait \                                                                                                                                            
  && echo "Vai al sito: http://localhost:8080"

### check servizi
sudo docker compose ps --format "table {{.Service}}\t{{.Status}}" 



sul ![sito](https://www.igdb.com/games/free-fire) che espone le api ci sono ancora dati che non abbiamo preso/utilizzato, info su docs/ENDPOINTS.md

![link](https://stackblitz.com/edit/angular-tilt?file=src%2Fapp%2Fapp.component.ts) per fontend component card tilt 

i'm feeling lucky button

[![RTFM](https://c.tenor.com/c4pymJx5vB8AAAAC/tenor.gif)](https://infocorner.neocities.org/README)

PER C4P0:
Ho aggiunto un file nel tuo src/app/core/models chiamato auth-user.models.ts dove c'e la struttura per i dati del user. Per utilizzarlo importalo come:
import { AuthUser } from 'src/app/core/models/auth-user.model';
se non funziona modifica il path
poi per utilizzarlo claude dice:
How it’s used

An interface in TypeScript only exists at compile time. It produces no JavaScript and doesn’t validate anything at runtime. It just tells TypeScript, and your editor, what shape the data has, so you get autocomplete and errors if you mistype a field. For example, in the auth service:

ts
this.http.get<AuthUser>('/api/v1/auth/me')

The <AuthUser> says “the response will look like this”. The real data still comes from the backend, so the interface must match the DTO your C# endpoint returns. Names are camelCase on the frontend because ASP.NET serializes Username as username in JSON by default.

buona fortuna :)


# COME FAR FUNZIONARE USER:
1. cp .env.example .env (il file dove c'e user, db e password). Scegli la tua password e username e poi:
2. cd backend/src/MidnightCommit.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=midnightcommit;Username=midnight;Password=THE_PASSWORD"
con questi commandi (ovviamente cambia THE_PASSWORD col tuo password) salvi il tuo user nei segreti

i terminal:
## 1. Database
sudo docker compose up -d db

## 2. Backend with hot reload (applies migrations on start if you added Migrate())
cd backend/src/MidnightCommit.Api
dotnet watch run

## 3. Frontend
cd frontend
npm start

## 4. Full stack
sudo docker compose up --build

poi apri http://localhost:8080


# Database commands

## After changing entities: create a migration, then restart the backend (or run update)
cd backend/src/MidnightCommit.Api
dotnet ef migrations add WhatChanged
dotnet ef database update

## Look inside the database
sudo docker compose exec db psql -U midnight -d midnightcommit -c '\dt'

## Wipe the database and start fresh (deletes all data)
sudo docker compose down -v
sudo docker compose up -d db

Rules:

.env and backend/.env are never committed. Only the .example and .template files are.
Always commit the Migrations/ folder. If two people create a migration at the same time, one must dotnet ef migrations remove and recreate it after pulling.
password authentication failed means the volume holds an old password: run down -v.

# LOGIN CON TWITCH E PREFERITI

1. Su https://dev.twitch.tv/console/apps apri l'app che usi già per IGDB → **Manage** → **OAuth Redirect URLs** e aggiungi:
   - `http://localhost:4200/signin-twitch` (sviluppo: `npm start` + `dotnet watch run`)
   - `http://localhost:8080/signin-twitch` (docker compose)
2. Nient'altro da configurare: il login usa le stesse `Igdb__ClientId` / `Igdb__ClientSecret` di `backend/.env`.
   Per usare un'altra app Twitch: `Auth__Twitch__ClientId` e `Auth__Twitch__ClientSecret` (vedi `.fake_env`).
3. La migrazione `AddExternalLogins` viene applicata all'avvio del backend. Per controllare che il modello
   e le migrazioni coincidano: `cd backend/src/MidnightCommit.Api && dotnet ef migrations has-pending-model-changes`.

Endpoint nuovi (tutti sotto `/api/v1`):

| Metodo | Percorso | Cosa fa |
|---|---|---|
| GET | `/auth/login/twitch?returnUrl=/games/1942` | Avvia il login (redirect a Twitch), poi torna a `returnUrl` |
| GET | `/auth/me` | Utente collegato, o 401 |
| POST | `/auth/logout` | Chiude la sessione (204) |
| GET | `/favorites` | Schede dei giochi preferiti, dal più recente (401 senza login) |
| GET | `/favorites/ids` | Solo gli id dei preferiti |
| PUT | `/favorites/{gameId}` | Aggiunge (204; 404 se il gioco non esiste su IGDB) |
| DELETE | `/favorites/{gameId}` | Rimuove (204) |

Il login con email e password non c'è ancora: lo schema è pronto (`Email` e `PasswordHash` facoltativi in `Users`).


# TEST DELLE API (POSTMAN)

Con il progetto avviato (`docker compose up -d`):

```bash
scripts/test-api.sh               # test automatici delle API (Newman in Docker)
scripts/test-api.sh --logged-in   # anche i preferiti, con il cookie di sessione del browser
```

La collection si importa anche in Postman: dettagli in [tests/api/README.md](tests/api/README.md).
