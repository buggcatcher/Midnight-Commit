# Terranova Gaming Explorer

Progetto full-stack con tre demo:

1. **Hello World** — il server risponde `{ "message": "Hello World" }`.
2. **Somma 2 + 2 server-authoritative** — il client chiede, **il server calcola**.
3. **Gioco casuale da RAWG** — il backend chiama l'API RAWG tenendo **nascosta la chiave**

```
.
├── backend         # ASP.NET Core 8 (Minimal API)
│   ├── appsettings.json
│   ├── backend.csproj
│   ├── bin
│   ├── obj
│   ├── Program.cs
│   └── Properties
├── frontend         # Angular 18 (standalone)
│   ├── angular.json
│   ├── node_modules
│   ├── package.json
│   ├── package-lock.json
│   ├── proxy.conf.json
│   ├── src
│   ├── tsconfig.app.json
│   └── tsconfig.json
├── README.md
└── screenshots
    ├── Screenshot_20261027_001740.png
    └── Screenshot_20261027_001941.png
```

## Prerequisiti
- .NET SDK 8.0+  →  `dotnet --version`
- Node.js 18+    →  `node --version`
- Una chiave API RAWG: https://rawg.io/apidocs

---

# Backend
su un primo terminale

```bash
cd backend
dotnet user-secrets set "Rawg:ApiKey" "INSERISCILA_QUI"
dotnet run         # lo fa girare su http://localhost:5000
```
poi Lascia questo terminale aperto.

### puoi provare manualmente gli endpoint con:

```bash
curl http://localhost:5000/api/hello
curl http://localhost:5000/api/sum
curl http://localhost:5000/api/games/random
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

[![RTFM](https://media.tenor.com/FzMB4ZFQsswAAAAM/rtfm-book.gif)](https://api.rawg.io/docs/)

