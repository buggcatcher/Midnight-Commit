# 🎮 MidnightCommit

![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=flat&logo=dotnet&logoColor=white)
![Angular](https://img.shields.io/badge/Angular-21-DD0031?style=flat&logo=angular&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?style=flat&logo=postgresql&logoColor=white)
![NGINX](https://img.shields.io/badge/NGINX-alpine-009639?style=flat&logo=nginx&logoColor=white)
![Docker](https://img.shields.io/badge/Docker_Compose-2496ED?style=flat&logo=docker&logoColor=white)
![IGDB](https://img.shields.io/badge/IGDB-API-9147FF?style=flat&logo=twitch&logoColor=white)

Game Explorer: frontend Angular servito da NGINX, backend ASP.NET Core (Minimal API) che interroga IGDB al posto del browser, PostgreSQL per utenti e preferiti.

<p align="center">
  <a href="screenshots/midnightv2_1.png"><img src="screenshots/midnightv2_1.png" alt="1" width="49%"></a>
  <a href="screenshots/midnightv2_2.png"><img src="screenshots/midnightv2_2.png" alt="2" width="49%"></a>
</p>

## ✨ Features

- 🕹️ **Catalogo da IGDB** - Ricerca per nome, filtri per genere e piattaforma, ordinamento e paginazione.
- 🔥 **Liste in evidenza** - Giochi popolari, più votati e in uscita nella home.
- 📄 **Dettaglio del gioco** - Descrizione, voto, generi, piattaforme e galleria di screenshot con lightbox.
- 🎲 **Mi sento fortunato** - Un gioco scelto a caso fra tutto il catalogo IGDB, non solo fra i più noti.
- 🔐 **Login con Twitch** - OAuth 2.0; la sessione è un cookie `HttpOnly`, `SameSite=Lax`, firmato con chiavi salvate su volume.
- ⭐ **Preferiti** - Salvati su PostgreSQL per utente; aggiunta e rimozione ottimistiche e idempotenti (`PUT` / `DELETE`).
- 🛡️ **Backend come intermediario** - Le credenziali IGDB non arrivano mai al browser; il backend aggiunge cache, rate limit per IP (`429`) ed errori in formato Problem Details.
- 🐳 **Containerizzato** - `db`, `backend` e `frontend` con healthcheck: ogni servizio parte quando quello da cui dipende è pronto.
- 🧪 **Test** - xUnit (backend), Vitest (frontend), Postman/Newman (API end-to-end).

## 🚀 Avvio


Creare i file `.env` come indicato in `.fake_env`.

Da dentro `Midnight-Commit/`:
```bash
sudo docker compose up -d --build --wait && echo "→ http://localhost:8080"
```

## 🧰 Comandi

```bash
sudo systemctl start docker                            # se il demone non già attivo
sudo docker compose up -d --build --wait               # avvio / ricostruzione
sudo docker compose ps                                 # stato e healthcheck
sudo docker compose logs -f backend                    # log del backend
sudo docker compose down                               # stop (i dati restano)
sudo docker compose down -v                            # stop e cancella database e chiavi dei cookie

./scripts/test-api.sh                                  # test delle API con Newman
./scripts/test-api.sh --logged-in                      # anche i preferiti (chiede il cookie di sessione)

sudo docker compose exec db psql -U <POSTGRES_USER> -d <POSTGRES_DB>
    \dt                                                -- lista tabelle
    \d "Favorites"                                     -- colonne di una tabella
    SELECT "Id", "UserName", "DisplayName", "CreatedAt" FROM "Users";
    SELECT * FROM "ExternalLogins";
    SELECT "UserId", "IgdbGameId", "AddedAt" FROM "Favorites" ORDER BY "AddedAt" DESC LIMIT 10;
```

## 🗂️ Struttura

```
backend/     ASP.NET Core 10: API, accesso a IGDB, login, EF Core + migrazioni
frontend/    Angular 21 + configurazione NGINX
tests/api/   collection Postman
scripts/     test-api.sh (Newman in Docker)
docs/        guida all'architettura
.fake_env    modello commentato di tutte le variabili
```
