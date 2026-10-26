# Terranova · Gaming Explorer — C# backend + Angular frontend

Progetto full-stack con tre demo:

1. **Hello World** — il server risponde `{ "message": "Hello World" }`.
2. **Somma 2 + 2 server-authoritative** — il client chiede, **il server calcola**.
3. **Gioco casuale da RAWG** — il backend chiama l'API RAWG tenendo **nascosta la chiave**

```
terranova/
├─ backend/     ASP.NET Core 8 (Minimal API)
└─ frontend/    Angular 18 (standalone) — progetto completo, basta npm install
```

## Prerequisiti
- .NET SDK 8.0+  →  `dotnet --version`
- Node.js 18+    →  `node --version`
- Una chiave API RAWG (gratuita): https://rawg.io/apidocs

---

# Backend
su un primo terminale

```bash
cd backend
dotnet user-secrets set "Rawg:ApiKey" "INSERISCILA_QUI"
dotnet run
```

Gira su http://localhost:5000. Lascia questo terminale aperto.

### puoi provare manualmente gli endpoint con:

```bash
curl http://localhost:5000/api/hello          # {"message":"Hello World"}
curl http://localhost:5000/api/sum            # {"a":2,"b":2,"result":4}
curl http://localhost:5000/api/games/random   # {"id":...,"name":"...","backgroundImage":"https://media.rawg.io/..."}
```

![Somma server-authoritative](screenshots/Screenshot_20261027_001941.png)
---

# Frontend
su un secondo terminale
```bash
cd frontend
npm install        # una volta sola, scarica le dipendenze
npm start          # = ng serve, con proxy già configurato
```
Apri http://localhost:4200 e clicca i pulsanti.

Il proxy (`proxy.conf.json`) è già agganciato in `angular.json`, quindi le chiamate a `/api`
vengono inoltrate automaticamente al backend su :5000. Nel frontend scrivi sempre e solo
percorsi relativi tipo `/api/games/random`.

![Gioco casuale](screenshots/Screenshot_20261027_001740.png)


---

## Come gira lo scambio dati
```
Browser (Angular, :4200)
   │  GET /api/games/random
   ▼
Proxy ng serve  ──►  Backend .NET (:5000)
                        │  chiama RAWG con la chiave (lato server)
                        ▼
                     api.rawg.io  ──►  JSON del gioco
Backend restituisce { id, name, backgroundImage }  ──►  Angular mostra l'immagine
```
La chiave RAWG compare **solo** nel passaggio backend→RAWG: nei DevTools del browser non se
ne vede traccia. Questo è il senso di "server-authoritative".

## Endpoint del backend
| Metodo | Rotta                 | Descrizione                                  |
|--------|-----------------------|----------------------------------------------|
| GET    | /api/hello            | messaggio Hello World                        |
| GET    | /api/sum              | calcola 2 + 2 lato server                    |
| POST   | /api/sum              | riceve { a, b }, ma somma il server          |
| GET    | /api/games/random     | un gioco a caso da RAWG (nome + immagine)    |

## Problemi comuni
- **`SSL_ERROR_RX_RECORD_TOO_LONG`** aprendo :5000 nel browser → stai usando `https`. Il
  server è in `http`: scrivi `http://localhost:5000/...`.
- **500 su /api/...** dal frontend → il backend non è acceso. Riavvia `dotnet run`.
- **"Chiave RAWG mancante"** → manca il passo 1a; dopo averla impostata, riavvia `dotnet run`.
- Servono **due processi vivi insieme**: `dotnet run` (:5000) e `npm start` (:4200).
