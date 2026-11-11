### yo

sul ![sito](https://www.igdb.com/games/free-fire) che espone le api ci sono ancora dati che non abbiamo preso/utilizzato, info su docs/ENDPOINTS.md

![link](https://stackblitz.com/edit/angular-tilt?file=src%2Fapp%2Fapp.component.ts) per fontend component card tilt 

user managment (auth/favorites/profile customization)

vista curva 3d scorrevole 6 anzichè 12

preferiti e utenti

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