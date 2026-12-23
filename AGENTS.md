# AGENTS.md

Istruzioni operative per agenti AI e promemoria per chi contribuisce a questo repository.

Prima di modificare il codice leggi `README.md` (presentazione del progetto) e questo file
(regole di lavoro). In caso di dubbio, segui il pattern già presente nel codice invece di
inventarne uno nuovo.

---

## 1. Contesto

- **Progetto**: IT Helpdesk & Asset Ticketing System, progetto portfolio pubblico.
- **Repository**: <https://github.com/grilloandrea/IT-Helpdesk> (licenza MIT).
- **Obiettivo**: mostrare una Clean Architecture reale con CQRS, Identity/JWT, EF Core,
  PostgreSQL e un Worker Service, usando solo strumenti gratuiti.
- **Stato**: API + Worker + refresh token con rotazione + allegati ai ticket + audit trail + invio email Console/SMTP + frontend Blazor WebAssembly con autenticazione, registrazione pubblica UtenteBase, gestione utenti Admin, area Ticket, inventario Asset, dashboard KPI e audit trail + deploy Render/Neon attivo su <https://it-helpdesk-portfolio-2026.onrender.com> + test unitari + test frontend bUnit + test di integrazione PostgreSQL + test E2E browser Playwright + CI GitHub Actions con job separati per build/unitari, format, integrazione PostgreSQL 18 ed E2E Playwright.
- **Lingua**: documentazione e messaggi verso l'utente in **italiano**; identificatori,
  namespace e commenti XML in **inglese** (vedi §13).

Il codice deve restare leggibile e "da portfolio": niente scorciatoie demo, niente logica
di business nei controller, niente dipendenze a pagamento.

---

## 2. Stack e versioni

| Componente | Scelta |
|---|---|
| Runtime | .NET 10 LTS (`net10.0`) |
| Web API | ASP.NET Core Web API (controller) |
| Frontend | Blazor WebAssembly .NET 10 (`Helpdesk.Web`) |
| CQRS | MediatR **12.4.1** (fissato) |
| Validazione | FluentValidation 11.11.0 |
| ORM | EF Core 10 + Npgsql.EntityFrameworkCore.PostgreSQL 10 |
| Database | PostgreSQL 18 |
| Sicurezza | ASP.NET Core Identity + JWT HS256 |
| Email | MailKit 4.* + provider Console predefinito |
| Documentazione | Swashbuckle 7.* / Swagger UI |
| Test | xUnit 2.9.3 + Moq 4.* + bUnit 2.15.2 + Microsoft.Playwright 1.66.1 |
| CI | GitHub Actions, `ubuntu-latest`, .NET 10, service container PostgreSQL 18, Chromium Playwright |

Vincoli:

- **Non aggiornare MediatR oltre la 12.4.1**: dalla 13 la licenza non è più Apache 2.0.
- **Niente Docker in locale** e niente servizi a pagamento. È ammesso solo il `Dockerfile`
  usato da Render per costruire il Web Service free nel cloud.
- Il frontend usa solo Blazor WebAssembly e CSS custom: niente librerie UI a pagamento.
- MailKit è open source ed è usato solo per SMTP; Console resta il default per sviluppo e test.
- Non introdurre pacchetti se il framework .NET copre già il caso.
- Le versioni sono nei singoli `.csproj`: non esiste Central Package Management.
  Non introdurlo senza richiesta esplicita.

---

## 3. Comandi rapidi

Eseguire dalla root del repository (`ITHelpdesk.sln`).

```powershell
# Ripristino, build e test
dotnet restore ITHelpdesk.sln
dotnet build ITHelpdesk.sln -c Release
dotnet test ITHelpdesk.sln -c Release

# Stile: verifica (CI) e correzione automatica
dotnet format ITHelpdesk.sln --verify-no-changes
dotnet format whitespace ITHelpdesk.sln

# API (Swagger su http://localhost:5253/swagger)
dotnet run --project src/Helpdesk.Api --launch-profile http

# Frontend Blazor WebAssembly (http://localhost:5254)
dotnet run --project src/Helpdesk.Web --launch-profile http

# Worker in loop
dotnet run --project src/Helpdesk.Worker

# Worker: un solo ciclo ed esce (utile per smoke test)
dotnet run --project src/Helpdesk.Worker -- --run-once

# Test di integrazione: richiede un PostgreSQL dedicato e la variabile
# HELPDESK_INTEGRATION_CONNECTION (vedi §12)
dotnet build tests/Helpdesk.IntegrationTests/Helpdesk.IntegrationTests.csproj -c Release
dotnet test tests/Helpdesk.IntegrationTests/Helpdesk.IntegrationTests.csproj -c Release

# Test E2E Playwright: progetto separato fuori da ITHelpdesk.sln, richiede
# PostgreSQL locale (database con "integration" nel nome) e Chromium
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/Helpdesk.E2ETests/install-browsers.ps1
$env:HELPDESK_INTEGRATION_CONNECTION = "Host=localhost;Port=5432;Database=helpdesk_integration;Username=helpdesk_app;Password=ScegliUnaPasswordSicura!"
dotnet test tests/Helpdesk.E2ETests/Helpdesk.E2ETests.csproj -c Release

# Migrazioni EF Core
dotnet ef migrations add NomeMigrazione --project src/Helpdesk.Infrastructure --output-dir Persistence/Migrations
dotnet ef database update --project src/Helpdesk.Infrastructure
dotnet ef migrations script --project src/Helpdesk.Infrastructure --output migrations.sql
```

Note:

- La build deve restare a **0 errori e 0 warning**.
- `migrations.sql` è ignorato da Git: non committarlo.
- I test unitari e frontend usano `ITHelpdesk.sln`; i progetti di integrazione ed E2E
  restano esclusi dalla soluzione proprio per non rendere `dotnet test ITHelpdesk.sln`
  dipendente da PostgreSQL o da un browser. La CI li invoca esplicitamente in job dedicati
  con service container PostgreSQL 18 e Chromium; non esegue test live contro Render o
  Neon a ogni push.
- La suite E2E avvia e ferma da sola API e frontend pubblicato su porte locali effimere,
  installa Chromium in `tests/Helpdesk.E2ETests/.playwright` (ignorato da Git) e usa solo
  un database locale con `integration` nel nome; non va mai eseguita contro Neon o Render.
- `dotnet format --verify-no-changes` deve uscire pulito prima di ogni commit.
- Se `dotnet format` segnala solo `FINALNEWLINE`, correggi con
  `dotnet format whitespace ITHelpdesk.sln`.

---

## 4. Setup locale

Prerequisiti:

- .NET SDK 10 (o superiore).
- PostgreSQL 18 in esecuzione su `localhost:5432`.
- `dotnet-ef`: `dotnet tool install --global dotnet-ef`.

Database e utente applicativo:

```sql
CREATE ROLE helpdesk_app LOGIN PASSWORD 'ScegliUnaPasswordSicura!';
CREATE DATABASE helpdesk OWNER helpdesk_app;
CREATE DATABASE helpdesk_integration OWNER helpdesk_app;
```

Connection string fuori dal repository, tramite **user-secrets** (obbligatorio per API e
Worker, che sono processi separati):

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=helpdesk;Username=helpdesk_app;Password=ScegliUnaPasswordSicura!" --project src/Helpdesk.Api
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=helpdesk;Username=helpdesk_app;Password=ScegliUnaPasswordSicura!" --project src/Helpdesk.Worker
```

Migrazioni e seed sono controllati da `Database:ApplyMigrationsOnStartup` e
`Database:SeedDemoData`. In locale i default sono `true`: il primo avvio crea schema,
ruoli e dati demo. In produzione il seed va disattivato e si usa
`Database:BootstrapAdmin` per creare un solo Admin da variabili d'ambiente. Con il seed
demo disattivato non esistono utenti demo: un visitatore può registrarsi autonomamente
dalla pagina pubblica `/register` e ottenere un account `UtenteBase`.
La durata dei refresh token si configura con `Jwt:RefreshTokenExpiryDays` (default 14).
La directory degli allegati si configura con `Attachments:StoragePath` (default `uploads`,
relativa alla content root dell'API) ed è esclusa da Git. Il limite per file è 10 MB.
L'email usa `Email:Provider` (`Console` o `Smtp`); SMTP si configura con
`Email:Smtp:*` tramite user-secrets o variabili d'ambiente, mai nel repository.
Esempio minimo per il Worker (valori placeholder, non credenziali reali):

```powershell
dotnet user-secrets set "Email:Provider" "Smtp" --project src/Helpdesk.Worker
dotnet user-secrets set "Email:Smtp:Host" "smtp.example.invalid" --project src/Helpdesk.Worker
dotnet user-secrets set "Email:Smtp:Port" "587" --project src/Helpdesk.Worker
dotnet user-secrets set "Email:Smtp:TlsMode" "StartTls" --project src/Helpdesk.Worker
dotnet user-secrets set "Email:Smtp:FromAddress" "helpdesk@example.invalid" --project src/Helpdesk.Worker
```

`UserName` e `Password` vanno impostati solo con credenziali proprie. In deploy usare
variabili `Email__Smtp__*`. La configurazione completa è nel README.

Il frontend usa `ApiBaseUrl` in `src/Helpdesk.Web/wwwroot/appsettings.json`. L'API accetta
l'origine del frontend tramite `Cors:AllowedOrigins` (default `http://localhost:5254` in
`src/Helpdesk.Api/appsettings.json`). Se cambi porta al frontend, aggiorna entrambi i file.
I token del frontend sono in `sessionStorage`, mai nei log.

Utenti demo creati dal seed:

| Ruolo | Email | Password |
|---|---|---|
| Admin | `admin@helpdesk.local` | `Admin123!` |
| Tecnico | `tecnico@helpdesk.local` | `Tecnico123!` |
| Utente Base | `utente@helpdesk.local` | `Utente123!` |

Queste credenziali sono volutamente nel repository (demo). Non riutilizzarle in produzione.

---

## 5. Architettura e regole di dipendenza

```text
Helpdesk.Domain          → nessuna dipendenza
Helpdesk.Application     → Domain (+ MediatR, FluentValidation, astrazioni EF Core)
Helpdesk.Infrastructure  → Application (implementa le interfacce)
Helpdesk.Api             → Application + Infrastructure (+ Worker hosted in produzione)
Helpdesk.Worker          → Application + Infrastructure (composition root)
Helpdesk.Web             → solo HTTP verso l'API; nessun riferimento a Domain/Application/Infrastructure
Helpdesk.UnitTests       → Domain + Application + Infrastructure + Worker (test del runner)
Helpdesk.WebTests        → Web (test componenti bUnit e servizi con dipendenze fake)
Helpdesk.IntegrationTests → Api (+ Application e Domain per i DTO usati nei test)
Helpdesk.E2ETests        → solo HTTP e browser Playwright (progetto separato, fuori soluzione)
```

Regole non negoziabili:

1. **Domain** non conosce EF Core, ASP.NET Core, MediatR o Infrastructure.
2. **Application** non referenzia Infrastructure né ASP.NET Core. Può usare EF Core solo
   tramite `IApplicationDbContext`, `DbSet` e `IQueryable` (scelta pragmatica già adottata).
3. **Infrastructure** implementa le interfacce di Application; non contiene regole di
   business, solo persistenza, Identity, JWT, email e servizi di sistema.
4. **Api** e **Worker** sono composition root: registrano i servizi e traducono input/output.
   Non spostare logica di business qui.
5. I controller non usano mai `AppDbContext` direttamente: chiamano solo `IMediator.Send(...)`.
6. Non creare un secondo `DbContext` o un secondo strato di mapping "parallelo".
7. Non violare le dipendenze "per far compilare": se serve un dato, aggiungi
   un'interfaccia in Application e implementala in Infrastructure.

---

## 6. Mappa del codice

```text
src/
├── Helpdesk.Domain/
│   ├── Common/Entity.cs                 # Id Guid generato in memoria
│   ├── Constants/Roles.cs               # Admin, Tecnico, UtenteBase (unica fonte)
│   ├── Entities/                        # Ticket, TicketComment, TicketAttachment, Asset, RefreshToken, AuditEvent
│   ├── Enums/                           # stati, priorità, categorie, AuditAction, AuditResourceType
│   └── Exceptions/DomainException.cs
├── Helpdesk.Application/
│   ├── <Area>/Commands/<Nome>/          # record + validator + handler nello stesso file
│   ├── <Area>/Queries/<Nome>/           # query + handler
│   ├── <Area>/Dtos/                     # DTO di risposta (record)
│   ├── <Area>/*Mapping.cs               # mapping entità → DTO
│   ├── Auth/                            # registrazione pubblica, creazione utenti Admin, login, refresh, logout, directory
│   ├── Audit/                           # DTO, mapping e query Admin dell'audit
│   ├── Common/Audit/                    # AuditTrail, AuditMetadata
│   ├── Common/Behaviors/                # ValidationBehavior (MediatR)
│   ├── Common/Interfaces/               # contratti verso l'infrastruttura
│   ├── Common/Models/                   # modelli condivisi
│   └── DependencyInjection.cs           # scansione assembly: niente registrazioni manuali
├── Helpdesk.Infrastructure/
│   ├── Persistence/AppDbContext.cs      # IdentityDbContext + IApplicationDbContext
│   ├── Persistence/Configurations/      # IEntityTypeConfiguration per entità (incluso AuditEvent)
│   ├── Persistence/Migrations/          # generate, non modificare a mano
│   ├── Persistence/DbInitializer.cs     # migrate + ruoli + bootstrap admin/seed opzionale
│   ├── Persistence/DatabaseOptions.cs   # migrazioni, seed demo e admin bootstrap
│   ├── Persistence/AppDbContextFactory.cs # contesto design-time per dotnet ef
│   ├── Persistence/Configurations/RefreshTokenConfiguration.cs
│   ├── Identity/ApplicationUser.cs
│   ├── Email/                           # EmailOptions, SmtpEmailService, selezione provider
│   ├── Security/                        # JwtSettings, JwtTokenService
│   ├── Services/                        # IdentityService, ConsoleEmailService, DateTimeProvider
│   ├── Storage/                         # IAttachmentStorage locale (file random, path sicuri)
│   └── DependencyInjection.cs
├── Helpdesk.Api/
│   ├── Controllers/                     # thin controller
│   ├── Contracts/Requests.cs            # body delle richieste HTTP
│   ├── Middleware/ExceptionHandlingMiddleware.cs
│   ├── Services/HttpContextCurrentUserService.cs
│   ├── Program.cs                       # composition root + pipeline + frontend statico + Worker hosted
│   └── Helpdesk.Api.http                # esempi pronti per VS Code / Visual Studio
├── Helpdesk.Worker/
│   ├── Program.cs                       # composition root standalone + --run-once
│   ├── DailyMaintenanceWorker.cs        # loop BackgroundService, riusato dall'API
│   ├── Services/MaintenanceRunner.cs    # logica riusabile del ciclo
│   ├── Services/SystemCurrentUserService.cs
│   └── WorkerOptions.cs
└── Helpdesk.Web/
    ├── Program.cs                       # HttpClient, DI auth, ApiBaseUrl assoluto o same-origin
    ├── App.razor                        # inizializzazione sessione + routing autorizzato
    ├── Layout/                          # MainLayout, NavMenu, LoginDisplay
    ├── Pages/                           # Home, Login, Register, Account, Ticket*, Asset*, Dashboard, Audit, Users
    ├── Shared/                          # loading, messaggi, badge ticket/asset, StatCard, errori
    ├── Services/                        # TokenStore, AuthService, AuthApiClient, HelpdeskApiClient, LocalReturnUrl
    ├── Models/                          # contratti API, modelli di presentazione e form auth/utenti
    └── wwwroot/appsettings.json         # ApiBaseUrl (unica configurazione)

Dockerfile                               # build Render: API + Worker in-process + Blazor statico
render.yaml                              # blueprint Render Free
deploy/                                  # runbook Render/Neon e smoke test PowerShell
docs/                                    # screenshot, matrice dei flussi utente e baseline
.github/workflows/ci.yml                 # build/unitari, format, integrazione PostgreSQL 18 ed E2E Playwright
.github/workflows/worker-heartbeat.yml   # risveglio giornaliero del Worker su Render free

tests/Helpdesk.UnitTests/
├── Domain/                              # regole di Ticket, TicketAttachment, Asset, RefreshToken, AuditEvent
├── Application/                         # validatori, handler con storage fake e audit
├── Infrastructure/                      # composizione email/SMTP e validazione JWT
└── Worker/                              # MaintenanceRunner con IEmailService fake

tests/Helpdesk.WebTests/
├── Infrastructure/                      # fake HttpMessageHandler, JSInterop, dati e contesto bUnit
├── Services/                            # TokenStore, TokenRefresher, HelpdeskApiClient, AuthService
├── Layout/                              # NavMenu, LoginDisplay
├── Pages/                               # Login, Register, Account, Ticket*, Asset*, Dashboard, Audit
└── Routing/                             # App, route protette e accesso negato

tests/Helpdesk.IntegrationTests/
├── Infrastructure/                      # factory, reset DB, helper HTTP
├── *EndpointTests.cs                    # test HTTP end-to-end (incluso audit)
└── Helpdesk.IntegrationTests.csproj     # fuori da ITHelpdesk.sln (job CI dedicato PostgreSQL 18)

tests/Helpdesk.E2ETests/
├── Infrastructure/                      # API client, server statico frontend, processi, DB, UI helper
├── *WorkflowTests.cs                    # scenari browser per ruolo, sessione, errori e mobile
├── E2EEnvironmentFixture.cs             # avvio/stop API+frontend, Chromium, cleanup
├── install-browsers.ps1                 # installazione ripetibile di Chromium
└── Helpdesk.E2ETests.csproj             # fuori da ITHelpdesk.sln (job CI dedicato Playwright)
```

---

## 7. Pattern CQRS: come aggiungere una funzionalità

### 7.1 Command (scrittura)

Un command è un `record` che implementa `IRequest<T>`; validator e handler stanno nello
stesso file, come nel resto del progetto.

```csharp
public sealed record DoSomethingCommand(Guid Id, string Value) : IRequest<Guid>;

public sealed class DoSomethingCommandValidator : AbstractValidator<DoSomethingCommand>
{
    public DoSomethingCommandValidator()
    {
        RuleFor(x => x.Value).NotEmpty().WithMessage("Il valore è obbligatorio.");
    }
}

public sealed class DoSomethingCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<DoSomethingCommand, Guid>
{
    public async Task<Guid> Handle(DoSomethingCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new ForbiddenAccessException("Devi essere autenticato.");

        // Regole di business nell'entità, non nell'handler.
        var entity = MyEntity.Create(request.Value, userId, clock.UtcNow);

        dbContext.MyEntities.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return entity.Id;
    }
}
```

### 7.2 Query (lettura)

- Usa `AsNoTracking()`.
- Restituisce DTO (`record`), mai entità.
- Non modifica lo stato e non chiama `SaveChangesAsync`.
- Applica sempre il filtro di visibilità dell'utente corrente.
- Mantieni i limiti già presenti (`Take(200)` ticket, `Take(500)` asset) per evitare
  risposte illimitate.

### 7.3 Controller

- Un'azione per endpoint, corpo di poche righe.
- `[Authorize]` a livello di classe; restrizioni di ruolo sulle singole azioni con
  `Roles.Admin` / `Roles.Technician` / `Roles.EndUser`.
- `[AllowAnonymous]` solo su login e registrazione.
- Nessun `try/catch`: le eccezioni diventano `ProblemDetails` nel middleware.
- Status code coerenti: `Ok`, `CreatedAtAction`, `NoContent`.

### 7.4 Registrazione

Tutto viene scoperto per assembly scanning (`AddApplication`, `AddInfrastructure`).
**Non** registrare manualmente handler o validatori.

### 7.5 Procedura completa per un nuovo endpoint

1. Se serve una nuova regola, aggiungi un metodo/validazione nell'entità di dominio e i
   relativi test.
2. Crea command/query + validator + handler nella cartella dell'area.
3. Aggiungi o estendi il DTO e il mapping.
4. Aggiungi l'azione nel controller (o un nuovo controller se è un'area nuova).
5. Se l'operazione è rilevante, aggiungi un evento con `AuditTrail.Record(...)` nello
   stesso `SaveChangesAsync` della modifica.
6. Se cambia lo schema, crea la migrazione e verifica l'aggiornamento del database.
7. Aggiungi i test di dominio/validator.
8. Aggiorna `README.md` e `Helpdesk.Api.http` se l'endpoint è visibile all'utente.
9. Build, test, format, smoke test con Swagger.
10. Un commit logico con messaggio Conventional Commits.

---

## 8. Regole di dominio

### Ticket

- Costruttore privato per EF Core; creazione tramite `Ticket.Create(...)`.
- Proprietà con setter privati: lo stato cambia solo tramite metodi.
- `AssignTo` assegna il tecnico e porta `New` → `InProgress`.
- `RefreshToken` contiene solo l'hash SHA-256 del token opaco, scadenza, revoca e hash
  del token sostitutivo. `IsActive` richiede non revocato e non scaduto; `Revoke` è
  idempotente.
- `ChangeStatus`:
  - è idempotente se lo stato non cambia;
  - un ticket `Closed` non può essere modificato;
  - `Resolved` e `Closed` richiedono note di risoluzione (esistenti o passate).
- `AddComment` crea il commento e aggiorna l'attività, ma rifiuta i ticket `Closed`.
- `AddAttachment` registra un `TicketAttachment`, aggiorna l'attività e rifiuta i ticket
  `Closed`.
- Un ticket `Closed` è di sola lettura: non accetta commenti, allegati, assegnazioni o
  cambi di stato (una richiesta di stato uguale a `Closed` resta un no-op idempotente).
  `AddComment`, `AddAttachment`, `AssignTo` e `ChangeStatus` lanciano `DomainException`,
  che il middleware traduce in `400 Bad Request` senza modificare il ticket né registrare
  eventi di audit.
- Ogni interazione aggiorna `UpdatedAtUtc` e `LastActivityAtUtc` tramite `Touch`.
- Il Worker usa `LastActivityAtUtc` per la chiusura automatica.

Stati: `New`, `InProgress`, `WaitingForUser`, `Resolved`, `Closed`.
Priorità: `Low`, `Medium`, `High`, `Critical`.

### TicketAttachment

- Metadati: ticket, autore, nome originale, content type, dimensione, chiave di storage e
  data UTC. Il contenuto binario non è nel database.
- Estensioni ammesse: `.png`, `.jpg`, `.jpeg`, `.gif`, `.pdf`, `.txt`, `.log`, `.csv`,
  `.docx`, `.xlsx`, `.zip`. Il content type deve essere compatibile con l'estensione.
- Dimensione massima: 10 MB (`TicketAttachment.MaxFileSizeBytes`).
- Il nome originale non può contenere separatori di percorso, segmenti `..` o caratteri
  di controllo; la chiave di storage è un nome semplice generato dal server.
- `IAttachmentStorage` vive in Application; `LocalAttachmentStorage` è l'implementazione
  locale in Infrastructure e non contiene regole di business.

### AuditEvent

- Evento immutabile con data UTC, attore opzionale, azione, tipo/ID risorsa e metadati JSON.
- Le azioni coperte sono ticket (creazione, assegnazione, cambio stato, commento, allegato),
  asset (creazione, assegnazione, rimozione assegnazione, cambio stato), login falliti e
  revoca esplicita del refresh token tramite logout. Per un'email non registrata il login
  fallito usa `ResourceType=Authentication` e `ResourceId=null`.
- Non contiene password, token, hash, contenuto file, descrizioni, commenti o note. Per
  l'upload di un allegato i metadati includono `attachmentId`, `contentType` e
  `sizeBytes`, non il nome file originale fornito dall'utente.
- Gli eventi sono append-only: non esistono endpoint di modifica/cancellazione e
  `AppDbContext.SaveChangesAsync` rifiuta gli stati `Modified`/`Deleted`.
- `AuditTrail.Record(...)` aggiunge l'evento al DbContext; il chiamante deve salvare
  nello stesso `SaveChangesAsync` della modifica. Il logout usa una transazione esplicita
  tramite `IApplicationDbContext.Database`.

### Asset

- `AssetTag` normalizzato in maiuscolo e unico; anche `SerialNumber` è unico.
- I campi opzionali vuoti o composti da spazi (`Manufacturer`, `Model`, `SerialNumber`)
  vengono normalizzati a `null`; i valori non vuoti sono trimmiati.
- `CreateAssetCommandHandler` rifiuta con `DomainException` (`400 Bad Request`) asset tag o
  seriali duplicati, senza aggiungere l'entità né registrare eventi di audit; gli indici
  univoci PostgreSQL restano come protezione dalle race condition.
- `PurchaseDate` è validata con `IDateTimeProvider` sulla data UTC odierna: oggi e le date
  passate sono ammesse, le date future sono rifiutate con `400 Bad Request`.
- Creazione tramite `Asset.Create(...)`, stato iniziale `Available`.
- `AssignTo` imposta `Assigned` e la data di assegnazione.
- `Unassign`, `MarkUnderRepair`, `MarkAvailable`, `Retire` gestiscono le transizioni.
- Un asset `Retired` non può essere assegnato, riparato o reso disponibile.
- `UpdateAssetStatusCommand` non accetta `Assigned` (si usa l'endpoint di assegnazione) e
  registra `AssetStatusChanged` solo quando lo stato cambia; anche `Unassign` senza
  assegnazione o su asset dismesso è un no-op senza eventi di audit.

Stati: `Available`, `Assigned`, `UnderRepair`, `Retired`.
Categorie: `Laptop`, `Desktop`, `Monitor`, `Phone`, `Peripheral`, `Other`.

### Tempo ed errori

- Il tempo arriva sempre da `IDateTimeProvider` (implementato da `DateTimeProvider`).
  Domain e Application non chiamano `DateTimeOffset.UtcNow` direttamente; il valore `now`
  viene passato ai metodi di dominio.
- Le violazioni di regole di business lanciano `DomainException`.
- Autenticazione mancante → `ForbiddenAccessException`; risorsa assente → `NotFoundException`.
- I messaggi sono in italiano, chiari e rivolti all'utente finale.

---

## 9. Persistenza ed EF Core

- `AppDbContext` estende `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>` e
  implementa `IApplicationDbContext`.
- La configurazione va in classi `IEntityTypeConfiguration<T>` dentro
  `Persistence/Configurations`; `OnModelCreating` si limita ad applicarle.
- Enum salvati come stringa (`HasConversion<string>()`), con lunghezza massima.
- Lunghezze, indici e unicità vanno dichiarati nella configurazione.
- `RefreshTokens` conserva `UserId`, hash SHA-256 (unico), date di creazione/scadenza,
  revoca e hash del token sostitutivo. Il valore opaco restituito al client non viene
  mai salvato in chiaro. La migrazione `AddRefreshTokens` crea la tabella omonima.
- `TicketAttachments` conserva solo i metadati e la chiave casuale dello storage; il file
  vive nella directory configurata, fuori dal database e fuori da Git. La migrazione
  `AddTicketAttachments` crea la tabella omonima con FK `TicketId` in cascata.
- `AuditEvents` è la tabella append-only dell'audit: azione e tipo risorsa sono salvati
  come stringa, con indici su data, azione, tipo, attore e coppia risorsa/ID. La migrazione
  `AddAuditEvents` crea la tabella omonima.
- Le migrazioni sono generate con `dotnet ef` e **non vanno modificate a mano**.
  Sono escluse dalle regole di stile in `.editorconfig`.
- `DbInitializer` deve restare idempotente: applica le migrazioni se abilitate, crea i
  ruoli mancanti e crea l'Admin bootstrap o i dati demo in base a `DatabaseOptions`.
- `AppDbContextFactory` serve a `dotnet ef` in design-time: non rimuoverlo.
- La connection string è obbligatoria: `AddInfrastructure` fallisce subito se manca.

---

## 10. API

- Rotte: `api/<risorsa>`, minuscolo, plurale.
- `[ApiController]` + `[Route(...)]` sul controller.
- Corpo delle richieste HTTP in `src/Helpdesk.Api/Contracts/Requests.cs` (record).
- DTO di risposta in `Helpdesk.Application/<Area>/Dtos`.
- Errori in formato RFC 7807 tramite `ExceptionHandlingMiddleware`; non gestire le
  eccezioni nei controller.
- Swagger è attivo solo in Development; lo schema Bearer permette il pulsante "Authorize".
- Login e registrazione restituiscono access token, refresh token e relative scadenze.
  L'email è limitata a 256 caratteri e i campi anagrafici a 100; gli errori di validazione
  sono `400 Bad Request` con `errors` per campo.
- `POST /api/users` è riservato agli Admin (`[Authorize(Roles = Roles.Admin)]`, ruolo
  ricontrollato nell'handler): crea un utente con ruolo `UtenteBase`, `Tecnico` o `Admin`
  (solo valori di `Roles.All`), valida email/password/campi con FluentValidation, rifiuta
  email duplicate con `400 Bad Request` (`errors.UserCreation`) e non restituisce né
  persiste token o refresh token per il nuovo utente. `CreateUserCommand` è distinto da
  `RegisterUserCommand`; entrambi condividono l'implementazione Identity di creazione
  utente, ma solo la registrazione pubblica genera una sessione. Il comando non modifica
  ruoli, non cancella utenti e non esegue reset password.
- `POST /api/auth/refresh` è anonimo, ruota il refresh token e rifiuta token scaduti,
  revocati o già usati. La rotazione è atomica anche con richieste concorrenti sullo
  stesso token.
- `POST /api/auth/logout` è anonimo e revoca solo il refresh token corrente.
- Gli allegati usano `GET/POST /api/tickets/{id}/attachments` e
  `GET /api/tickets/{id}/attachments/{attachmentId}/download`; l'upload è
  `multipart/form-data` con limite di 10 MB.
- `GET /api/assets/assignees` è riservato ad Admin e Tecnico, ricontrolla il ruolo
  nell'handler e restituisce solo `id`, `fullName` ed `email` di tutti gli utenti che
  `AssignAssetCommand` accetta. `GET /api/users` resta una directory separata: l'Admin
  vede tutti, il Tecnico solo i Tecnici, anche con filtro `role`; gli utenti creati da un
  Admin compaiono nelle directory ticket (`GET /api/users?role=Tecnico`) e asset
  (`GET /api/assets/assignees`) secondo queste stesse regole.
- `GET /api/audit` è riservato agli Admin, con filtri `action`, `resourceType`,
  `actorUserId`, `resourceId`, `fromUtc`, `toUtc` e paginazione `page`/`pageSize`
  (default 50, massimo 100). Una pagina oltre l'ultima restituisce una lista vuota;
  il calcolo dell'offset usa un intero a 64 bit per evitare overflow con `page` estremo.
- `GET /api/dashboard/summary` è riservato ad Admin e Tecnico e accetta `inactiveDays`
  tra 1 e 3650 (default 30); valori fuori intervallo restituiscono `400 Bad Request`.
- `/health` è taggato `System`; in Development il redirect `/` → `/swagger` è escluso
  dalla documentazione. In Production l'API serve il frontend Blazor da `wwwroot` e usa
  `MapFallbackToFile("index.html")` per le route SPA; `/api/*` e `/health` hanno precedenza.
- In Production la chiave JWT viene validata all'avvio: deve essere presente, lunga almeno
  32 caratteri e diversa dai valori di sviluppo.
- La policy CORS `Frontend` usa `Cors:AllowedOrigins`, aggiunge automaticamente
  `RENDER_EXTERNAL_URL` quando presente e espone l'header `Content-Disposition` così il
  frontend cross-origin conserva il nome originale nel download degli allegati. Resta
  comunque ristretta alle origini configurate.
- Dietro un reverse proxy va impostato `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` per
  mantenere schema e redirect corretti.
- L'avviso "Failed to determine the https port for redirect" con il profilo `http` è noto e
  innocuo.

### 10.1 Frontend Blazor WebAssembly

- Progetto `src/Helpdesk.Web`, SDK `Microsoft.NET.Sdk.BlazorWebAssembly`, senza
  riferimenti a Domain/Application/Infrastructure.
- Implementati shell, login, registrazione pubblica, profilo, logout, sessione scaduta e le
  aree Ticket, Asset, Dashboard e Audit:
  - `/login`, `/register` (anonime, con collegamenti bidireazionali);
  - `/tickets`, `/tickets/new`, `/tickets/{id}`;
  - `/assets`, `/assets/new` (solo Admin), `/assets/{id}`;
  - `/dashboard` (Admin/Tecnico);
  - `/users` (solo Admin, elenco/filtro e creazione utenti);
  - `/audit` (solo Admin, con filtri e paginazione).
- `Program.cs` configura un `HttpClient` con `ApiBaseUrl` letto da
  `wwwroot/appsettings.json`. Sono supportati sia un URL assoluto (`http://localhost:5253`)
  sia un valore same-origin (`/`), risolto contro l'indirizzo che ha servito Blazor. Nel
  deploy Render l'immagine sovrascrive `appsettings.json` con `ApiBaseUrl: "/"`. I
  componenti non contengono URL API hardcoded.
- `AuthApiClient` gestisce login, registrazione, refresh e logout; `HelpdeskApiClient`
  centralizza le chiamate autenticate, aggiunge il bearer, ritenta una volta dopo un
  refresh riuscito e traduce i `ProblemDetails` in `ApiException` con stato e errori per
  campo. Espone anche `GetUsersAsync`/`CreateUserAsync` per la pagina `/users`.
- La pagina pubblica `/register` raccoglie email, password, nome, cognome e reparto e non
  espone alcun campo ruolo: il payload inviato contiene solo quei cinque campi e il server
  crea esclusivamente un `UtenteBase`, rifiutando i ruoli elevati richiesti da anonimi.
- La pagina `/users` è visibile solo agli Admin (voce menu dedicata e route protetta) e
  permette elenco con filtro server-side per ruolo e creazione di `UtenteBase`, `Tecnico`
  o `Admin` tramite `POST /api/users`. Mostra errori FluentValidation per campo, messaggio
  dedicato per email duplicata e `401`/rete/timeout; impedisce il doppio submit. La
  password non viene mai mostrata negli errori, non viene registrata nei log, non viene
  restituita dall'API e il campo viene svuotato dopo ogni invio. Il client non salva alcun
  token del nuovo utente e non espone modifica ruoli, cancellazione o reset password.
- `AuthService.RegisterAsync` riusa il completamento sessione del login: salva la
  sessione, recupera `/api/auth/me`, aggiorna `AuthenticationState` e restituisce il
  profilo. Se il recupero del profilo fallisce (`401`, errore API, rete o timeout) la
  sessione locale viene cancellata, così non resta una sessione parzialmente valida.
- La registrazione mostra errori FluentValidation per campo, messaggio dedicato per email
  duplicata, `401`, rete non disponibile e timeout; il form ha stato di caricamento e
  impedisce il doppio submit. Login e registrazione si collegano reciprocamente preservando
  `returnUrl`.
- `LocalReturnUrl` normalizza la destinazione dopo login e registrazione: accetta solo
  percorsi locali e ignora URL esterni, protocol-relative (`//`), backslash e caratteri di
  controllo, tornando a `/account`. Un utente già autenticato che apre `/register` viene
  rediretto a `/account` come nel login.
- `TicketModels`, `AssetModels`, `DashboardModels`, `AuditModels` e i relativi enum del
  client rispecchiano solo il contratto JSON dell'API; le regole di dominio restano nel
  backend.
- Lista ticket con filtri server-side (`status`, `priority`, `assignedToMe`, `search`),
  dettaglio con commenti e allegati, creazione con validazione di presentazione. I
  controlli client non sostituiscono mai le regole del server.
- Assegnazione, cambio stato (con note di risoluzione quando richieste) e upload allegati
  sono mostrati solo ad Admin/Tecnico o ai ruoli autorizzati; il server ricontrolla
  comunque ruoli, visibilità e stato del ticket (un ticket chiuso è di sola lettura:
  commenti, allegati, assegnazioni e cambi di stato sono rifiutati dal dominio con
  `400 Bad Request`).
- Inventario asset con filtri server-side (`status`, `category`, `assignedToMe`, `search`),
  dettaglio, creazione Admin, assegnazione/rimozione e cambio stato per Admin/Tecnico.
  UtenteBase vede solo i propri asset e ha una vista di sola lettura; un asset dismesso è
  di sola lettura anche per Admin/Tecnico. Il form di assegnazione asset usa
  `GET /api/assets/assignees` (Admin/Tecnico, tutti gli utenti assegnabili con dati
  minimi); `TicketDetail` continua a usare `GET /api/users?role=Tecnico` e `Audit` la
  directory `GET /api/users` per Admin.
- Dashboard con i KPI restituiti da `GET /api/dashboard/summary` e la tabella dei ticket
  aperti più vecchi: nessun conteggio viene ricalcolato nel browser.
- Audit con filtri per azione, tipo risorsa, attore, ID risorsa e intervallo date,
  paginazione 10/25/50/100, metadati JSON richiudibili e link a ticket/asset. Il client non
  espone operazioni di modifica o cancellazione.
- Componenti riusabili in `Shared/`: `TicketStatusBadge`, `TicketPriorityBadge`,
  `AssetStatusBadge`, `StatCard`, `InlineAlert`, `FieldErrors`. Il download degli allegati
  usa `wwwroot/js/download.js` e `DotNetStreamReference`.
- `TokenRefresher` serializza i refresh, salva la nuova coppia ruotata e cancella la
  sessione se il refresh token è scaduto o rifiutato. Le richieste `401` concorrenti
  condividono un solo refresh; se il refresh fallisce per un errore di rete la sessione
  resta e `HelpdeskApiClient` propaga un errore transitorio che le pagine mostrano con
  retry, senza lasciare schermate vuote. Dopo un retry ancora `401` la sessione viene
  invalidata.
- `Login` e `Register` accettano come `returnUrl` solo percorsi locali: URL esterni,
  protocol-relative (`//`), backslash e caratteri di controllo vengono ignorati e si torna
  a `/account`.
- `TokenAuthenticationStateProvider` costruisce l'identità per la UI; non è una fonte di
  autorizzazione. `[Authorize]`, `AuthorizeView` e i menu per ruolo sono solo esperienza
  utente: il server ricontrolla sempre ruoli e visibilità.
- I token sono conservati in `sessionStorage` (non `localStorage`), non vengono mostrati
  nelle pagine e non vengono mai loggati. `sessionStorage` non protegge da XSS; per la
  produzione la scelta raccomandata resta HttpOnly/Secure/SameSite cookie con BFF.
- `App.razor` inizializza la sessione prima del routing, mostra il loading e gestisce la
  scadenza con redirect a `/login?expired=true`.
- CORS: la policy `Frontend` in `Program.cs` usa `Cors:AllowedOrigins`; default
  `http://localhost:5254`. Swagger e client non browser non richiedono CORS.
- I form di creazione ticket, creazione asset, creazione utenti e registrazione impediscono
  il doppio submit mentre la richiesta è in corso; i controlli client restano di
  presentazione e il server rivalida tutto.
- Convenzioni: componenti in `Pages/`, `Layout/`, `Shared/`; servizi auth e client API in
  `Services/`; contratti API e modelli di presentazione in `Models/`. Niente logica di
  dominio nel client.

Autorizzazione:

| Area | Regola |
|---|---|
| Registrazione | Anonima, crea solo `UtenteBase` |
| Creazione utenti | `POST /api/users` solo Admin, ruolo ricontrollato nell'handler; crea `UtenteBase`/`Tecnico`/`Admin` senza token |
| Pagina utenti | `/users` solo Admin; elenco/filtro e form di creazione, nessuna modifica ruoli/cancellazione/reset password |
| Refresh / Logout | Anonimi, autenticati dal refresh token opaco |
| Ruoli elevati | Solo un Admin autenticato può crearli |
| Ticket | Admin/Tecnico vedono tutto; `UtenteBase` solo i propri |
| Allegati | Stesse regole dei ticket; download solo dopo `TicketAccess` |
| Asset | Admin/Tecnico vedono tutto; `UtenteBase` solo i propri |
| Assegnatari asset | `GET /api/assets/assignees` solo Admin/Tecnico, ruolo ricontrollato nell'handler; UtenteBase/anonimi esclusi |
| Audit trail | Solo Admin, con paginazione e filtri |
| Dashboard | Admin/Tecnico |
| Creazione asset | Solo Admin |
| Assegnazioni e cambi stato | Admin/Tecnico |

I controlli di visibilità vanno replicati negli handler (`TicketAccess`), non solo negli
attributi del controller: le query sono raggiungibili anche da altri entry point.

---

## 11. Worker Service

- `DailyMaintenanceWorker` è un `BackgroundService` con `PeriodicTimer`.
- La logica vera sta in `MaintenanceRunner`, riusata anche da `--run-once` tramite
  `WorkerRunOnce.RunAsync`.
- `MaintenanceRunner` legge il tempo da `IDateTimeProvider`, non da
  `DateTimeOffset.UtcNow`, così i confini temporali sono testabili con un clock fisso.
- Con `Worker:Enabled=true` l'API registra `MaintenanceRunner` e
  `DailyMaintenanceWorker` in-process: è la modalità usata dal singolo Web Service Render.
  Il Worker standalone resta disponibile per l'esecuzione locale.
- Il Worker standalone usa `SystemCurrentUserService`: gli eventi di audit hanno
  `ActorUserId=null` e `ActorEmail=system@helpdesk.local`. Nel Worker hosted nell'API non
  esiste un `HttpContext`: `HttpContextCurrentUserService` restituisce valori nulli e
  l'audit ha attore nullo. È accettabile per le operazioni di sistema.
- Su Render free il servizio va in standby dopo 15 minuti: il Worker non è continuo.
  `.github/workflows/worker-heartbeat.yml` lo risveglia ogni giorno alle 08:00 UTC tramite
  `/health` e `Worker:RunOnStartup=true`.
- Ogni ciclo:
  1. chiude i ticket non `Closed` con `LastActivityAtUtc < now - InactiveTicketDays`
     (default 30), salvo `DisableAutoClose`; un ticket esattamente sul cutoff non viene
     chiuso e i ticket già `Closed` sono esclusi;
  2. invia il riepilogo giornaliero quando `now.Hour >= Worker:SummaryHourUtc` e non è già
     stato inviato nella stessa giornata UTC del processo.
- La chiusura automatica è idempotente: una seconda esecuzione non richiude né registra
  nuovi eventi di audit. Le note automatiche vengono aggiunte solo quando
  `ResolutionNotes` è vuoto; le note di risoluzione già presenti (anche su ticket
  `Resolved` o riaperti) non vengono sovrascritte. L'audit `TicketStatusChanged` usa
  `reason=inactive` e l'attore di sistema disponibile.
- Il riepilogo HTML codifica con `WebUtility.HtmlEncode` i valori controllati dagli utenti
  (titolo, nome assegnatario, oltre a priorità e stato). Se l'invio fallisce l'eccezione si
  propaga al chiamante: nel loop `DailyMaintenanceWorker` viene loggata senza fermare il
  servizio e il ciclo successivo ritenta, perché lo stato non viene marcato come inviato;
  in `--run-once` l'eccezione termina il processo in errore e il messaggio di completamento
  non viene scritto.
- **Limite noto:** il vincolo "una volta al giorno" è solo in memoria, quindi per processo.
  Un restart del processo può ripetere l'invio. Non esiste una tabella di stato Worker in
  questo step; la persistenza dello scheduler resta una scelta futura separata.
- Un errore in un ciclo viene loggato e non deve fermare il servizio.
- Il Worker non ha un utente HTTP: usa `SystemCurrentUserService`.
- Riusa command e query CQRS; non scrivere SQL o accessi diretti al DbContext.
- `IEmailService` ha due implementazioni in Infrastructure:
  - `ConsoleEmailService` (default, scrive nei log, usata da sviluppo e test);
  - `SmtpEmailService` (MailKit) selezionata con `Email:Provider=Smtp`.
- SMTP configura host, porta, `TlsMode`, credenziali, mittente e `TimeoutSeconds` tramite
  `Email:Smtp:*`. I segreti stanno solo in user-secrets o variabili d'ambiente.
- Un errore o timeout SMTP viene loggato senza corpo email, password o token; il loop del
  Worker continua e ritenta al ciclo successivo. `--run-once` termina in errore se l'invio
  non riesce. `MaintenanceRunner` e `DailyMaintenanceWorker` loggano solo metadati
  operativi, non il corpo del riepilogo né contenuti utente; `SmtpEmailService` non logga
  credenziali e i suoi errori di configurazione non includono password.
- Opzioni in `WorkerOptions` e `src/Helpdesk.Worker/appsettings.json`:
  `Enabled`, `InactiveTicketDays`, `SummaryHourUtc`, `SummaryRecipient`, `RunOnStartup`,
  `CheckIntervalMinutes`, `DisableAutoClose`.
- `Worker:DisableAutoClose=true` e `Worker:SummaryHourUtc=0` isolano un test manuale
  dell'email.

---

## 12. Test

### Automazione in CI e verifiche manuali

- **Automatiche a ogni push/PR verso `main` (`.github/workflows/ci.yml`):**
  - job **Build & unit tests**: restore, build Release di `ITHelpdesk.sln` con
    `--warnaserror`, poi test della soluzione (**212 unitari + 143 frontend bUnit**);
  - job **Format check**: `dotnet format --verify-no-changes` su `ITHelpdesk.sln`,
    `Helpdesk.IntegrationTests.csproj` e `Helpdesk.E2ETests.csproj`;
  - job **Integration tests (PostgreSQL 18)**: service container `postgres:18` con health
    check `pg_isready`, database dedicato `helpdesk_integration`, credenziali effimere del
    job e **133 test di integrazione**;
  - job **E2E tests (Playwright)**: service container `postgres:18` con health check,
    database `helpdesk_integration`, credenziali effimere del job, Chromium con dipendenze
    di sistema e **11 test E2E**; trace e screenshot vengono caricati come artefatto solo in
    caso di fallimento, dopo la rimozione di token e credenziali.
- **Manuali / non eseguiti a ogni push:**
  - smoke test live contro il deploy Render/Neon (`deploy/smoke-test.ps1`);
  - conferma del ciclo Worker nei log Render (serve accesso al pannello o alle API Render);
  - smoke test locale `--run-once` del Worker contro database reale;
  - smoke test locale della registrazione pubblica (14 controlli API) e del frontend;
  - smoke test locale della gestione utenti Admin (29 controlli API, incluso Swagger) e del
    frontend;
  - verifica finale end-to-end del 23 dicembre 2026: smoke API locale (117 controlli),
    smoke frontend browser (80 controlli), smoke live non distruttivo sul deploy pubblico
    (29 controlli), E2E ripetuta tre volte, migrazioni, seed idempotente e Worker
    `--run-once`;
  - revisione visiva e rigenerazione degli screenshot;
  - workflow separato `worker-heartbeat.yml`, eseguito solo su schedule o
    `workflow_dispatch`.

### Test unitari

- Framework: xUnit; Moq disponibile ma da usare solo quando serve davvero.
- Nomi nel formato `Metodo_Scenario_RisultatoAtteso`.
- Test di dominio in `tests/Helpdesk.UnitTests/Domain/`.
- Test di validatori/application in `tests/Helpdesk.UnitTests/Application/`.
- Usa date fisse e deterministiche (es. `new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)`).
- Niente database, rete, file system o `Thread.Sleep` nei test unitari.
- Ogni nuova regola di dominio o validator deve avere almeno un test.
- I test degli handler che usano storage devono usare fake/mock, mai il file system reale.
- I test email usano fake di `IEmailService` o verificano solo configurazione/composizione;
  non aprono connessioni SMTP reali.
- I test del Worker coprono `MaintenanceRunner` con `IDateTimeProvider` e `IEmailService`
  fake: auto-close abilitato/disabilitato, ticket esattamente sul cutoff e oltre il cutoff,
  esclusione dei `Closed`, seconda esecuzione senza duplicazioni, audit con attore di
  sistema, note automatiche aggiunte solo se necessarie e preservazione delle note
  esistenti su ticket `Resolved` e riaperti, invio prima/dopo `SummaryHourUtc`, una sola
  esecuzione nella stessa giornata del processo, giorno successivo, errore SMTP con retry
  al ciclo successivo, encoding HTML di titolo e nome assegnatario, log senza segreti né
  contenuto utente, comportamento di `--run-once` e gestione dell'errore nel loop.
- I test unitari coprono anche il comando Admin di creazione utenti: validazione di
  email/password/campi e ruoli limitati a `Roles.All`, autorizzazione Admin con rifiuto
  `ForbiddenAccessException` per Tecnico/UtenteBase, assenza di chiamate Identity per non
  Admin e nessun uso di `RegisterAsync`.
- Esegui sempre l'intera suite unitaria: attualmente 212 test, tutti verdi in Debug e Release.
- La CI esegue restore, build Release con `--warnaserror` e test di `ITHelpdesk.sln`
  (212 unitari + 143 frontend bUnit) su push/PR verso `main` nel job **Build & unit tests**.
  Il `--warnaserror` è applicato a `dotnet build`; il restore dopo l'aggiornamento di
  `Microsoft.Bcl.Cryptography` alla 10.0.16 non produce più l'avviso NU1903.

### Test frontend (bUnit)

- Progetto `tests/Helpdesk.WebTests`, incluso in `ITHelpdesk.sln`, SDK
  `Microsoft.NET.Sdk.Razor`, xUnit 2.9.3 + bUnit 2.15.2; niente Central Package Management.
- Usa `FakeHttpMessageHandler`, un `IJSRuntime` fake per `sessionStorage` e download, e
  l'autenticazione di test di bUnit (`AddAuthorization`) per i componenti; per i servizi
  usa le classi reali con dipendenze fake, senza nuove interfacce.
- Copre login, `returnUrl` locali e valori esterni/protocol-relative/backslash, logout,
  profilo, menu per ruolo, accesso negato alle route; `sessionStorage`
  assente/corrotto/bloccato, access token scaduto, refresh riuscito/rifiutato, errore di
  rete durante il refresh, richieste `401` concorrenti, un solo retry e assenza di token
  nei messaggi di errore; creazione ticket/asset con errori per campo e doppio submit,
  filtri e reset, risposte fuori ordine, stati loading/empty/error, pulsanti nascosti per
  ruolo, ticket `Closed` e asset `Retired`, note di risoluzione e form di assegnazione.
- I test non duplicano le regole di dominio nel client e non richiedono browser, rete,
  database o file system. Esegui `dotnet test ITHelpdesk.sln -c Release`: la suite
  comprende **212 test unitari + 143 test frontend bUnit**. I test frontend sono automatici
  in CI nel job **Build & unit tests** tramite `ITHelpdesk.sln`.
- La suite bUnit copre anche la registrazione pubblica: validazione client, payload senza
  campo `role`, salvataggio sessione e recupero profilo, `returnUrl` locali e valori
  esterni/protocol-relative/backslash, errori FluentValidation per campo, email duplicata,
  `401`, rete non disponibile, fallimento del recupero profilo con pulizia della sessione,
  doppio submit, redirect di un utente già autenticato e collegamenti bidirezionali con il
  login.
- La suite bUnit copre la pagina `/users` Admin: elenco con ruoli, stati
  loading/empty/error, filtro per ruolo e reset, validazione client, payload di creazione,
  errori per campo, email duplicata, doppio submit, svuotamento della password dopo l'invio,
  assenza di token/sessione del nuovo utente e accesso negato alla route per Tecnico e
  UtenteBase.

### Test di integrazione

- Progetto separato: `tests/Helpdesk.IntegrationTests`, volutamente fuori da `ITHelpdesk.sln`.
- Usano `WebApplicationFactory<Program>` e PostgreSQL reale; mai InMemory, SQLite o mock del DB.
- Database dedicato `helpdesk_integration`, mai il database di sviluppo `helpdesk`.
- `HELPDESK_INTEGRATION_CONNECTION` deve contenere il nome del database di test; il codice
  rifiuta nomi che non contengono `integration` o che puntano a `helpdesk`.
- All'avvio la fixture ricrea lo schema `public`, applica le migrazioni e carica il seed demo.
- I test API coprono health check, autenticazione (email duplicata, creazione Admin di
  ruoli elevati, ruolo sconosciuto, campi ai limiti, email oltre 256 caratteri, access
  token scaduto/non valido, refresh concorrente con lo stesso token, logout ripetuto e
  indipendenza dei dispositivi), rotazione/scadenza/revoca dei refresh token, visibilità
  ticket/asset per ruolo, creazione amministrativa utenti (`POST /api/users` per ogni ruolo
  creato da Admin con risposta senza token e senza refresh token persistiti, Tecnico e
  UtenteBase `403` su ogni ruolo, anonimo `401`, email duplicata, ruolo sconosciuto, campi
  vuoti/fuori limite e regressione delle directory ticket/asset), elenco utenti e filtro
  `role` per Admin/Tecnico, assegnatari
  asset (`GET /api/assets/assignees`: Tecnico trova e assegna un UtenteBase, Admin,
  UtenteBase `403`, anonimo `401`, soli campi minimi), flusso ticket, filtri singoli e
  combinati, ricerca case-insensitive, `assignedToMe` per ruolo, assegnazione a utente
  inesistente/non Tecnico o ticket chiuso, note obbligatorie per `Resolved`/`Closed`, no-op,
  riaperture da `Resolved` e immutabilità dei ticket `Closed` (commenti, assegnazioni,
  cambi stato e allegati rifiutati con assenza di effetti collaterali e audit), upload/
  elenco/download degli allegati (tutte le estensioni/MIME ammesse, campioni rifiutati,
  file vuoto, 10 MB esatti, 10 MB + 1, ticket chiuso con cleanup, `attachmentId` di altro
  ticket, file fisico mancante, autorizzazioni), asset (creazione solo Admin, normalizzazione
  dei campi opzionali, duplicati di tag/seriale con `400`, `PurchaseDate` odierna/futura,
  filtri e ricerca, visibilità UtenteBase, assegnazione/rimozione Admin e Tecnico, utente
  inesistente, transizioni consentite/rifiutate, `Assigned` vietato dall'endpoint di stato,
  no-op senza audit), dashboard (ruoli, KPI, esclusione di `Resolved`/`Closed` dove
  previsto, finestra 24 ore, soglia `inactiveDays` e validazione 1..3650), audit trail
  (eventi, filtri combinati e intervallo date, pagina oltre l'ultima, pagina `int.MaxValue`
  senza overflow, paginazione/date non valide `400`, autorizzazioni, assenza di segreti,
  testo libero e nome file originale; metadati allegato con soli `attachmentId`,
  `contentType`, `sizeBytes`), CORS (origine frontend ammessa, origine sconosciuta non
  ammessa ed esposizione di `Content-Disposition` nel download), autorizzazione per ruolo e
  principali errori HTTP. I test email sono unitari:
  la suite di integrazione usa il provider Console e non invia email reali.
- Comandi dedicati:
  `dotnet build tests/Helpdesk.IntegrationTests/Helpdesk.IntegrationTests.csproj -c Release`
  e `dotnet test tests/Helpdesk.IntegrationTests/Helpdesk.IntegrationTests.csproj -c Release`.
- Esegui anche `dotnet format tests/Helpdesk.IntegrationTests/Helpdesk.IntegrationTests.csproj --verify-no-changes`.
- Non aggiungere skip silenziosi: senza variabile o database la suite deve fallire con un
  messaggio azionabile.
- In CI gira automaticamente nel job **Integration tests (PostgreSQL 18)** con service
  container `postgres:18`, health check `pg_isready`, database `helpdesk_integration` e
  credenziali effimere del job; la connection string non punta a database esterni e non
  contiene segreti reali. Il job **Format check** verifica anche la formattazione di questo
  progetto.
- Stato attuale: **212 test unitari + 143 test frontend bUnit + 133 test di integrazione +
  11 test E2E Playwright**, tutti verdi.
  Baseline del 23 dicembre 2026: restore, build Release 0 errori/0 warning, suite iniziale
  61 unitari + 41 integrazione, `dotnet format` pulito su soluzione e progetto di
  integrazione, smoke test API locale con 22 controlli, Worker `--run-once` (3 ticket
  inattivi chiusi e riepilogo Console inviato) e smoke frontend dei ruoli demo Anonimo,
  UtenteBase, Tecnico e Admin.
  La matrice completa per ruolo, endpoint, route, casi limite e copertura è in
  `docs/user-flow-verification.md`.
- Bug e gap aperti registrati nella baseline, da correggere negli step successivi:
  - lo stato "una volta al giorno" del Worker è per processo: un restart può ripetere
    l'invio e la persistenza dello scheduler resta una scelta futura separata;
  - il ciclo del Worker live su Render non è confermato nei log perché non c'è accesso al
    pannello o alle API Render;
  - la suite E2E Playwright resta fuori da `ITHelpdesk.sln` ed è automatica in CI nel job
    dedicato; localmente resta opt-in e richiede PostgreSQL 18 e Chromium.
  - Verifica finale del 23 dicembre 2026 (commit `07f3600`, eseguita da zero): restore,
    build Release **0 errori/0 warning**, **212 unitari + 143 bUnit + 133 integrazione +
    11 E2E** verdi, E2E ripetuta **tre volte consecutive** senza flakiness, `dotnet format`
    pulito su soluzione e progetti esterni, `dotnet ef migrations
    has-pending-model-changes` senza modifiche pendenti, seed demo idempotente su due
    avvii API, Worker `--run-once` eseguito due volte con uscita 0 e riepilogo Console,
    smoke API locale con **117 controlli** (401/403, risorse altrui, ticket `Closed`, asset
    `Retired`, duplicati, input ai limiti, refresh riutilizzato/scaduto/concorrente,
    logout, download non autorizzato, nessun audit falso né file orfano), smoke frontend
    browser con **80 controlli** (Anonimo, due UtenteBase distinti, Tecnico, Admin, route
    negate, ticket chiuso, asset dismesso, logout, mobile) e smoke live non distruttivo
    sul deploy pubblico con **29 controlli** (account `UtenteBase` temporaneo creato da
    `/register`). Lo smoke live ha lasciato l'account `smoke-live-10ea1be34e@example.com`
    e il ticket `e184a51c-aae4-4900-913c-314ef9ae5832`; una prima esecuzione interrotta da
    un errore dello script di smoke aveva creato un ulteriore account
    `smoke-live-*@example.com` e un ticket `Smoke live finale *` (nessun cleanup
    disponibile). Lo smoke live completo con Admin non è stato eseguito perché non c'erano
    credenziali Admin fuori dal repository; i log Render del Worker restano da confermare
    esternamente. Lo screenshot `docs/swagger-overview.png` è stato rigenerato con
    `GET /api/assets/assignees` e `POST /api/users`.
  Il bug B-01 (commenti accettati sui ticket `Closed`) è stato corretto: l'invariante vive
  in `Ticket.AddComment`; i commenti sui ticket chiusi sono rifiutati con `400 Bad Request`
  senza modificare timestamp, commenti o audit.
  Il bug B-02 (Tecnico senza UtenteBase nel dropdown asset) è stato corretto con
  `GET /api/assets/assignees`, query CQRS `GetAssetAssigneesQuery` e DTO minimale; la
  protezione di `GET /api/users` è rimasta invariata e `TicketDetail`/`Audit` usano ancora
  i rispettivi endpoint.
  La gestione utenti Admin (B-05) è stata completata nel commit
  `feat(users): add admin user management`: `CreateUserCommand` è distinto da
  `RegisterUserCommand` e condivide con la registrazione pubblica solo l'implementazione
  Identity di creazione utente; `POST /api/users` è riservato agli Admin, accetta solo ruoli
  di `Roles.All`, gestisce email duplicate e input non validi e non restituisce né persiste
  token/refresh token per il nuovo utente. La pagina `/users` (solo Admin) espone elenco con
  filtro per ruolo e form di creazione; la password non viene loggata, restituita negli
  errori o salvata nello stato oltre il necessario e il campo viene svuotato dopo l'invio.
  Non sono state introdotte modifica ruoli, cancellazione o reset password.
  Nel commit `test(api): cover auth ticket and attachment boundaries` sono stati aggiunti
  i test sui confini di autenticazione, ticket e allegati, con storage fake nei test
  unitari e directory temporanea isolata nei test di integrazione. Sono stati corretti due
  casi limite scoperti durante la copertura: la registrazione con email oltre 256
  caratteri non causa più `500` ma `400` di validazione (anche il login restituisce errori
  per campo) e i metadati audit dell'upload non includono più il nome file originale.
  Nel commit `test(api): cover asset dashboard and audit workflows` è stata aggiunta la
  copertura completa di asset, dashboard e audit. I fix applicativi separati sono:
  `fix(assets): normalize blank optional fields`, `fix(assets): reject duplicate asset tags
  and serial numbers`, `fix(assets): validate purchase date with application clock`,
  `fix(dashboard): validate inactive days parameter` e `fix(audit): prevent pagination skip
  overflow`. I vincoli univoci PostgreSQL su asset tag e seriale sono stati mantenuti.
  Nel commit `test(worker): cover maintenance boundaries` è stata completata la copertura
  dei confini del Worker con `IDateTimeProvider` e `IEmailService` fake. I fix separati
  sono `fix(worker): use application clock in maintenance runner`,
  `fix(tickets): preserve resolution notes on auto close` e
  `fix(worker): encode user content in summary html`; il refactor di testabilità è
  `refactor(worker): make run-once and loop execution testable`. La chiusura automatica
  non sovrascrive più le note esistenti, il riepilogo HTML codifica i valori utente e
  l'errore SMTP viene ritentato al ciclo successivo; `--run-once` propaga l'errore. Lo
  stato una-volta-al-giorno resta in memoria e quindi per processo: un restart può
  ripetere l'invio, senza tabella di stato Worker in questo step.
  Nel commit `test(web): add component and session coverage` è stata aggiunta la suite
  `Helpdesk.WebTests` con xUnit + bUnit, inclusa in `ITHelpdesk.sln`: copre login,
  `returnUrl` sicuri, logout, profilo, menu per ruolo, route negate, `sessionStorage`
  assente/corrotto/bloccato, scadenza e refresh, richieste `401` concorrenti, un solo retry,
  errori senza token, creazione ticket/asset con errori per campo e doppio submit, filtri,
  reset, risposte fuori ordine, stati loading/empty/error, ticket `Closed`, asset `Retired`,
  note di risoluzione e form di assegnazione. I fix separati sono
  `fix(web): sanitize login return url`, `fix(web): handle transient refresh failures and
  coalesce refresh` e `fix(web): prevent duplicate create submissions`. Un `401` temporaneo
  durante il refresh ora mostra un errore con retry invece di lasciare una pagina vuota;
  le richieste `401` concorrenti condividono un solo refresh e dopo un retry ancora `401`
  la sessione viene invalidata.
  Nel commit `test(e2e): cover role-based browser workflows` è stata aggiunta la suite
  browser `Helpdesk.E2ETests` con Microsoft.Playwright 1.66.1, volutamente fuori da
  `ITHelpdesk.sln`: avvia e ferma API e frontend pubblicato su porte locali effimere,
  ricrea il database PostgreSQL locale `helpdesk_integration` (rifiuta host non locali e
  nomi senza `integration`), installa Chromium in `.playwright` (ignorato) e pulisce
  processi e directory temporanee anche in caso di errore. Copre deep link anonimo e
  ritorno dopo login; UtenteBase che crea ticket, commenta, carica/scarica un allegato e
  non vede ticket altrui o azioni manageriali; Tecnico che assegna/risolve un ticket, usa
  dashboard e assegna un asset a un UtenteBase; Admin che crea un asset, consulta/filtra/
  pagina l'audit e verifica i controlli riservati; logout con blocco delle route protette;
  viewport mobile; errore API con `ProblemDetails` e errore di rete con retry. I dati sono
  unici per esecuzione, i selettori sono accessibili e le attese sono Playwright; trace e
  screenshot vengono salvati solo su fallimento in `tests/Helpdesk.E2ETests/artifacts`
  (ignorato). La suite è stata eseguita tre volte consecutive senza flakiness. Il fix
  separato `fix(api): expose attachment filename header to frontend` espone
  `Content-Disposition` via CORS, così il download cross-origin conserva il nome file
  originale; l'integrazione verifica l'header esposto.
- La CI compila ed esegue `Helpdesk.WebTests` tramite `ITHelpdesk.sln` nel job
  **Build & unit tests**; lo smoke browser manuale resta disponibile per controlli
  visuali, mentre i flussi browser principali, le restrizioni per ruolo e le azioni
  riservate ad Admin e Tecnico sono coperti dalla suite E2E Playwright ed eseguiti
  automaticamente nel job **E2E tests (Playwright)** con PostgreSQL 18 come service
  container e Chromium. La CI non esegue test live contro Render o Neon.

### Test E2E (Playwright)

- Progetto separato `tests/Helpdesk.E2ETests`, volutamente fuori da `ITHelpdesk.sln`, così
  `dotnet test ITHelpdesk.sln` non richiede browser, API o PostgreSQL.
- Pacchetto gratuito `Microsoft.Playwright` 1.66.1, xUnit 2.9.3 e `Npgsql` 10.0.*; niente
  Docker locale, niente servizi a pagamento, nessuna esecuzione contro Neon o Render.
- Prerequisiti: PostgreSQL 18 locale e `HELPDESK_INTEGRATION_CONNECTION` impostata su un
  database il cui nome contiene `integration` (ad esempio `helpdesk_integration`). Il
  codice rifiuta host diversi da `localhost`/`127.0.0.1`/`::1`, il database `helpdesk` e
  nomi senza `integration`. La fixture ricrea lo schema `public` all'avvio.
- Comandi:
  - `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/Helpdesk.E2ETests/install-browsers.ps1`
    installa Chromium in `tests/Helpdesk.E2ETests/.playwright` (ignorato da Git); la fixture
    esegue comunque l'installazione automatica se il browser manca.
  - `dotnet build tests/Helpdesk.E2ETests/Helpdesk.E2ETests.csproj -c Release`
  - `dotnet test tests/Helpdesk.E2ETests/Helpdesk.E2ETests.csproj -c Release`
  - `dotnet format tests/Helpdesk.E2ETests/Helpdesk.E2ETests.csproj --verify-no-changes`
- La fixture pubblica API e frontend in una directory temporanea, sceglie due porte libere
  locali, avvia l'API con `Worker:Enabled=false`, `Attachments:StoragePath` temporaneo e
  CORS sull'origine del frontend di test, serve il frontend pubblicato con Kestrel e
  `appsettings.json` temporaneo, avvia Chromium headless e infine ferma tutto, termina
  l'albero di processi e cancella la directory temporanea anche in caso di errore. Trace e
  screenshot finiscono solo su fallimento in `tests/Helpdesk.E2ETests/artifacts` (ignorato
  da Git). Prima dell'upload l'archivio trace viene ripulito da token JWT, refresh token,
  header `Authorization` e password note (`E2EArtifactSanitizer`), così gli artefatti non
  contengono credenziali o dati sensibili. I test usano contesti browser isolati, dati
  unici per esecuzione, selettori accessibili (`GetByRole`, `GetByLabel`) e attese
  Playwright, senza sleep arbitrari.
- In CI gira automaticamente nel job **E2E tests (Playwright)** con service container
  `postgres:18`, health check `pg_isready`, database `helpdesk_integration`, credenziali
  effimere del job e installazione di Chromium con `playwright.ps1 install --with-deps
  chromium`; l'artefatto `e2e-failure-artifacts` viene caricato solo con `if: failure()`.
  Il job **Format check** verifica anche la formattazione di questo progetto. La suite è
  stata eseguita tre volte consecutive senza flakiness in locale; localmente resta opt-in.
- Scenari coperti (11 test): anonimo con deep link e ritorno dopo login; visitatore anonimo
  che si registra dalla pagina pubblica, crea un ticket, esce e rientra con le nuove
  credenziali; UtenteBase che crea un ticket, commenta, carica/scarica un allegato
  verificandone nome e contenuto, non vede ticket altrui né azioni manageriali; Tecnico che
  assegna e risolve un ticket, usa la dashboard e assegna un asset a un UtenteBase; Admin
  che crea un asset, consulta/filtra/pagina l'audit e verifica i controlli riservati; Admin
  che dalla pagina `/users` crea un nuovo Tecnico, verifica l'elenco e lo svuotamento della
  password, esce e accede con il nuovo account verificando ruolo, dashboard e accesso
  negato a `/users`; logout con successivo blocco delle route protette; viewport mobile con
  menu e navigazione; errore API `ProblemDetails` e errore di rete con recupero tramite
  retry.

---

## 13. Stile del codice

`.editorconfig` è la fonte di verità. `dotnet format --verify-no-changes` deve essere pulito.

- File UTF-8, newline finale, niente spazi a fine riga.
- Indentazione: 4 spazi per C#, 2 per JSON/YAML/XML/csproj/sln/http.
- Namespace file-scoped.
- `Nullable` e `ImplicitUsings` abilitati.
- `var` solo quando il tipo è ovvio dal lato destro.
- Niente `this.` se non necessario.
- Expression body solo per membri su una riga.
- Classi `sealed` per default; `record` per DTO, command e query.
- Primary constructor quando il costruttore è solo assegnazione di dipendenze.
- Nomi: `PascalCase` per tipi e membri pubblici, `camelCase` per parametri e locali,
  `_camelCase` per campi privati, `I` per le interfacce, suffisso `Async` per i metodi async.
- `CancellationToken` come ultimo parametro e sempre propagato.
- Commenti XML in inglese per membri pubblici non ovvi; messaggi utente e validazioni in italiano.
- Niente `#region`, codice commentato o `TODO` senza contesto.
- Non riformattare file non toccati nello stesso commit di una feature.

---

## 14. Git e commit

- Branch di lavoro: `main`. Dopo ogni unità di lavoro: commit e `git push origin main`.
- Formato **Conventional Commits**: `tipo(scope): descrizione`.
  Tipi usati: `feat`, `fix`, `refactor`, `test`, `docs`, `chore`, `ci`, `style`.
  Esempi reali:
  - `feat(api): expose REST endpoints with JWT security`
  - `refactor(api): tag health endpoint and hide root redirect from Swagger`
  - `docs: add README with architecture, setup and API reference`
- Oggetto in inglese, imperativo, minuscolo dopo i due punti, entro ~72 caratteri.
- Il corpo (se serve) spiega **perché**, non ripete il diff.
- **Un commit = un'unità logica**. Non un commit per file, non un commit per riga.
  Non mescolare refactor, feature e formattazione nello stesso commit.
- **Nessuna attribuzione AI**: niente `Co-authored-by`, niente "generated by", niente
  menzione di assistenti. La cronologia deve sembrare scritta da una persona.
- Non riscrivere la storia già pubblicata e non fare force-push su `main`.
- Tag e release solo se richiesti esplicitamente.
- `.gitattributes`: LF nel repository, CRLF nel checkout Windows. Non cambiare i line
  ending quando si modifica un file; l'avviso `LF will be replaced by CRLF` è normale.
- Immagini e binari sono marcati `binary`: non convertirli.
- Prima di chiudere: `git status` pulito e `main` allineato a `origin/main`.

---

## 15. Sicurezza

- Mai committare connection string, chiavi JWT, password o token.
  Usa user-secrets in locale e variabili d'ambiente in deploy.
- I valori `CHANGE_ME` in `appsettings.json` sono placeholder: non sostituirli con segreti reali.
- La chiave JWT HS256 deve essere lunga almeno 32 caratteri.
- I refresh token devono essere casuali, opachi, monouso e salvati solo come hash.
- La rotazione deve essere atomica: un token già revocato o scaduto non può generare
  una nuova coppia. Il logout revoca solo il token corrente, non gli altri dispositivi.
- Gli allegati devono usare una allowlist di estensioni/content type, un limite di 10 MB,
  nomi interni casuali e la validazione del percorso contro la directory configurata.
- Non usare mai il nome file fornito dal client come percorso e non servire file senza
  i controlli di visibilità del ticket.
- La directory `uploads` è esclusa da Git: non committare file caricati.
- L'audit non deve contenere password, token, hash, contenuto dei file o testo libero
  degli utenti; i metadati devono restare minimi e non sensibili.
- Gli eventi di audit sono append-only: non aggiungere endpoint o comandi di modifica.
- Le credenziali SMTP non vanno mai committate: usare user-secrets o variabili d'ambiente.
- I token del frontend vanno in `sessionStorage`, mai in log o URL; il client non è una
  fonte di autorizzazione. CORS deve restare limitato a `Cors:AllowedOrigins`.
- Non loggare token, password SMTP, contenuto dei file o dati sensibili.
- Valida sempre l'input con FluentValidation e con le invarianti di dominio.
- Non fidarti del client per ruoli, proprietario o stato: ricontrolla nell'handler.
- La registrazione pubblica crea solo `UtenteBase`; i ruoli elevati richiedono un Admin.
- La creazione amministrativa di utenti (`POST /api/users`, pagina `/users`) è riservata
  agli Admin, accetta solo ruoli di `Roles.All` e non restituisce né persiste token per il
  nuovo utente. La password non viene mai loggata, restituita o inclusa negli errori.
- Se un segreto finisce in un commit, consideralo compromesso e ruotalo.

---

## 16. Ambiente Windows: trappole note

- `psql` non è nel PATH:
  `C:\Program Files\PostgreSQL\18\bin\psql.exe`.
- `psql -c` tende a perdere le virgolette doppie: per SQL complesso usa un file `.sql`
  e `psql -f`.
- `gh` non è nel PATH: `C:\Program Files\GitHub CLI\gh.exe`.
- In PowerShell un comando nativo che scrive su stderr può restituire exit code 1 anche se
  è andato a buon fine (es. `git push`): controlla l'output, non solo l'exit code.
- La API usa la porta **5253**. Prima di riavviarla, libera la porta:
  `Get-NetTCPConnection -LocalPort 5253 -State Listen`.
- La console può mostrare le lettere accentate come `?` o `��`: i file sono UTF-8.
  Verifica i byte (`C3 A8` = `è`) prima di "correggere" un'encoding inesistente.
- I processi in background vanno fermati a fine lavoro; non lasciare API/Worker attivi.
- I segreti sono per progetto: configurare sia `Helpdesk.Api` sia `Helpdesk.Worker`.

---

## 17. Definition of Done

Prima di considerare concluso un task:

- [ ] `dotnet build ITHelpdesk.sln -c Release` → 0 errori, 0 warning.
- [ ] `dotnet test ITHelpdesk.sln -c Release` → tutti i test unitari verdi.
- [ ] Se il task tocca API, persistenza o autenticazione: test di integrazione eseguiti
      contro PostgreSQL con il comando dedicato.
- [ ] `dotnet format ITHelpdesk.sln --verify-no-changes` → pulito.
- [ ] Se cambia lo schema: migrazione creata e applicata; seed ancora idempotente.
- [ ] Se cambia l'API: Swagger aggiornato, `Helpdesk.Api.http` e README aggiornati.
- [ ] Smoke test manuale: login, refresh, logout, registrazione pubblica, gestione utenti
      Admin e pagina protetta del frontend; endpoint principale con JWT; `--run-once` del
      Worker quando toccato.
- [ ] Nessun segreto, file generato o artefatto (`bin/`, `obj/`, `*.log`) nel commit.
- [ ] Commit Conventional Commits, senza attribuzione AI, pushato su `origin/main`.
- [ ] Working tree pulito.

---

## 18. Cosa non fare

- Non violare la regola delle dipendenze per "far compilare".
- Non mettere logica di business in controller, middleware o Worker.
- Non usare `AppDbContext` nei controller o in Application.
- Non modificare a mano migrazioni o snapshot generati.
- Non aggiornare MediatR oltre 12.4.1.
- Non aggiungere Docker locale, servizi a pagamento o dipendenze inutili. Il `Dockerfile`
  Render è l'unica eccezione ammessa e non richiede Docker sul PC.
- Non committare `appsettings` con segreti reali.
- Non cambiare i line ending o riformattare l'intero repository.
- Non riscrivere la storia pubblicata né fare force-push su `main`.
- Non aggiungere attribuzioni AI ai commit.
- Non dichiarare "fatto" senza build, test e format verificati.

---

## 19. Deploy attivo Render + Neon

Il deploy portfolio è **attivo** su
<https://it-helpdesk-portfolio-2026.onrender.com>. La procedura completa è in
`deploy/README.md`; `README.md` contiene URL pubblico e runbook.

Architettura:

- un solo **Render Web Service free** costruito dal `Dockerfile` remoto;
- **API + Worker in-process + frontend Blazor** nello stesso processo/dominio;
- **Neon PostgreSQL Free** per il database;
- HTTPS, health check `/health`, CORS same-origin e rollback Render.
- URL pubblico: `https://it-helpdesk-portfolio-2026.onrender.com`; health:
  `https://it-helpdesk-portfolio-2026.onrender.com/health`.

Scelte obbligatorie di produzione:

- `Database__ApplyMigrationsOnStartup=true` (una sola istanza Render);
- `Database__SeedDemoData=false`: niente utenti, asset o ticket demo; un visitatore può
  creare autonomamente un account `UtenteBase` dalla pagina pubblica `/register`, mentre
  l'Admin resta quello creato da `Database__BootstrapAdmin`. Gli utenti aggiuntivi
  (UtenteBase, Tecnico o Admin) vanno creati on demand dall'Admin dalla pagina `/users` o
  da `POST /api/users`; non vengono creati account demo o persistenti non necessari;
- `Database__BootstrapAdmin__Email/Password`: unico Admin iniziale da variabili Render;
- `Jwt__Key` generata da Render, almeno 32 caratteri; l'app rifiuta i valori di sviluppo;
- `Worker__Enabled=true`, `Worker__RunOnStartup=true`, `Worker__SummaryHourUtc=7`;
- `Email__Provider=Console` per evitare invii reali; Render free blocca SMTP 25/465/587;
- `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`;
- `Attachments__StoragePath=/tmp/helpdesk-uploads` (effimero).

Limiti da non nascondere:

- Render free: 512 MB, 0.1 CPU, standby dopo 15 minuti, 750 ore/mese, filesystem effimero,
  nessun disco persistente, nessuna SLA. Il Worker non è continuo; l'heartbeat GitHub
  Actions lo risveglia una volta al giorno.
- Gli allegati in `/tmp` si perdono a restart/redeploy; per dati durevoli serve storage
  esterno o un piano a pagamento.
- Neon Free: 1 GB, 100 CU-ore/mese, 5 GB egress, scale-to-zero.
- Lo smoke test è in `deploy/smoke-test.ps1`; il 2 dicembre 2026 ha superato 22 controlli
  live su health, login, refresh, ticket, autorizzazioni per ruolo, dashboard, audit e logout.
  Il 3 dicembre 2026 la stessa suite è stata rieseguita in locale contro il seed demo
  (22/22), insieme al Worker `--run-once` e al frontend (login, ticket, asset, dashboard,
  audit). Swagger UI e screenshot sono stati verificati e rigenerati sullo stato attuale.
  Il 23 dicembre 2026 la verifica finale ha eseguito uno smoke live non distruttivo con un
  account `UtenteBase` temporaneo creato da `/register` (nessuna credenziale Admin
  disponibile fuori dal repository): 29 controlli superati su health, registrazione
  pubblica, profilo, login, refresh/riuso, ticket, `403` per ruolo, logout e indipendenza
  dispositivi. Residui sul deploy: account `smoke-live-10ea1be34e@example.com` e ticket
  `e184a51c-aae4-4900-913c-314ef9ae5832`, più un account `smoke-live-*@example.com` e un
  ticket `Smoke live finale *` creati da una prima esecuzione interrotta da un errore dello
  script di smoke. Non esiste cleanup: questi dati restano nel database Neon di deploy.
  Lo script completo `deploy/smoke-test.ps1` con Admin non è stato eseguito live in questa
  verifica; i flussi equivalenti sono coperti dallo smoke API locale (117 controlli) e
  dalle suite automatiche. Dopo il push del commit di documentazione va verificato
  `/health` live.
- Il ciclo Worker live va confermato nei log Render (`Worker avviato`, riepilogo Console):
  la verifica finale non ha accesso al pannello o alle API Render. L'heartbeat GitHub
  Actions risveglia il servizio e avvia il Worker in-process.
- Non inserire segreti in `render.yaml`, README, workflow o commit.

---

## 20. Idee future (solo se richieste)

- Storage oggetti gratuito per allegati persistenti (R2/S3) e SMTP compatibile col piano free.
- Persistenza dello stato dello scheduler Worker (una volta al giorno) per evitare invii
  duplicati dopo un restart del processo.
- Estensione della gestione utenti Admin con modifica ruoli, disattivazione o reset
  password, in uno step separato con regole e test dedicati.
- Conferma esterna dei log Worker su Render e monitoraggio del ciclo quando sarà
  disponibile accesso al pannello o alle API Render.

Ogni voce va implementata come unità logica separata, con test e commit dedicato.
