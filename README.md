# IT Helpdesk & Asset Ticketing System

[![CI](https://github.com/grilloandrea/IT-Helpdesk/actions/workflows/ci.yml/badge.svg)](https://github.com/grilloandrea/IT-Helpdesk/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-18-4169E1)
![License](https://img.shields.io/badge/license-MIT-green)

Progetto portfolio in **C# / ASP.NET Core 10 (LTS)** che implementa un helpdesk aziendale con gestione ticket, inventario hardware, autenticazione a ruoli e un Worker Service per le attività asincrone.

L'obiettivo didattico è mostrare una **Clean Architecture** reale con **CQRS + MediatR**, **ASP.NET Core Identity + JWT**, **EF Core + PostgreSQL** e un **Background Service** .NET, usando solo strumenti gratuiti.

---

## Anteprima

![Swagger: tutti gli endpoint](docs/swagger-overview.png)

![Swagger: GET /api/tickets eseguito con JWT](docs/swagger-tickets.png)

---

## Architettura

```mermaid
flowchart TD
    WEB[Helpdesk.Web Blazor WASM] -->|HTTP + JWT| API[Helpdesk.Api]
    CLIENT[Swagger / curl] --> API
    API --> APP[Helpdesk.Application]
    API --> INF[Helpdesk.Infrastructure]
    WORKER[Helpdesk.Worker] --> APP
    WORKER --> INF
    APP --> DOM[Helpdesk.Domain]
    INF --> APP
    INF --> DB[(PostgreSQL)]
    WORKER -->|email riepilogo| LOG[Console / SMTP]

    subgraph Clean Architecture
        DOM
        APP
        INF
        API
        WORKER
        WEB
    end
```

Regola delle dipendenze: **Domain** non dipende da nessuno; **Application** dipende solo da Domain; **Infrastructure** implementa le interfacce di Application; **Api** e **Worker** sono composition root; **Web** consuma solo l'API HTTP e non referenzia Application, Domain o Infrastructure.

```text
IT-Helpdesk/
├── src/
│   ├── Helpdesk.Domain/           # Entità, enum, regole di business, eccezioni
│   ├── Helpdesk.Application/      # CQRS (MediatR), DTO, validatori, audit, interfacce
│   ├── Helpdesk.Infrastructure/   # EF Core, PostgreSQL, Identity, JWT, email, storage allegati, seed
│   ├── Helpdesk.Api/              # Web API, controller, middleware, Swagger
│   ├── Helpdesk.Web/              # Blazor WebAssembly: ticket, asset, dashboard, audit e utenti
│   └── Helpdesk.Worker/           # Background Service (email + auto-chiusura)
├── tests/
│   ├── Helpdesk.UnitTests/         # xUnit: dominio, validatori, handler, Worker
│   ├── Helpdesk.WebTests/          # xUnit + bUnit: componenti Blazor e sessione
│   ├── Helpdesk.IntegrationTests/  # xUnit + PostgreSQL: API end-to-end
│   └── Helpdesk.E2ETests/          # Playwright: scenari browser per ruolo (fuori soluzione, in CI)
├── ITHelpdesk.sln
└── README.md
```

---

## Stack 100% gratuito

| Componente | Scelta | Perché |
|---|---|---|
| Runtime | **.NET 10 LTS** | Supporto a lungo termine, gratuito, multipiattaforma |
| Web | ASP.NET Core Web API | Incluso nell'SDK |
| CQRS | **MediatR 12.4.1** | Versione con licenza Apache 2.0, fissata per evitare il cambio di licenza delle versioni successive |
| Validazione | FluentValidation 11 | Open source, MIT/Apache |
| ORM | EF Core 10 + Npgsql | Open source |
| Database | **PostgreSQL 18** | Open source, senza limiti "Express", standard enterprise |
| Sicurezza | ASP.NET Core Identity + JWT | Inclusi nel framework |
| Frontend | Blazor WebAssembly .NET 10 | Incluso nell'SDK, senza librerie UI a pagamento |
| Email | MailKit (SMTP) + provider Console | Open source; Console è il default per sviluppo e test |
| Documentazione API | Swashbuckle / Swagger UI | Open source |
| Test | xUnit + Moq + bUnit + Microsoft.Playwright | Open source |
| IDE | Visual Studio 2022 Community | Gratuito per uso individuale |

> **Perché PostgreSQL e non SQLite/SQL Server Express?**
> SQLite è perfetto per iniziare ma è file-based e ha concorrenza limitata. SQL Server Express è gratuito ma con limiti (10 GB) ed è Windows-centric. PostgreSQL è un database client-server completo, senza limiti artificiali, molto richiesto nel mondo del lavoro e perfetto per un portfolio.

---

## Prerequisiti

- .NET SDK 10 (o superiore)
- PostgreSQL 18 in esecuzione su `localhost:5432`
- `dotnet-ef` installato: `dotnet tool install --global dotnet-ef`
- (Opzionale, solo per i test E2E) Chromium Playwright, installato con lo script dedicato
- (Opzionale) Visual Studio 2022 / VS Code
- Nessun Docker locale richiesto: la CI usa i service container di GitHub Actions solo per PostgreSQL 18

### Clona e ripristina

Tutti i comandi della guida si eseguono dalla root del repository:

```powershell
git clone https://github.com/grilloandrea/IT-Helpdesk.git
cd IT-Helpdesk
dotnet restore ITHelpdesk.sln
```

---

## Configurazione database

Crea un utente applicativo dedicato e il database (da `psql` o pgAdmin):

```sql
CREATE ROLE helpdesk_app LOGIN PASSWORD 'ScegliUnaPasswordSicura!';
CREATE DATABASE helpdesk OWNER helpdesk_app;
```

Poi salva la connection string nei **user-secrets** (non finisce su Git):

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=helpdesk;Username=helpdesk_app;Password=ScegliUnaPasswordSicura!" --project src/Helpdesk.Api
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=helpdesk;Username=helpdesk_app;Password=ScegliUnaPasswordSicura!" --project src/Helpdesk.Worker
```

In alternativa puoi modificare `appsettings.json` (sconsigliato per un repository pubblico).

Per controllare la connection string salvata localmente:

```powershell
dotnet user-secrets list --project src/Helpdesk.Api
```

Le migrazioni e il seed sono controllati da `Database:ApplyMigrationsOnStartup` e
`Database:SeedDemoData` (default `true` in locale). In produzione il seed va disattivato e
si usa `Database:BootstrapAdmin` per creare un solo Admin. Con il seed demo disattivato non
esistono utenti demo: un visitatore può registrarsi autonomamente dalla pagina pubblica
`/register` e ottenere un account `UtenteBase`. In alternativa:

```powershell
dotnet ef database update --project src/Helpdesk.Infrastructure
```

---

## Avvio

Avvia API e frontend in due terminali separati.

API (Swagger su <http://localhost:5253/swagger>):

```powershell
dotnet run --project src/Helpdesk.Api --launch-profile http
```

Frontend Blazor WebAssembly (<http://localhost:5254>):

```powershell
dotnet run --project src/Helpdesk.Web --launch-profile http
```

Worker (in un terzo terminale, opzionale):

```powershell
dotnet run --project src/Helpdesk.Worker
# oppure un singolo ciclo ed esce:
dotnet run --project src/Helpdesk.Worker -- --run-once
```

L'origine `http://localhost:5254` è abilitata dalla policy CORS `Frontend` tramite
`Cors:AllowedOrigins` in `src/Helpdesk.Api/appsettings.json`. Se cambi la porta del
frontend, aggiorna la stessa voce. Swagger e i client non browser restano invariati.

### Utenti demo (creati dal seed)

| Ruolo | Email | Password |
|---|---|---|
| Admin | `admin@helpdesk.local` | `Admin123!` |
| Tecnico | `tecnico@helpdesk.local` | `Tecnico123!` |
| Utente Base | `utente@helpdesk.local` | `Utente123!` |

Nel seed sono presenti anche asset (laptop, monitor, docking station) e ticket in stati diversi, inclusi un ticket vecchio che il Worker chiuderà automaticamente. Questi account e dati esistono solo con il seed demo locale: in produzione `Database:SeedDemoData=false` e non viene creato alcun utente demo.

---

## Deploy pubblico

L'applicazione è attiva su **Render Free + Neon PostgreSQL Free**:

- **Applicazione e API**: <https://it-helpdesk-portfolio-2026.onrender.com>
- **Health check**: <https://it-helpdesk-portfolio-2026.onrender.com/health>
- **Database**: Neon PostgreSQL Free
- **Worker**: in-process nel Web Service Render

Il frontend Blazor è servito dalla stessa origine dell'API (`ApiBaseUrl: "/"`), quindi non
esistono URL separati per frontend e API. Render termina HTTPS e applica il health check
`/health`. Il servizio free va in standby dopo 15 minuti di inattività: la prima richiesta
può richiedere circa un minuto.

La procedura completa, con dettagli su Neon, Render, rollback e limiti, è in
[`deploy/README.md`](deploy/README.md).

### Smoke test live

Il 2 dicembre 2026 sono stati eseguiti smoke test reali contro l'ambiente pubblico con
`deploy/smoke-test.ps1`: **22 controlli superati** su health check, login, rotazione del
refresh token, creazione ticket, autorizzazioni per ruolo, assegnazione, risoluzione,
dashboard, audit e logout. Il Worker è configurato in-process; il suo ciclo viene scritto
nei log Render (`Worker avviato`, riepilogo Console).

Il 23 dicembre 2026 la verifica finale ha eseguito uno smoke test live non distruttivo con
un account `UtenteBase` temporaneo creato dalla registrazione pubblica `/register` (nessuna
credenziale Admin era disponibile fuori dal repository): **29 controlli superati** su
health, registrazione pubblica senza ruolo, profilo, login, rotazione e riuso del refresh
token, creazione/lettura ticket, `403` per ruolo, logout e indipendenza dei dispositivi. Lo
smoke ha lasciato sul deploy l'account `smoke-live-10ea1be34e@example.com` e il ticket
`e184a51c-aae4-4900-913c-314ef9ae5832` (non esiste cleanup); una prima esecuzione
interrotta da un errore dello script di smoke aveva creato un ulteriore account
`smoke-live-*@example.com` e un ticket `Smoke live finale *`. Lo script completo con Admin
`deploy/smoke-test.ps1` non è stato eseguito live in questa verifica perché le credenziali
Admin non erano disponibili; i flussi equivalenti sono coperti dallo smoke API locale
(117 controlli). I log Render del Worker restano da confermare esternamente.

Comando di riferimento, con soli segnaposto:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ./deploy/smoke-test.ps1 `
  -BaseUrl "https://it-helpdesk-portfolio-2026.onrender.com" `
  -AdminEmail "admin@example.com" `
  -AdminPassword "<password-admin>"
```

Non usare credenziali reali in README, issue, commit o chat. L'Admin bootstrap viene
creato al primo avvio da variabili d'ambiente Render e la password non è nel repository.

### Variabili di deploy

| Variabile | Valore / note |
|---|---|
| `ConnectionStrings__DefaultConnection` | Connection string Neon diretta con SSL, mai nel repository |
| `Jwt__Key` | Generata da Render con `generateValue`, almeno 32 caratteri |
| `Jwt__Issuer` | `Helpdesk.Api` |
| `Jwt__Audience` | `Helpdesk.Client` |
| `Cors__AllowedOrigins__0` | `https://it-helpdesk-portfolio-2026.onrender.com` |
| `Database__ApplyMigrationsOnStartup` | `true` |
| `Database__SeedDemoData` | `false`: nessun utente, asset o ticket demo; i visitatori possono registrarsi autonomamente come `UtenteBase` da `/register` |
| `Database__BootstrapAdmin__Email` | `<admin-email>` |
| `Database__BootstrapAdmin__Password` | `<password-admin>` |
| `Worker__Enabled` | `true` |
| `Worker__SummaryRecipient` | `<email-autorizzata>` |
| `Email__Provider` | `Console`, nessun invio reale |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` |
| `Attachments__StoragePath` | `/tmp/helpdesk-uploads` (effimero) |

### Runbook

1. Creare un progetto Neon e usare la connection string **diretta** con SSL.
2. Creare il Blueprint Render dal repository e compilare le variabili `sync: false`.
3. Attendere il deploy e verificare `/health`.
4. Impostare la variabile GitHub `API_HEALTH_URL` con
   `https://it-helpdesk-portfolio-2026.onrender.com/health`.
5. Eseguire lo smoke test con segnaposto o credenziali temporanee, mai nel repository.
6. Controllare nei log Render `Worker avviato` e il riepilogo Console del Worker.

### Rollback

- **Codice**: Render → Deploys → Rollback, oppure `git revert` e nuovo push.
- **Database**: ripristinare un branch Neon precedente; le migrazioni EF Core sono in
  avanti e non vengono annullate dal rollback del codice.
- **Configurazione**: le variabili restano nel pannello Render e non nel repository.

### Limiti del piano free

- Render free: 512 MB, 0.1 CPU, standby dopo 15 minuti, 750 ore/mese, filesystem
  effimero, nessun disco persistente e nessuna SLA.
- Il Worker non è continuo: un heartbeat GitHub Actions lo risveglia una volta al giorno.
- Gli allegati in `/tmp/helpdesk-uploads` si perdono a restart o redeploy.
- Render free blocca le porte SMTP 25/465/587; il deploy usa il provider `Console`.
- Neon Free: 1 GB di storage, 100 CU-ore/mese, 5 GB di egress e scale-to-zero.

---

## Frontend Blazor WebAssembly

`src/Helpdesk.Web` è il frontend, realizzato con Blazor WebAssembly .NET 10 e CSS
responsive senza librerie UI a pagamento. Consuma solo l'API HTTP e non referenzia
Domain, Application o Infrastructure.

### Autenticazione e sessione

- login e registrazione pubblica da `/login` e `/register`, con collegamenti bidirezionali
  e `returnUrl` locali sicuri (default `/account`);
- la registrazione pubblica richiede email, password, nome, cognome e reparto, non espone
  alcun campo ruolo e crea esclusivamente un `UtenteBase`; dopo la registrazione salva la
  sessione, recupera `/api/auth/me` e aggiorna `AuthenticationState`. Errori FluentValidation
  per campo, email duplicata, `401`, rete non disponibile e fallimento del recupero profilo
  vengono gestiti senza lasciare una sessione parzialmente valida;
- il form di registrazione ha uno stato di caricamento che impedisce il doppio submit; un
  utente già autenticato che apre `/register` viene rediretto a `/account` come nel login;
- logout con revoca del refresh token corrente;
- refresh token ruotato a ogni rinnovo: quando l'API risponde `401`, il client prova un
  solo refresh, salva la nuova coppia e ripete la richiesta; richieste `401` concorrenti
  condividono un solo refresh. Se il refresh viene rifiutato la sessione viene cancellata e
  si torna al login; se fallisce per un errore di rete la sessione resta e la pagina mostra
  un errore con possibilità di riprovare, senza lasciare schermate vuote;
- `returnUrl` di login e registrazione accetta solo percorsi locali: URL esterni,
  protocol-relative (`//`), backslash e caratteri di controllo vengono ignorati e si torna
  a `/account`;
- sessione scaduta con redirect a `/login?expired=true`;
- menu e route protette per Admin, Tecnico e UtenteBase.

Il client conserva access token e refresh token in **sessionStorage**, non in
localStorage. La scelta limita la persistenza alla scheda del browser, ma i token restano
leggibili da JavaScript e quindi esposti a XSS: non vengono mai scritti nei log né
mostrati nelle pagine. Per una produzione reale la raccomandazione è usare cookie
HttpOnly/Secure/SameSite con un backend-for-frontend, soluzione non implementata in questo
step.

![Frontend: registrazione pubblica UtenteBase](docs/web-register.png)

### Area Ticket

Pagine disponibili:

- `/tickets`: elenco con filtri server-side per stato, priorità, “solo assegnati a me” e
  ricerca su titolo/descrizione, con stati di caricamento, lista vuota ed errore;
- `/tickets/new`: creazione di un ticket con titolo, descrizione e priorità;
- `/tickets/{id}`: dettaglio con descrizione, proprietario, tecnico, date, note di
  risoluzione, commenti e allegati.

Azioni disponibili:

- aggiunta di commenti per proprietario, tecnico e Admin, nascosta sui ticket chiusi:
  un ticket chiuso è di sola lettura anche lato API e commenti, allegati, assegnazioni o
  cambi di stato vengono rifiutati dal dominio con `400 Bad Request` senza effetti
  collaterali né eventi di audit;
- assegnazione a un tecnico e cambio stato solo per Admin e Tecnico, con note di
  risoluzione richieste per passare a “Risolto” o “Chiuso”;
- upload, elenco e download degli allegati: il limite è 10 MB e l'allowlist di estensioni
  e content type resta quella dell'API; la policy CORS espone `Content-Disposition`, quindi
  anche con frontend e API su origini diverse il download conserva il nome file originale;
- pulsanti, menu e form dipendono da ruolo e stato del ticket, ma il server resta
  l'autorità finale: ogni richiesta viene rivalidata e una chiamata diretta non
  autorizzata restituisce `403`.

La creazione applica una validazione client solo di presentazione e mostra gli errori
FluentValidation/`ProblemDetails` per campo restituiti dal server. Le regole di dominio
non vengono duplicate nel client.

### Area Asset

Pagine disponibili:

- `/assets`: inventario con filtri server-side per stato, categoria, “solo assegnati a
  me” e ricerca su nome, asset tag e numero di serie, con stati di caricamento, inventario
  vuoto ed errore;
- `/assets/new`: creazione riservata agli Admin, con asset tag, nome, categoria,
  produttore, modello, numero di serie e data di acquisto facoltativa;
- `/assets/{id}`: dettaglio con stato, categoria, dati hardware, assegnatario, date e ID.

Azioni disponibili:

- assegnazione a un dipendente e rimozione dell'assegnazione per Admin e Tecnico, con
  selezione dell'utente tramite `GET /api/assets/assignees`;
- cambio stato tra “Disponibile”, “In riparazione” e “Dismesso” per Admin e Tecnico;
  l'assegnazione usa l'endpoint dedicato e imposta lo stato “Assegnato”;
- UtenteBase vede solo gli asset a lui assegnati e ha una vista di sola lettura;
- un asset dismesso è di sola lettura anche per Admin e Tecnico, mentre il server continua
  a rifiutare le transizioni non ammesse;
- i campi opzionali vuoti o di soli spazi vengono normalizzati a `null`, i duplicati di
  asset tag o numero di serie e le date di acquisto future sono rifiutati con
  `400 Bad Request` e un messaggio `ProblemDetails` comprensibile; gli indici univoci
  PostgreSQL restano come protezione dalle race condition.

Il form di assegnazione asset usa l'endpoint dedicato `GET /api/assets/assignees`,
riservato ad Admin e Tecnici: restituisce solo `id`, `fullName` ed `email` degli utenti
che l'API di assegnazione accetta realmente (tutti gli utenti esistenti). La directory
`GET /api/users` resta protetta: un Admin vede tutti gli utenti, un Tecnico vede solo i
Tecnici. Il dettaglio ticket continua a usare `GET /api/users?role=Tecnico` e la pagina
Audit continua a usare la directory Admin. Le regole sono applicate dal server e non
vengono duplicate nel client.

### Gestione utenti (Admin)

La pagina `/users` è riservata agli Admin e collega `GET /api/users` e `POST /api/users`:

- elenco di tutti gli utenti con filtro server-side per ruolo (Admin, Tecnico, UtenteBase);
- form di creazione per UtenteBase, Tecnico o Admin, con validazione FluentValidation lato
  server, gestione dell'email duplicata ed errori per campo;
- la creazione amministrativa è un comando dedicato distinto dalla registrazione pubblica:
  non restituisce né persiste token di sessione per il nuovo utente;
- la password viene inviata solo all'API per l'hashing, non viene mostrata negli errori,
  non viene registrata nei log e il campo viene svuotato dopo l'invio;
- in questo step non sono disponibili modifica ruoli, cancellazione o reset password.

![Frontend: gestione utenti riservata agli Admin](docs/web-users.png)

### Dashboard

La pagina `/dashboard` è visibile ad Admin e Tecnico e mostra i KPI restituiti da
`GET /api/dashboard/summary`: ticket aperti, non assegnati, risolti nelle ultime 24 ore,
inattivi, asset assegnati, disponibili e in riparazione. La tabella dei ticket aperti più
vecchi arriva dallo stesso DTO. I valori non vengono ricalcolati nel browser; il pulsante
“Aggiorna” ripete la chiamata all'API. I ticket aperti e non assegnati escludono
`Resolved` e `Closed`, i risolti nelle ultime 24 ore contano solo `Resolved` aggiornati
nella finestra e gli asset dismessi non rientrano nei contatori. `inactiveDays` è
validato tra 1 e 3650 (default 30); valori non validi restituiscono `400 Bad Request`.

### Audit trail

La pagina `/audit` è riservata agli Admin e collega l'endpoint `GET /api/audit`:

- filtri per azione, tipo risorsa, attore, ID risorsa e intervallo di date;
- paginazione con dimensione 10, 25, 50 o 100 eventi;
- metadati JSON consultabili in un pannello richiudibile, senza modificarli;
- collegamenti diretti al ticket o all'asset quando la risorsa esiste ancora.

L'audit resta append-only: il frontend non espone operazioni di modifica o cancellazione.

Componenti e servizi principali:

- `Services/HelpdeskApiClient.cs`: client tipizzato centralizzato con bearer token,
  retry dopo refresh e mapping dei `ProblemDetails` in `ApiException`;
- `Pages/Tickets.razor`, `Pages/TicketCreate.razor`, `Pages/TicketDetail.razor`;
- `Pages/Login.razor`, `Pages/Register.razor`, `Services/LocalReturnUrl.cs`;
- `Pages/Assets.razor`, `Pages/AssetCreate.razor`, `Pages/AssetDetail.razor`;
- `Pages/Dashboard.razor`, `Pages/Audit.razor`, `Pages/Users.razor` (solo Admin);
- `Models/TicketModels.cs`, `AssetModels.cs`, `DashboardModels.cs`, `AuditModels.cs`,
  `CreateUserModel.cs`, `UserModels.cs` e relativi helper di presentazione (`TicketDisplay`,
  `AssetDisplay`, `AuditDisplay`);
- `Shared/TicketStatusBadge.razor`, `TicketPriorityBadge.razor`, `AssetStatusBadge.razor`,
  `StatCard.razor`, `InlineAlert.razor`, `FieldErrors.razor`;
- `wwwroot/js/download.js`: download dei file tramite stream Blazor.

![Frontend: elenco ticket con filtri](docs/web-tickets-list.png)

![Frontend: dettaglio ticket con commenti, allegati e azioni](docs/web-ticket-detail.png)

![Frontend: creazione ticket](docs/web-ticket-create.png)

![Frontend: inventario asset con filtri](docs/web-assets-list.png)

![Frontend: creazione asset riservata agli Admin](docs/web-asset-create.png)

![Frontend: dettaglio asset con assegnazione e cambio stato](docs/web-asset-detail.png)

![Frontend: dashboard con KPI aggregati](docs/web-dashboard.png)

![Frontend: audit trail con filtri e paginazione](docs/web-audit.png)

L'URL dell'API è configurato in un solo punto, `src/Helpdesk.Web/wwwroot/appsettings.json`:

```json
{
  "ApiBaseUrl": "http://localhost:5253"
}
```

I ruoli nel menu e nelle direttive `[Authorize]` lato client servono solo all'esperienza
utente. Ogni chiamata viene nuovamente autorizzata dal server, che resta l'autorità finale
su visibilità e operazioni consentite.

---

## API principali

| Metodo | Endpoint | Ruoli | Descrizione |
|---|---|---|---|
| POST | `/api/auth/register` | Anonimo | Registra un `UtenteBase` |
| POST | `/api/auth/login` | Anonimo | Login, restituisce JWT e refresh token |
| POST | `/api/auth/refresh` | Anonimo | Ruota il refresh token e restituisce una nuova coppia |
| POST | `/api/auth/logout` | Anonimo | Revoca il refresh token corrente |
| GET | `/api/auth/me` | Autenticato | Profilo corrente |
| GET | `/api/tickets` | Tutti | Lista ticket (filtri: `status`, `priority`, `assignedToMe`, `search`) |
| GET | `/api/tickets/{id}` | Tutti | Dettaglio + commenti |
| POST | `/api/tickets` | Tutti | Apre un ticket |
| PUT | `/api/tickets/{id}/assign` | Admin, Tecnico | Assegna a un tecnico |
| PUT | `/api/tickets/{id}/status` | Admin, Tecnico | Cambia stato / note risoluzione |
| POST | `/api/tickets/{id}/comments` | Proprietario, Tecnico, Admin | Aggiunge commento (solo ticket non chiusi) |
| GET | `/api/tickets/{id}/attachments` | Proprietario, Tecnico, Admin | Elenco metadati degli allegati |
| POST | `/api/tickets/{id}/attachments` | Proprietario, Tecnico, Admin | Carica un allegato (multipart, max 10 MB) |
| GET | `/api/tickets/{id}/attachments/{attachmentId}/download` | Proprietario, Tecnico, Admin | Download autorizzato dell'allegato |
| GET | `/api/assets` | Tutti | Inventario (UtenteBase vede solo i propri) |
| GET | `/api/assets/assignees` | Admin, Tecnico | Utenti assegnabili (`id`, `fullName`, `email`) |
| GET | `/api/assets/{id}` | Tutti | Dettaglio asset |
| POST | `/api/assets` | Admin | Crea asset |
| PUT | `/api/assets/{id}/assign` | Admin, Tecnico | Assegna asset a dipendente |
| PUT | `/api/assets/{id}/unassign` | Admin, Tecnico | Rimuove assegnazione |
| PUT | `/api/assets/{id}/status` | Admin, Tecnico | Disponibile / In riparazione / Dismesso |
| GET | `/api/users` | Admin, Tecnico | Elenco utenti (Admin tutti, Tecnico solo tecnici; filtro `role`) |
| POST | `/api/users` | Admin | Crea un utente (UtenteBase, Tecnico o Admin) senza restituire token |
| GET | `/api/dashboard/summary` | Admin, Tecnico | KPI aggregati |
| GET | `/api/audit` | Admin | Audit trail paginato con filtri |

Esempi pronti in `src/Helpdesk.Api/Helpdesk.Api.http`.

### Flusso di autenticazione

Login e registrazione restituiscono:

```json
{
  "token": "access token JWT",
  "expiresAtUtc": "2026-11-30T20:00:00Z",
  "refreshToken": "token opaco",
  "refreshTokenExpiresAtUtc": "2026-12-14T20:00:00Z",
  "user": {}
}
```

Il refresh token è monouso: ogni chiamata a `/api/auth/refresh` revoca il token usato e
restituisce una nuova coppia. Il logout revoca soltanto il token inviato, quindi gli altri
dispositivi restano autenticati. La durata si configura con `Jwt:RefreshTokenExpiryDays`
(default 14 giorni). Email di registrazione e login sono validate e limitate a 256
caratteri; i campi anagrafici accettano al massimo 100 caratteri. La registrazione pubblica
anonima accetta solo email, password, nome, cognome e reparto e crea esclusivamente un
`UtenteBase`: non espone alcun campo ruolo e i ruoli elevati restano riservati a un Admin
autenticato. In produzione, con il seed demo disabilitato, `/register` è il modo con cui
un visitatore può creare autonomamente il proprio account `UtenteBase`. La creazione
amministrativa usa invece `POST /api/users`, è riservata agli Admin, accetta solo i ruoli
di `Roles.All` e non restituisce né persiste token di autenticazione per il nuovo utente.

### Allegati ai ticket

Gli allegati usano uno storage locale gratuito, dietro l'interfaccia
`IAttachmentStorage` di Application. L'implementazione predefinita
(`LocalAttachmentStorage`) scrive i file in una directory configurabile e può essere
sostituita in futuro con object storage senza modificare command, query o dominio.

- Dimensione massima: **10 MB** per file.
- Estensioni ammesse: `.png`, `.jpg`, `.jpeg`, `.gif`, `.pdf`, `.txt`, `.log`, `.csv`,
  `.docx`, `.xlsx`, `.zip`. I file eseguibili e le estensioni non in elenco vengono
  rifiutati.
- Il content type dichiarato dal client deve essere compatibile con l'estensione.
- Il nome interno è casuale e generato dal server; il nome originale viene conservato
  solo come metadato per il download.
- I metadati (ticket, autore, nome originale, content type, dimensione e data UTC) sono
  salvati nella tabella `TicketAttachments`.
- Visibilità e autorizzazione sono le stesse dei ticket: il proprietario vede i propri,
  tecnici e admin vedono tutti.
- La directory predefinita è `uploads`, relativa alla content root dell'API. Si configura
  con `Attachments:StoragePath` ed è esclusa da Git.

Esempio di upload con `curl`:

```powershell
curl -X POST "http://localhost:5253/api/tickets/$TicketId/attachments" `
  -H "Authorization: Bearer $Token" `
  -F "file=@C:\temp\screenshot.png;type=image/png"
```

### Audit trail

Le operazioni rilevanti producono un evento persistente nella tabella `AuditEvents`.
L'evento viene aggiunto allo stesso `SaveChangesAsync` della modifica; il logout usa una
transazione esplicita per rendere atomici revoca del token e audit. Non esistono quindi
modifiche completate senza evento né eventi che dichiarano una modifica completata quando
l'operazione è fallita.

Ogni evento contiene:

- data UTC da `IDateTimeProvider`;
- attore (`ActorUserId` e, quando disponibile, `ActorEmail`);
- azione (`AuditAction`);
- tipo e identificativo della risorsa (`AuditResourceType` e `ResourceId`);
- metadati JSON essenziali e non sensibili.

Eventi registrati:

- ticket: creazione, assegnazione, cambio stato (inclusa la chiusura automatica del
  Worker), commento e upload di un allegato;
- asset: creazione, assegnazione, rimozione dell'assegnazione e cambio stato;
- autenticazione: login falliti e revoca esplicita del refresh token tramite logout.
  La rotazione automatica del refresh token non produce un evento di audit. Per un login
  fallito con un'email non registrata non esiste un ID risorsa: l'evento usa
  `ResourceType=Authentication` e `ResourceId=null`.

Password, token, hash dei refresh token, contenuto dei file, descrizioni dei ticket,
commenti e note di risoluzione non vengono salvati nell'audit.

La consultazione è riservata agli Admin:

```text
GET /api/audit?action=TicketStatusChanged&resourceType=Ticket&resourceId=<guid>
                &actorUserId=<guid>&fromUtc=2026-12-01T00:00:00Z
                &toUtc=2026-12-31T23:59:59Z&page=1&pageSize=50
```

`pageSize` è al massimo 100 (default 50). I filtri sono combinabili e l'intervallo
`fromUtc`/`toUtc` è inclusivo; una pagina oltre l'ultima restituisce una lista vuota e
anche pagine estreme non causano overflow. Non esistono endpoint per modificare o
cancellare eventi; il `DbContext` rifiuta anche update/delete degli stessi.

---

## Come funziona il CQRS

- **Command** = scrittura (`CreateTicketCommand`, `AssignTicketCommand`, ...). Passa da MediatR, viene validato da FluentValidation e arriva a un handler che usa il dominio + `IApplicationDbContext`.
- **Query** = lettura (`GetTicketsQuery`, `GetAssetsQuery`, ...). Usa `AsNoTracking()`, restituisce DTO e non modifica lo stato.
- I controller non conoscono EF Core: chiamano solo `IMediator.Send(...)`.

Esempio di flusso:

```text
POST /api/tickets
  → TicketsController.Create(CreateTicketCommand)
    → ValidationBehavior (FluentValidation)
      → CreateTicketCommandHandler
        → Ticket.Create(...)            (regole di dominio)
        → IApplicationDbContext.SaveChangesAsync()
```

---

## Worker Service

`DailyMaintenanceWorker` gira in background e ogni `Worker:CheckIntervalMinutes`:

1. **Chiude automaticamente** i ticket non `Closed` con `LastActivityAtUtc` più vecchio di `Worker:InactiveTicketDays` (default 30). Un ticket esattamente sul cutoff non viene chiuso e i ticket già `Closed` sono esclusi; una seconda esecuzione non produce duplicazioni. Le note automatiche vengono aggiunte solo quando mancano: le note di risoluzione già presenti, anche su ticket `Resolved` o riaperti, non vengono sovrascritte. La chiusura registra un evento di audit `TicketStatusChanged` con `reason=inactive` e l'attore di sistema disponibile.
2. **Invia il riepilogo giornaliero** quando `Worker:SummaryHourUtc` è raggiunto e non è già stato inviato nella stessa giornata UTC del processo, con KPI ticket/asset e i 5 ticket aperti più vecchi. I valori controllati dagli utenti inseriti nell'HTML (titolo e nome assegnatario, oltre a priorità e stato) vengono codificati con `WebUtility.HtmlEncode`.

Il limite "una volta al giorno" è solo in memoria, quindi **per processo**: un restart del Worker può ripetere l'invio nella stessa giornata. Non esiste una tabella di stato Worker in questo step; la persistenza dello scheduler è una scelta futura separata. Il Worker standalone usa `SystemCurrentUserService` (`ActorUserId=null`, `ActorEmail=system@helpdesk.local`); nel Worker hosted nell'API senza `HttpContext` l'attore di audit resta nullo.

L'invio email è astratto da `IEmailService`. Il provider si seleziona con
`Email:Provider`:

- `Console` (default): `ConsoleEmailService` scrive l'email nei log, senza account SMTP.
- `Smtp`: `SmtpEmailService` invia tramite MailKit con host, porta, TLS, credenziali,
  mittente e timeout configurabili.

Gli errori SMTP e i timeout vengono registrati senza includere credenziali, corpo
dell'email o contenuti utente; `MaintenanceRunner` e `DailyMaintenanceWorker` loggano solo
metadati operativi e `SmtpEmailService` non espone la password. Nel Worker in esecuzione
continua un ciclo fallito viene loggato e il ciclo successivo ritenta l'invio (lo stato non
viene marcato come inviato); `--run-once` esegue un solo ciclo e termina con errore,
senza stampare il messaggio di completamento, se l'invio non riesce.

Esempio di esecuzione con `--run-once`:

```text
info: Helpdesk.Infrastructure.Services.ConsoleEmailService[0]
      ========== EMAIL ==========
To: admin@helpdesk.local
Subject: [Helpdesk] Riepilogo giornaliero - 16/11/2026

      <h3>Ticket</h3>
      <ul>
      <li>Aperti / in lavorazione: <strong>2</strong></li>
      <li>Non assegnati: <strong>1</strong></li>
      <li>Inattivi da oltre la soglia: <strong>0</strong></li>
      <li>Chiusi automaticamente in questo ciclo: <strong>0</strong></li>
      </ul>
      <h3>Asset</h3>
      <ul>
      <li>Assegnati: <strong>2</strong></li>
      <li>Disponibili: <strong>3</strong></li>
      <li>In riparazione: <strong>1</strong></li>
      </ul>
===========================
info: Helpdesk.Worker.Services.MaintenanceRunner[0]
      Riepilogo giornaliero inviato a admin@helpdesk.local.
Ciclo di manutenzione eseguito. Uscita (--run-once).
```

Configurazione in `src/Helpdesk.Worker/appsettings.json`.

### Configurazione email

Valori di esempio sicuri in `appsettings.json` (nessun segreto reale):

```json
{
  "Email": {
    "Provider": "Console",
    "Smtp": {
      "Host": "smtp.example.invalid",
      "Port": 587,
      "TlsMode": "StartTls",
      "UserName": "",
      "Password": "",
      "FromAddress": "helpdesk@example.invalid",
      "FromName": "IT Helpdesk",
      "TimeoutSeconds": 30
    }
  }
}
```

`Email:Provider` accetta `Console` o `Smtp`. `TlsMode` accetta i valori MailKit
`None`, `Auto`, `SslOnConnect`, `StartTls`, `StartTlsWhenAvailable`.
`TimeoutSeconds` è compreso tra 1 e 300.

Per usare SMTP in locale, imposta i valori con **user-secrets** sul progetto Worker
(le credenziali non vanno nel repository):

```powershell
dotnet user-secrets set "Email:Provider" "Smtp" --project src/Helpdesk.Worker
dotnet user-secrets set "Email:Smtp:Host" "smtp.tuoprovider.example" --project src/Helpdesk.Worker
dotnet user-secrets set "Email:Smtp:Port" "587" --project src/Helpdesk.Worker
dotnet user-secrets set "Email:Smtp:TlsMode" "StartTls" --project src/Helpdesk.Worker
dotnet user-secrets set "Email:Smtp:UserName" "il-tuo-utente" --project src/Helpdesk.Worker
dotnet user-secrets set "Email:Smtp:Password" "la-tua-password" --project src/Helpdesk.Worker
dotnet user-secrets set "Email:Smtp:FromAddress" "helpdesk@tuodominio.example" --project src/Helpdesk.Worker
dotnet user-secrets set "Email:Smtp:FromName" "IT Helpdesk" --project src/Helpdesk.Worker
```

In deploy si usano le variabili d'ambiente equivalenti:

```text
Email__Provider=Smtp
Email__Smtp__Host=smtp.tuoprovider.example
Email__Smtp__Port=587
Email__Smtp__TlsMode=StartTls
Email__Smtp__UserName=...
Email__Smtp__Password=...
Email__Smtp__FromAddress=helpdesk@tuodominio.example
Email__Smtp__TimeoutSeconds=30
```

Per provare solo l'invio senza chiudere ticket si può impostare
`Worker:DisableAutoClose=true` e mantenere `Worker:SummaryHourUtc=0`. Un provider SMTP
gratuito può essere provato manualmente con credenziali proprie; non sono garantite
deliverability, reputazione del dominio o supporto del provider. La suite di test non
invia email reali; la CI usa il provider `Console` di default.

---

## Test

### Build e verifica

```powershell
dotnet build ITHelpdesk.sln -c Release
dotnet test ITHelpdesk.sln -c Release
dotnet format ITHelpdesk.sln --verify-no-changes
```

La build deve restare a **0 errori e 0 warning**. La verifica finale del 23 dicembre 2026
ha eseguito da zero: restore pulito, build Release **0 errori/0 warning**, **212 test
unitari + 143 test frontend bUnit + 133 test di integrazione + 11 test E2E Playwright**
verdi (suite E2E ripetuta tre volte consecutive senza flakiness), `dotnet format` pulito su
soluzione e progetti esterni, migrazioni senza modifiche pendenti, seed idempotente su due
avvii, Worker `--run-once` (uscita 0, riepilogo Console), smoke API locale con **117
controlli superati** e smoke frontend browser con **80 controlli superati** (Anonimo, due
UtenteBase distinti, Tecnico, Admin, route negate, ticket chiuso, asset dismesso, logout,
viewport mobile). Lo smoke API locale ha coperto anche i casi negativi: chiamate senza
token (`401`), ruoli errati (`403`), risorse di un altro utente, ticket `Closed`, asset
`Retired`, duplicati di utenti/asset/seriali, input ai limiti, refresh token riutilizzato,
scaduto e concorrente, logout e indipendenza dispositivi, download non autorizzato,
assenza di eventi audit falsi e di file orfani. Lo smoke live non distruttivo ha superato
**29 controlli** con un account temporaneo creato da `/register` e ha lasciato i residui
documentati nella sezione "Smoke test live"; il ciclo Worker live su Render resta un
caveat esterno perché non c'è accesso al pannello o alle API Render. Gli smoke manuali
precedenti hanno superato 22 controlli API, 47 controlli asset/dashboard/audit, 14
controlli registrazione pubblica e 29 controlli gestione utenti Admin. Lo screenshot
Swagger è stato rigenerato con `GET /api/assets/assignees` e `POST /api/users`. La suite
E2E Playwright copre i flussi browser per ruolo, la registrazione pubblica, la creazione
amministrativa di un Tecnico con successivo login, deep link, logout, viewport mobile e
stati di errore API; viene eseguita anche dalla CI nel job dedicato.

### Pipeline GitHub Actions

Il workflow `.github/workflows/ci.yml` gira su `push`/`pull_request` verso `main` con
quattro job separati su `ubuntu-latest`:

| Job | Cosa esegue | Note |
|---|---|---|
| **Build & unit tests** | `dotnet restore`, `dotnet build` Release di `ITHelpdesk.sln` con `--warnaserror`, poi `dotnet test` della soluzione | 212 test unitari + 143 test frontend bUnit; `IntegrationTests` ed `E2ETests` restano fuori dalla soluzione e non richiedono PostgreSQL o browser in questo job |
| **Format check** | `dotnet format --verify-no-changes --no-restore` su `ITHelpdesk.sln`, `Helpdesk.IntegrationTests.csproj` e `Helpdesk.E2ETests.csproj` | Copre anche `Helpdesk.UnitTests` e `Helpdesk.WebTests` tramite la soluzione |
| **Integration tests (PostgreSQL 18)** | Servizio `postgres:18` con health check `pg_isready`, database `helpdesk_integration`, credenziali effimere del job, poi build e test di `tests/Helpdesk.IntegrationTests` | 133 test HTTP/API su PostgreSQL reale; nessun database esterno o segreto reale |
| **E2E tests (Playwright)** | Servizio `postgres:18` con health check, database `helpdesk_integration`, credenziali effimere del job, installazione di Chromium con dipendenze di sistema e test di `tests/Helpdesk.E2ETests` | 11 scenari browser, inclusi registrazione pubblica e gestione utenti Admin; trace e screenshot vengono caricati come artefatto **solo in caso di fallimento**, con credenziali e token rimossi dal trace prima dell'upload |

La connection string della CI è costruita con valori effimeri del job
(`Host=localhost;Port=5432;Database=helpdesk_integration;Username=helpdesk_ci;Password=helpdesk_ci_ephemeral`)
e punta solo al service container locale del runner. I test rifiutano host non locali,
database `helpdesk` e nomi senza `integration`. La pipeline non esegue test live contro
Render o Neon e non richiede Docker sulla macchina locale: i service container sono gestiti
da GitHub Actions. Le azioni sono aggiornate a versioni stabili compatibili con Node 24
(`actions/checkout@v7.0.1`, `actions/setup-dotnet@v6.1.0`,
`actions/upload-artifact@v7.0.2`). Il workflow separato
`.github/workflows/worker-heartbeat.yml` resta l'unico che contatta il deploy pubblico e
gira solo su schedule o `workflow_dispatch`.

### Matrice di copertura

| Suite | Progetto | Test | Esecuzione automatica in CI | Cosa copre |
|---|---|---:|---|---|
| Unitari | `tests/Helpdesk.UnitTests` | 212 | Job **Build & unit tests** tramite `ITHelpdesk.sln` | Dominio (`Ticket`, `TicketAttachment`, `Asset`, `RefreshToken`, `AuditEvent`), validatori, handler con storage fake, transizioni asset, audit, provider email, gestione utenti Admin e Worker (`MaintenanceRunner`, `--run-once`, loop) |
| Frontend bUnit | `tests/Helpdesk.WebTests` | 143 | Job **Build & unit tests** tramite `ITHelpdesk.sln` | Componenti Blazor, sessione e refresh, login e registrazione pubblica, pagina utenti Admin, `returnUrl`, logout, routing per ruolo, form, filtri, stati loading/empty/error e accesso negato |
| Integrazione | `tests/Helpdesk.IntegrationTests` | 133 | Job **Integration tests (PostgreSQL 18)** con service container e database `helpdesk_integration` | API HTTP completa su PostgreSQL 18: health, auth, registrazione pubblica, creazione utenti Admin, refresh/logout, ticket, allegati, asset, dashboard, audit, CORS, autorizzazioni e casi limite |
| E2E browser | `tests/Helpdesk.E2ETests` | 11 | Job **E2E tests (Playwright)** con service container PostgreSQL 18 e Chromium headless | Flussi browser per anonimo, registrazione pubblica, UtenteBase, Tecnico e Admin, gestione utenti Admin con login del nuovo Tecnico, upload/download allegati, audit, logout e route protette, viewport mobile, errori API/rete con retry |
| Formattazione | Soluzione + progetti di test fuori soluzione | — | Job **Format check** | `dotnet format --verify-no-changes` su `ITHelpdesk.sln`, `Helpdesk.IntegrationTests` e `Helpdesk.E2ETests` |

Restano manuali: lo smoke test live completo con Admin (`deploy/smoke-test.ps1`), la
conferma del ciclo Worker nei log Render, la revisione visiva/screenshot e l'eventuale
esecuzione locale opt-in di integrazione/E2E quando non si vuole attendere la CI. Lo smoke
live non distruttivo con account `UtenteBase` temporaneo è stato eseguito il 23 dicembre
2026 (29 controlli).

La matrice dei flussi per ruolo e la baseline misurata il 23 dicembre 2026 sono in
[`docs/user-flow-verification.md`](docs/user-flow-verification.md): baseline con 61 test
unitari + 41 di integrazione, aggiornata con la correzione dei commenti sui ticket chiusi
(B-01), l'elenco dedicato degli assegnatari asset (B-02), i nuovi test sui confini di
autenticazione, ticket e allegati, la copertura completa di asset, dashboard e audit, i
confini del Worker, la copertura frontend con bUnit, la suite E2E Playwright, la
registrazione pubblica e la gestione utenti Admin (B-05). La matrice
registra anche i bug e i gap ancora aperti.

### Test unitari

I test unitari non richiedono database, rete o file system:

```powershell
dotnet test ITHelpdesk.sln -c Release
```

Copertura: regole di dominio (`Ticket`, `TicketAttachment`, `Asset`, `RefreshToken`,
`AuditEvent`), validatori FluentValidation (inclusi i confini di registrazione, creazione
utenti Admin, login, ticket, allegati, asset, dashboard e audit), handler con storage fake o
mock, autorizzazione Admin e assenza di token nella creazione utenti, transizioni
asset e no-op senza audit, creazione degli eventi di audit, composizione del provider email
e Worker con `MaintenanceRunner`/`WorkerRunOnce`/`DailyMaintenanceWorker`, `IDateTimeProvider`
e `IEmailService` fake: auto-close abilitato/disabilitato, cutoff esatto e oltre, esclusione
`Closed`, seconda esecuzione senza duplicazioni, audit di sistema, note automatiche,
preservazione delle note esistenti, invio prima/dopo `SummaryHourUtc`, una volta al giorno
per processo, giorno successivo, errore SMTP con retry, encoding HTML, log senza segreti e
`--run-once`. Nessun test apre connessioni SMTP o usa file system reale.

### Test frontend (bUnit)

Il progetto `tests/Helpdesk.WebTests` è incluso in `ITHelpdesk.sln` e usa xUnit + bUnit con
`FakeHttpMessageHandler`, JSInterop fake e autenticazione di test; non richiede browser,
rete o database. Copre:

- login, registrazione pubblica, `returnUrl` locali e valori esterni/protocol-relative/backslash, logout, profilo, menu per ruolo e accesso negato alle route;
- registrazione: payload senza campo `role`, salvataggio sessione e recupero `/api/auth/me`, errori FluentValidation per campo, email duplicata, `401`, rete non disponibile, fallimento del recupero profilo con pulizia della sessione, doppio submit, redirect da utente già autenticato e collegamenti bidirezionali con il login;
- `TokenStore` e `TokenRefresher` con `sessionStorage` assente/corrotto/bloccato, access
  token scaduto, refresh riuscito/rifiutato, errore di rete durante il refresh, richieste
  `401` concorrenti con un solo refresh, un solo retry e assenza di token nei messaggi di
  errore;
- creazione ticket/asset con errori per campo e doppio submit, filtri e reset, risposte
  fuori ordine, stati loading/empty/error, pulsanti nascosti per ruolo, ticket `Closed` e
  asset `Retired` di sola lettura, note di risoluzione e form di assegnazione;
- pagina `/users` Admin: elenco e filtro per ruolo, form di creazione UtenteBase/Tecnico/
  Admin, errori per campo, email duplicata, doppio submit, svuotamento della password dopo
  l'invio, assenza di token nella risposta e accesso negato per Tecnico e UtenteBase;
- `HelpdeskApiClient` e `AuthService` con risposte `ProblemDetails`, query string,
  creazione utenti Admin e rotazione della sessione.

I test frontend usano i servizi reali con dipendenze fake e non duplicano le regole di
dominio nel client. Il progetto Web viene compilato ed eseguito dalla soluzione e dal job
**Build & unit tests** della CI. I flussi browser end-to-end sono coperti dalla suite
Playwright descritta sotto ed eseguiti dalla CI nel job dedicato; lo smoke browser manuale
resta disponibile per controlli visuali.

### Test E2E (Playwright)

La suite `tests/Helpdesk.E2ETests` usa **Microsoft.Playwright 1.66.1** ed è volutamente
fuori da `ITHelpdesk.sln`: `dotnet test ITHelpdesk.sln` continua a non richiedere browser,
API o PostgreSQL. Non usa Docker locale e non va eseguita contro Neon o Render. In CI viene
eseguita automaticamente nel job **E2E tests (Playwright)** con PostgreSQL 18 come service
container e Chromium installato con le dipendenze di sistema; localmente resta opt-in.

Prerequisiti:

- PostgreSQL 18 locale;
- variabile `HELPDESK_INTEGRATION_CONNECTION` con un database il cui nome contiene
  `integration` (ad esempio `helpdesk_integration`); il codice rifiuta host non locali,
  il database `helpdesk` e nomi senza `integration`;
- Chromium Playwright, installato in modo ripetibile con:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/Helpdesk.E2ETests/install-browsers.ps1
```

La fixture pubblica API e frontend in una directory temporanea, sceglie due porte locali
libere, ricrea lo schema del database di integrazione, avvia API e frontend pubblicato,
lancia Chromium headless e ferma processi e directory temporanee anche in caso di errore.
Il browser viene installato in `tests/Helpdesk.E2ETests/.playwright` (ignorato da Git); se
manca, la fixture prova a installarlo automaticamente. Trace e screenshot vengono salvati
solo su fallimento in `tests/Helpdesk.E2ETests/artifacts` (ignorato da Git); prima
dell'upload in CI il trace viene ripulito da token JWT, refresh token, header
`Authorization` e password note, così gli artefatti di fallimento non contengono
credenziali o dati sensibili.

```powershell
$env:HELPDESK_INTEGRATION_CONNECTION = "Host=localhost;Port=5432;Database=helpdesk_integration;Username=helpdesk_app;Password=ScegliUnaPasswordSicura!"
dotnet build tests/Helpdesk.E2ETests/Helpdesk.E2ETests.csproj -c Release
dotnet test tests/Helpdesk.E2ETests/Helpdesk.E2ETests.csproj -c Release
dotnet format tests/Helpdesk.E2ETests/Helpdesk.E2ETests.csproj --verify-no-changes
```

Scenari coperti (11 test, dati unici per esecuzione, selettori accessibili e attese
Playwright senza sleep arbitrari):

- anonimo: deep link a `/tickets`, redirect al login con `returnUrl` e ritorno alla pagina
  richiesta dopo il login;
- visitatore anonimo: dalla pagina di login apre `/register`, si registra come `UtenteBase`,
  crea un ticket, esegue logout e rientra con le nuove credenziali verificando il proprio
  ticket;
- UtenteBase: creazione ticket, commento, upload/download di un allegato con verifica di
  nome file e contenuto, visibilità limitata ai propri ticket e assenza di azioni o route
  manageriali;
- Tecnico: assegnazione e risoluzione di un ticket con note, dashboard con KPI e
  aggiornamento, assegnazione di un asset a un UtenteBase tramite l'elenco dedicato;
- Admin: creazione asset, consultazione/filtro/paginazione/reset dell'audit e controlli
  riservati;
- Admin: dalla pagina `/users` crea un nuovo Tecnico con password, verifica elenco e
  svuotamento del campo password, esce e accede con il nuovo account verificando ruolo,
  dashboard e accesso negato a `/users` e alle azioni riservate;
- logout con cancellazione della sessione e blocco delle route protette;
- viewport mobile con menu di navigazione;
- stati di errore API (`ProblemDetails` e errore di rete) con recupero tramite “Riprova”.

La suite è stata eseguita tre volte consecutive senza flakiness in locale; in CI gira nel
job **E2E tests (Playwright)** con un service container PostgreSQL 18 dedicato e Chromium
con dipendenze di sistema. In caso di fallimento il job pubblica
`e2e-failure-artifacts` con trace e screenshot ripuliti da credenziali e token; in caso di
successo non viene caricato alcun artefatto. La CI non esegue test live contro Render o
Neon.

### Test di integrazione

I test di integrazione usano PostgreSQL reale, applicano le migrazioni EF Core e
verificano l'API HTTP completa: health check, autenticazione, registrazione pubblica
(payload senza ruolo, creazione solo `UtenteBase`, ruolo elevato rifiutato, errori per
campo, email duplicata), creazione amministrativa utenti (Admin crea ogni ruolo senza token
né refresh token persistiti, Tecnico/UtenteBase `403`, anonimo `401`, duplicati, ruoli e
campi non validi, regressione delle directory ticket/asset), visibilità per ruolo, ticket,
asset, dashboard, audit trail, autorizzazioni, paginazione, CORS e casi di errore. Non
usano Docker, Testcontainers, InMemory o SQLite.

Il progetto è volutamente fuori da `ITHelpdesk.sln`, così `dotnet test ITHelpdesk.sln`
resta eseguibile senza un database locale; la CI lo esegue esplicitamente nel job
**Integration tests (PostgreSQL 18)** con un service container PostgreSQL 18, health check
`pg_isready`, database `helpdesk_integration` e credenziali effimere del job. Il primo
passo in locale è creare un database dedicato, separato da quello di sviluppo:

```sql
CREATE DATABASE helpdesk_integration OWNER helpdesk_app;
```

Poi esporta la connessione e avvia la suite:

```powershell
$env:HELPDESK_INTEGRATION_CONNECTION = "Host=localhost;Port=5432;Database=helpdesk_integration;Username=helpdesk_app;Password=ScegliUnaPasswordSicura!"
dotnet test tests/Helpdesk.IntegrationTests/Helpdesk.IntegrationTests.csproj -c Release
```

La suite ricrea lo schema `public` all'avvio, applica le migrazioni e carica il seed demo.
Il codice rifiuta esplicitamente un database chiamato `helpdesk` o privo di `integration`
nel nome, per evitare di cancellare dati di sviluppo.

Stato attuale: **212 test unitari + 143 test frontend bUnit + 133 test di integrazione +
11 test E2E Playwright**, tutti verdi.

---

## Migrazioni EF Core

```powershell
# Nuova migrazione
dotnet ef migrations add NomeMigrazione --project src/Helpdesk.Infrastructure --output-dir Persistence/Migrations

# Applica al database
dotnet ef database update --project src/Helpdesk.Infrastructure

# Script SQL (utile per il deploy)
dotnet ef migrations script --project src/Helpdesk.Infrastructure --output migrations.sql
```

La migrazione `AddRefreshTokens` crea la tabella `RefreshTokens` usata per conservare
gli hash, le scadenze e le revoche dei refresh token. La migrazione
`AddTicketAttachments` crea la tabella `TicketAttachments` con i metadati degli allegati
e il collegamento al ticket. La migrazione `AddAuditEvents` crea la tabella append-only
`AuditEvents` con azione, risorsa, attore, data UTC e metadati.

---

## Scelte di sicurezza

- Password hashata da ASP.NET Core Identity (PBKDF2), mai salvata in chiaro.
- JWT HS256 con issuer/audience/scadenza validati; chiave configurabile (in produzione usare user-secrets o variabili d'ambiente).
- Refresh token opachi, salvati solo come hash SHA-256, con rotazione obbligatoria, scadenza e revoca per singolo dispositivo.
- Autorizzazione per ruolo con `[Authorize(Roles = ...)]`; la creazione utenti è riservata
  agli Admin e il ruolo è ricontrollato nell'handler.
- La creazione amministrativa di utenti non restituisce né persiste token di sessione per
  il nuovo account; la password non viene mai registrata nei log, restituita nelle
  risposte o inclusa nei messaggi di errore.
- Un `UtenteBase` vede solo i propri ticket, i propri asset e i propri allegati; un Tecnico vede la coda; un Admin vede tutto.
- Upload con allowlist di estensioni/content type, limite a 10 MB, nomi interni casuali e protezione da path traversal.
- Audit trail append-only, scritto nella stessa unità di lavoro della modifica e consultabile solo dagli Admin.
- L'audit non memorizza password, token, hash, contenuto dei file, nome originale degli
  allegati o testo libero degli utenti (descrizioni, commenti, note).
- Credenziali SMTP fuori dal repository tramite user-secrets o variabili d'ambiente; host, porta, mittente e timeout sono configurabili.
- Token del frontend in `sessionStorage`, mai nei log; il client non è mai l'autorità finale su ruoli e dati.
- CORS limitato alle origini configurate in `Cors:AllowedOrigins`.
- Connection string fuori dal repository tramite user-secrets.

---

## Prossimi passi (idee per il portfolio)

- Storage oggetti gratuito per allegati persistenti e SMTP compatibile con il piano free.
- Eventuale estensione della gestione utenti con modifica ruoli, disattivazione o reset
  password, in uno step separato con relative regole e test.
- Persistenza dello stato dello scheduler Worker per evitare invii duplicati dopo un
  restart del processo.
- Conferma esterna dei log Worker su Render quando sarà disponibile accesso al pannello o
  alle API Render.

---

## Licenza

Rilasciato con licenza [MIT](LICENSE): puoi usare, modificare e distribuire il codice liberamente, mantenendo l'avviso di copyright.
