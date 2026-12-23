# Verifica dei flussi utente - baseline

Data della rilevazione: **23 dicembre 2026**.

Commit di partenza: `fa34ce9` (`main` allineato a `origin/main`, working tree pulito prima
della creazione di questo documento).

Questa è una fotografia della baseline: **nessun codice applicativo è stato corretto in
questo step**. I bug trovati sono registrati nella sezione "Bug e gap rilevati" e saranno
affrontati negli step successivi.

**Aggiornamento successivo:** il bug B-01 è stato risolto nel commit
`fix(tickets): make closed tickets read-only`. L'invariante vive in `Ticket.AddComment`:
un ticket `Closed` rifiuta commenti, allegati, assegnazioni e cambi di stato con
`400 Bad Request` (ProblemDetails) senza modificare `UpdatedAtUtc`/`LastActivityAtUtc`,
senza creare commenti e senza registrare eventi di audit. Anche il bug B-02 è stato
risolto con `GET /api/assets/assignees`, endpoint dedicato ad Admin e Tecnici che
restituisce i dati minimi degli utenti assegnabili; `GET /api/users` mantiene le
restrizioni precedenti.

**Aggiornamento successivo (confini autenticazione, ticket e allegati):** al termine di
quello step la suite contava **168 test unitari + 113 test di integrazione**. Il commit
`test(api): cover auth ticket and attachment boundaries` automatizza email duplicata,
creazione di ruoli elevati da Admin, ruolo sconosciuto, campi ai limiti, email oltre 256
caratteri, access token scaduto/non valido, refresh concorrente con lo stesso token,
logout ripetuto e indipendenza dei dispositivi; filtri e ricerca dei ticket,
`assignedToMe` per ruolo, assegnazioni negate, note obbligatorie, no-op, riaperture e
immutabilità dei ticket `Closed`; tutte le estensioni/MIME ammessi degli allegati,
campioni rifiutati, file vuoto, 10 MB esatti, 10 MB + 1, ticket chiuso con cleanup,
`attachmentId` di un altro ticket, file fisico mancante, autorizzazioni e cleanup dopo
errore di persistenza. Sono stati corretti due casi limite scoperti dalla copertura: le
email oltre 256 caratteri vengono rifiutate con `400` di validazione in registrazione e
login (commit `fix(auth): reject email addresses longer than 256 characters`) e i metadati
audit dell'upload non includono più il nome file originale (commit
`fix(audit): omit file name from attachment metadata`). Le righe della matrice sotto sono
aggiornate per riflettere la copertura dei flussi corretti.

**Aggiornamento successivo (asset, dashboard e audit):** il commit
`test(api): cover asset dashboard and audit workflows` completa la copertura dei flussi
asset, dashboard e audit. I fix applicativi separati sono: normalizzazione a `null` dei
campi opzionali vuoti o di soli spazi (`fix(assets): normalize blank optional fields`),
rifiuto con `400` di asset tag o seriale duplicati mantenendo gli indici univoci
PostgreSQL come protezione dalle race condition
(`fix(assets): reject duplicate asset tags and serial numbers`), validazione di
`PurchaseDate` tramite `IDateTimeProvider` (`fix(assets): validate purchase date with
application clock`), validazione di `inactiveDays` tra 1 e 3650
(`fix(dashboard): validate inactive days parameter`) e calcolo dell'offset audit a 64 bit
per evitare overflow con pagine estreme (`fix(audit): prevent pagination skip overflow`).
Lo smoke test locale dei flussi modificati ha superato 47 controlli; il Worker
`--run-once` ha inviato il riepilogo Console usando la query dashboard validata.

**Aggiornamento successivo (confini Worker):** al termine di quello step la suite contava
**188 test unitari + 113 test di integrazione**. Il commit
`test(worker): cover maintenance boundaries` copre `MaintenanceRunner` con
`IDateTimeProvider` e `IEmailService` fake: auto-close abilitato/disabilitato, ticket
esattamente sul cutoff e oltre il cutoff, esclusione dei `Closed`, seconda esecuzione
senza duplicazioni, audit con attore di sistema, note automatiche aggiunte solo se
necessarie e preservazione delle note esistenti su ticket `Resolved` e riaperti, invio
prima/dopo `SummaryHourUtc`, una sola esecuzione nella stessa giornata del processo,
giorno successivo, errore SMTP con retry al ciclo successivo, encoding HTML di titolo e
nome assegnatario, log senza segreti né contenuto utente, comportamento di `--run-once`
(esito, orario, errore) e gestione dell'errore nel loop. I fix separati sono
`fix(worker): use application clock in maintenance runner`,
`fix(tickets): preserve resolution notes on auto close` e
`fix(worker): encode user content in summary html`; il refactor di testabilità è
`refactor(worker): make run-once and loop execution testable`. Il vincolo
"una volta al giorno" resta in memoria e quindi per processo: un restart può ripetere
l'invio; non è stata introdotta una tabella di stato Worker e la persistenza dello
scheduler resta una scelta futura separata.

**Aggiornamento successivo (test frontend bUnit):** la suite attuale conta
**188 test unitari + 105 test frontend bUnit + 113 test di integrazione**. Il progetto
`tests/Helpdesk.WebTests` (xUnit + bUnit 2.15.2) è incluso in `ITHelpdesk.sln` e usa
`FakeHttpMessageHandler`, JSInterop fake e autenticazione di test. Copre login, `returnUrl`
locali e valori esterni/protocol-relative/backslash, logout, profilo, menu per ruolo,
accesso negato alle route, `sessionStorage` assente/corrotto/bloccato, access token
scaduto, refresh riuscito/rifiutato, errore di rete durante il refresh, richieste `401`
concorrenti, un solo retry e assenza di token nei messaggi di errore; creazione
ticket/asset con errori per campo e doppio submit, filtri e reset, risposte fuori ordine,
stati loading/empty/error, pulsanti nascosti per ruolo, ticket `Closed`, asset `Retired`,
note di risoluzione e form di assegnazione. I fix separati sono
`fix(web): sanitize login return url` (rifiuto di backslash e valori non locali),
`fix(web): handle transient refresh failures and coalesce refresh` (un `401` temporaneo
mostra un errore con retry invece di una pagina vuota, le richieste concorrenti condividono
un refresh e dopo un retry ancora `401` la sessione viene invalidata) e
`fix(web): prevent duplicate create submissions`. Lo smoke browser manuale ha verificato
redirect al login con `returnUrl`, login Admin, ticket, dashboard, audit, asset, profilo e
logout.

**Aggiornamento successivo (E2E Playwright):** la suite attuale conta **188 test unitari +
105 test frontend bUnit + 114 test di integrazione + 9 test E2E Playwright**, tutti verdi.
Il progetto `tests/Helpdesk.E2ETests` usa Microsoft.Playwright 1.66.1 ed è volutamente
fuori da `ITHelpdesk.sln`: avvia e ferma API e frontend pubblicato su porte locali effimere,
ricrea esclusivamente un database PostgreSQL locale con `integration` nel nome (rifiuta
host non locali, `helpdesk` e nomi senza `integration`), installa Chromium in `.playwright`
(ignorato) e pulisce processi e directory temporanee anche in caso di errore. Copre deep
link anonimo e ritorno dopo login; UtenteBase che crea ticket, commenta, carica/scarica un
allegato con nome e contenuto verificati e non vede ticket altrui o azioni manageriali;
Tecnico che assegna/risolve un ticket, usa dashboard e assegna un asset a un UtenteBase;
Admin che crea un asset, consulta/filtra/pagina l'audit e verifica i controlli riservati;
logout con blocco delle route protette; viewport mobile; errore API `ProblemDetails` ed
errore di rete con retry. I dati sono unici per esecuzione, i selettori accessibili e le
attese Playwright; trace e screenshot finiscono solo su fallimento in
`tests/Helpdesk.E2ETests/artifacts` (ignorato). La suite è stata eseguita tre volte
consecutive senza flakiness. Il fix separato `fix(api): expose attachment filename header
to frontend` espone `Content-Disposition` via CORS: prima il download cross-origin perdeva
il nome file originale e ricadeva su un nome generico.

**Aggiornamento successivo (pipeline CI):** il workflow `.github/workflows/ci.yml` esegue
automaticamente a ogni push/PR verso `main` quattro job separati: **Build & unit tests**
(188 unitari + 105 bUnit), **Format check** (`ITHelpdesk.sln`, IntegrationTests ed
E2ETests), **Integration tests (PostgreSQL 18)** (114 test con service container
`postgres:18`, health check `pg_isready` e database `helpdesk_integration` con credenziali
effimere del job) ed **E2E tests (Playwright)** (9 test con PostgreSQL 18 e Chromium;
trace e screenshot caricati solo su fallimento e ripuliti da token e credenziali). La suite
E2E resta fuori da `ITHelpdesk.sln` ma non è più solo opt-in: in CI è automatica. Non
vengono eseguiti test live contro Render o Neon a ogni push.

**Aggiornamento successivo (registrazione pubblica):** la suite attuale conta **188 test
unitari + 129 test frontend bUnit + 117 test di integrazione + 10 test E2E Playwright**,
tutti verdi. È stata aggiunta la pagina pubblica `/register`, anonima e collegata
bidirezionalmente a `/login`: raccoglie email, password, nome, cognome e reparto, non
espone alcun campo ruolo e crea esclusivamente un `UtenteBase`. `AuthService.RegisterAsync`
riusa il completamento sessione del login (salvataggio sessione, `GET /api/auth/me`,
aggiornamento `AuthenticationState`); email duplicata, errori FluentValidation per campo,
`401`, rete non disponibile e fallimento del recupero profilo vengono gestiti senza
lasciare una sessione parzialmente valida. Il form impedisce il doppio submit, login e
registrazione preservano `returnUrl` e accettano solo destinazioni locali sicure; un utente
già autenticato che apre `/register` viene rediretto a `/account` come nel login. In
produzione `Database:SeedDemoData=false`: non esistono utenti demo e un visitatore può ora
creare autonomamente il proprio account `UtenteBase` da `/register`, mentre l'Admin resta
quello creato da `Database:BootstrapAdmin`. Non sono stati aggiunti utenti demo reali né
credenziali nel repository. La suite bUnit copre i form e i casi di errore, quella di
integrazione copre payload pubblico senza ruolo, ruolo elevato rifiutato ed errori per
campo, e lo scenario E2E copre visitatore anonimo → registrazione → creazione ticket →
logout → nuovo login. Lo smoke test manuale del flusso API ha superato 14 controlli
(registrazione senza ruolo, solo `UtenteBase`, profilo, ticket, logout, refresh revocato,
nuovo login, email duplicata, ruolo Admin rifiutato e `401` senza token).

**Aggiornamento successivo (gestione utenti Admin):** la suite attuale conta **212 test
unitari + 143 test frontend bUnit + 133 test di integrazione + 11 test E2E Playwright**,
tutti verdi. È stata aggiunta la gestione utenti minima riservata agli Admin: comando
CQRS dedicato `CreateUserCommand` distinto dalla registrazione pubblica, che condivide con
essa solo l'implementazione Identity di creazione utente. `POST /api/users` è protetto da
`[Authorize(Roles = Roles.Admin)]`, ricontrolla il ruolo nell'handler, accetta solo ruoli di
`Roles.All`, valida email/password/campi con FluentValidation, gestisce email duplicate
(`400` con `errors.UserCreation`) e **non restituisce né persiste token o refresh token**
per il nuovo utente. La nuova pagina `/users` (voce menu e route visibili solo agli Admin)
offre elenco con filtro server-side per ruolo e form di creazione di UtenteBase, Tecnico o
Admin: gestisce errori per campo, email duplicata, `401`, rete/timeout e doppio submit; la
password non viene mai mostrata negli errori o nei log, non viene restituita dall'API e il
campo viene svuotato dopo ogni invio. Non sono state introdotte modifica ruoli,
cancellazione o reset password. In produzione non vengono creati account demo o persistenti
non necessari: gli utenti aggiuntivi sono creati on demand dall'Admin. Lo smoke test
manuale del flusso API ha superato **29 controlli** (Swagger, creazione di ogni ruolo senza
campi token, login dei nuovi account, accesso del nuovo Admin all'audit, email duplicata,
ruolo sconosciuto, campi obbligatori, `403` per Tecnico/UtenteBase, `401` anonimo e
regressione delle directory utenti/assegnatari asset). La copertura automatica include test
unitari su validator/handler, test bUnit della pagina e dei permessi di route, test di
integrazione per ogni ruolo creatore/creato, assenza di token e refresh token persistiti,
duplicati, input non validi e directory ticket/asset, e uno scenario E2E Admin che crea un
Tecnico dalla UI e accede con il nuovo account.

**Verifica finale end-to-end (23 dicembre 2026):** eseguita da zero sul commit `07f3600`
con restore pulito, build Release **0 errori/0 warning**, **212 test unitari + 143 test
frontend bUnit + 133 test di integrazione PostgreSQL + 11 test E2E Playwright** verdi. La
suite E2E è stata ripetuta **tre volte consecutive** senza flakiness (11/11 in ogni
esecuzione). `dotnet format --verify-no-changes` è pulito su `ITHelpdesk.sln`,
`Helpdesk.IntegrationTests.csproj` e `Helpdesk.E2ETests.csproj`. `dotnet ef migrations
has-pending-model-changes` non segnala modifiche pendenti. Il seed demo è stato verificato
idempotente su due avvii consecutivi dell'API locale (utenti, ruoli, asset, ticket, audit
e allegati invariati). Il Worker `--run-once` è stato eseguito due volte con uscita 0,
riepilogo Console inviato e conteggi invariati. Lo smoke API locale ha superato **117
controlli**, inclusi casi negativi: chiamate senza token (`401`), ruoli errati (`403`),
ticket/asset/allegati di un altro utente, ticket `Closed` di sola lettura, asset `Retired`,
duplicati utenti/asset/seriale, input ai limiti (email oltre 256, nome 101, password
corta), refresh token riutilizzato, scaduto e concorrente (una sola rotazione), logout
ripetuto e indipendenza dispositivi, download non autorizzato, `attachmentId` di altro
ticket, assenza di eventi audit falsi e di file orfani. Lo smoke frontend browser ha
superato **80 controlli** su Anonimo, due `UtenteBase` distinti, Tecnico, Admin, route
negate con "Accesso negato" o messaggio di risorsa non disponibile senza pagine vuote,
ticket chiuso e asset dismesso di sola lettura, logout con rimozione sessione e viewport
mobile. Lo smoke live non distruttivo sul deploy pubblico ha superato **29 controlli** con
un account `UtenteBase` temporaneo creato da `/register`; ha lasciato l'account
`smoke-live-10ea1be34e@example.com` e il ticket
`e184a51c-aae4-4900-913c-314ef9ae5832` (una prima esecuzione interrotta da un errore dello
script di smoke aveva creato un ulteriore account `smoke-live-*@example.com` e un ticket
`Smoke live finale *`). Lo smoke live completo con Admin non è stato eseguito perché le
credenziali Admin non erano disponibili fuori dal repository; i log Render del Worker
restano da confermare esternamente. Lo screenshot Swagger è stato rigenerato con
`GET /api/assets/assignees` e `POST /api/users`.

## Esito della baseline

Ambiente: Windows, .NET SDK `11.0.100` con target `net10.0`, PostgreSQL 18 locale attivo.
I test di integrazione hanno usato esclusivamente il database dedicato
`helpdesk_integration`; lo smoke test locale, il Worker e lo smoke frontend hanno usato il
database di sviluppo locale `helpdesk`. **Render e Neon non sono stati usati** per questa
baseline.

| Controllo | Comando / modalità | Risultato misurato |
|---|---|---|
| Restore | `dotnet restore ITHelpdesk.sln` | Completato, progetti aggiornati |
| Build Release | `dotnet build ITHelpdesk.sln -c Release` | **0 errori, 0 warning** |
| Test unitari | `dotnet test ITHelpdesk.sln -c Release --no-build` | **61 / 61 superati** |
| Test di integrazione | `dotnet test tests/Helpdesk.IntegrationTests/Helpdesk.IntegrationTests.csproj -c Release` | **41 / 41 superati** |
| Format soluzione | `dotnet format ITHelpdesk.sln --verify-no-changes` | Pulito |
| Format integrazione | `dotnet format tests/Helpdesk.IntegrationTests/Helpdesk.IntegrationTests.csproj --verify-no-changes` | Pulito |
| Smoke test API locale | `deploy/smoke-test.ps1` su `http://localhost:5253` | **22 / 22 controlli superati** |
| Worker | `dotnet run --project src/Helpdesk.Worker -c Release -- --run-once` | Uscita 0; **3 ticket inattivi chiusi**, riepilogo Console inviato |
| Smoke frontend - Anonimo | Browser su `http://localhost:5254` | Home e login raggiungibili; `/tickets` reindirizza a `/login?returnUrl=%2Ftickets` |
| Smoke frontend - UtenteBase | Login demo, area Ticket/Asset | Propri ticket visibili; creazione ticket e commento riusciti; ticket chiuso di sola lettura nella UI; elenco asset in sola lettura; Dashboard e Audit negati |
| Smoke frontend - Tecnico | Login demo, area Ticket/Asset/Dashboard | Coda completa visibile; controlli assegnazione/stato presenti; Dashboard caricata; Audit negato; dropdown asset limitato ai Tecnici (B-02, poi risolto) |
| Smoke frontend - Admin | Login demo, area Asset/Dashboard/Audit | Profilo e tutti i link di navigazione visibili; creazione asset riuscita; Dashboard caricata; Audit caricato (45 eventi); dropdown assegnatari asset con tutti gli utenti |

Osservazioni non bloccanti emerse nel browser in Development: richieste 404 per
`/favicon.ico` e `/_framework/dotnet-browser-tools/hot-reload-settings.json`; non
impediscono i flussi applicativi. Nessun token o password è stato riportato nei log o in
questo documento.

## Legenda della copertura

| Sigla | Significato |
|---|---|
| **A-U** | Test unitario automatico in `tests/Helpdesk.UnitTests` |
| **A-W** | Test frontend automatico xUnit + bUnit in `tests/Helpdesk.WebTests` |
| **A-I** | Test di integrazione automatico PostgreSQL in `tests/Helpdesk.IntegrationTests` |
| **A-E** | Test E2E browser Playwright in `tests/Helpdesk.E2ETests` (automatico in CI, opt-in in locale) |
| **M** | Verificato manualmente in questa baseline (smoke API, Worker o browser) |
| **—** | Copertura assente o non verificata in questa baseline |

Le suite **A-U**, **A-W**, **A-I** e **A-E** sono automatiche in CI: la soluzione
(`ITHelpdesk.sln`) copre unitari e bUnit nel job **Build & unit tests**, l'integrazione gira
nel job **Integration tests (PostgreSQL 18)** e gli scenari browser nel job **E2E tests
(Playwright)**; il job **Format check** verifica la formattazione di soluzione e progetti di
test fuori soluzione.

La copertura indica i casi **attualmente** verificati, non quelli desiderabili. I casi
limite non coperti sono elencati nella colonna dedicata e ripresi in "Bug e gap rilevati".

## Matrice dei flussi

### 1. Anonimo

| Area | Route / endpoint | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione | `/`, `/login`, `/register`; `POST /api/auth/register`, `POST /api/auth/login`, `POST /api/auth/refresh`, `POST /api/auth/logout` | Home, login e registrazione pubblica; registrazione pubblica come solo `UtenteBase`; login; rotazione refresh token; logout del token corrente | `GET /api/auth/me` senza token (`401`); registrazione con ruolo elevato (`403`); accesso alle aree protette | Email duplicata, creazione ruoli elevati da Admin, ruolo sconosciuto, campi ai limiti (100/101 caratteri, password 7/8, email >256), access token scaduto/non valido, refresh concorrente, logout ripetuto e indipendenza dispositivi coperti a integrazione; payload pubblico senza campo ruolo, ruolo Admin iniettato rifiutato senza creare utenti ed errori di validazione per campo coperti a integrazione; login, registrazione con payload senza ruolo, errori per campo, email duplicata, `401`, rete non disponibile, fallimento recupero profilo, `returnUrl` sicuri, doppio submit, redirect da autenticato, logout e sessione scaduta coperti da bUnit; deep link anonimo, ritorno dopo login e scenario registrazione → ticket → logout → nuovo login coperti da E2E Playwright; pagina `/register` disponibile con collegamenti bidirezionali al login | A-I, A-W, A-E, M |
| Route protette | `/account`, `/tickets`, `/tickets/new`, `/tickets/{id}`, `/assets`, `/assets/{id}`, `/assets/new`, `/dashboard`, `/audit`, `/users` | Nessuna: redirect a `/login?returnUrl=...` | Accesso diretto alle pagine | Redirect con `returnUrl` e accesso negato per ruolo coperti da bUnit; `returnUrl` esterno/protocol-relative/backslash viene ignorato e torna a `/account`; deep link anonimo e blocco delle route dopo logout coperti da E2E Playwright; `/users` negata a Tecnico e UtenteBase in bUnit/E2E | A-W, A-E, M |
| Ticket | `/api/tickets`, `/api/tickets/{id}`, `/api/tickets/{id}/comments`, `/api/tickets/{id}/attachments*` | Nessuna | Tutti gli endpoint rispondono `401` senza JWT | Endpoint principali senza token coperti dallo smoke API locale (117 controlli) e a integrazione; upload/download senza token coperti a integrazione e smoke | A-I, M |
| Asset | `/api/assets`, `/api/assets/{id}`, `/api/assets/{id}/assign`, `/api/assets/{id}/unassign`, `/api/assets/{id}/status`, `/api/assets/assignees` | Nessuna | Tutti gli endpoint rispondono `401` senza JWT, incluso l'elenco assegnatari | Tutti i verbi principali (`GET` elenco/dettaglio, `POST`, `PUT` assign/unassign/status) e `GET /api/assets/assignees` coperti a integrazione con `401` | A-I |
| Utenti e assegnatari asset | `GET/POST /api/users`, `GET /api/assets/assignees` | Nessuna | `401` senza JWT, incluso `POST /api/users` | Non esiste una directory pubblica né un endpoint assegnatari aperto; la creazione amministrativa è riservata agli Admin | A-I |
| Dashboard | `GET /api/dashboard/summary` | Nessuna | `401` senza JWT | — | A-I |
| Audit | `GET /api/audit` | Nessuna | `401` senza JWT | — | A-I |
| Worker | Nessuna route o endpoint | Nessuna | Non esposto agli utenti | È un processo/hosted service di sistema | — |

### 2. UtenteBase proprietario

| Area | Route / endpoint | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione e profilo | `/login`, `/account`; `POST /api/auth/login`, `POST /api/auth/refresh`, `POST /api/auth/logout`, `GET /api/auth/me` | Login, refresh, logout, lettura del proprio profilo | Creazione di utenti (`POST /api/users`); `GET /api/users`; pagina `/users` | Sessione in `sessionStorage` (assente/corrotto/bloccato), scadenza access token, refresh riuscito/rifiutato/errore di rete, richieste `401` concorrenti, profilo e logout coperti da bUnit; profilo e sessione coperti a integrazione; `POST /api/users` e `/users` negati (`403`/Accesso negato) coperti a integrazione, bUnit ed E2E Playwright | A-I, A-W, A-E, M |
| Ticket proprietario | `/tickets`, `/tickets/new`, `/tickets/{id}`; `GET/POST /api/tickets`, `GET /api/tickets/{id}`, `POST /api/tickets/{id}/comments` | Vedere solo i propri ticket, crearne di nuovi, leggere il dettaglio, commentare i propri ticket non chiusi | Assegnare (`403`), cambiare stato (`403`), vedere ticket altrui (`403`), commentare un ticket chiuso (`400` senza effetti collaterali) | La UI nasconde i commenti sui ticket chiusi e l'API li rifiuta nel dominio (B-01 risolto); commenti vuoti/lunghi, lunghezza massima 4000, ticket inesistente e assenza di effetti collaterali coperti a integrazione; filtri singoli/combinati, ricerca case-insensitive e `assignedToMe` per ruolo coperti a integrazione; creazione con errori per campo/doppio submit, filtri/reset, risposte fuori ordine, loading/empty/error e dettaglio senza form gestionali coperti da bUnit; creazione ticket, commento, ticket altrui nascosto e azioni manageriali assenti coperti da E2E Playwright; limite 200 non coperto | A-I, A-W, A-E, M |
| Allegati | `/api/tickets/{id}/attachments`, `/api/tickets/{id}/attachments/{attachmentId}/download` | Caricare, elencare e scaricare allegati dei propri ticket | Allegati di ticket altrui (`403`) | Upload su ticket chiuso rifiutato con cleanup; file vuoto, 10 MB esatti, 10 MB + 1, tutte le estensioni/MIME ammesse, campioni rifiutati, `attachmentId` di altro ticket, file fisico mancante e autorizzazioni upload/list/download coperti a integrazione; cleanup dopo errore di persistenza coperto a unità con storage fake; il form di upload è nascosto sui ticket `Closed` anche nella UI (bUnit); upload e download con nome file originale e contenuto verificati coperti da E2E Playwright (header `Content-Disposition` esposto via CORS, B-06 risolto) | A-U, A-I, A-W, A-E, M |
| Asset | `/assets`, `/assets/{id}`; `GET /api/assets`, `GET /api/assets/{id}` | Vedere solo gli asset assegnati a sé e il relativo dettaglio; vista di sola lettura | Creare asset (`403`), assegnare/rimuovere assegnazione/cambiare stato (`403`), vedere asset non assegnati a sé (`403`) | Visibilità con filtri/ricerca, dettaglio altrui `403` e operazioni manageriali `403` coperti a integrazione; l'asset dismesso non è assegnabile né visibile all'UtenteBase; vista di sola lettura e controlli nascosti coperti da bUnit; route manageriali negate e creazione asset nascosta coperti da E2E Playwright | A-I, A-W, A-E, M |
| Utenti | `GET/POST /api/users`, `GET /api/assets/assignees`; route `/users` | Nessuna | `403` su entrambi gli endpoint e su `POST /api/users`; pagina `/users` "Accesso negato" | Restrizione verificata a livello integrazione per directory, creazione utenti e assegnatari asset; route negata coperta da bUnit ed E2E Playwright | A-I, A-W, A-E |
| Dashboard | `/dashboard`; `GET /api/dashboard/summary` | Nessuna | Pagina "Accesso negato"; API `403` | Verificato nello smoke API e coperto a integrazione per ruolo; accesso negato alla route coperto da bUnit e da E2E Playwright | A-I, A-W, A-E, M |
| Audit | `/audit`; `GET /api/audit` | Nessuna | Pagina "Accesso negato"; API `403` | Accesso negato alla route coperto da bUnit e da E2E Playwright | A-I, A-W, A-E, M |
| Worker | Nessuna route | Subisce la chiusura automatica dei propri ticket inattivi e vede l'effetto nell'elenco/dettaglio | Non avvia/configura il Worker dal frontend | Soglia, cutoff, esclusione `Closed`, note automatiche e audit di sistema coperti a unità; il Worker live su Render resta un caveat esterno | A-U, M |

### 3. Altro UtenteBase

| Area | Route / endpoint | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione e profilo | Come UtenteBase proprietario | Login, refresh, logout, proprio profilo | Ruoli elevati | Stessi limiti del proprietario | A-I, M |
| Ticket altrui | `/tickets/{id}`; `GET /api/tickets/{id}`, commenti e allegati | Nessuna sui ticket di altri | Dettaglio (`403`), commenti (`403`), elenco/download allegati (`403`), upload (`403`) | Dettaglio, commenti, elenco/download e upload verso ticket altrui coperti a integrazione e smoke API locale; il deep link browser mostra "Ticket non disponibile" senza pagina vuota (smoke frontend) | A-I, M |
| Asset altrui | `/assets/{id}`; `GET /api/assets/{id}` | Vedere solo i propri asset | Dettaglio di asset non assegnati a sé (`403`); operazioni manageriali (`403`) | Dettaglio, visibilità e operazioni manageriali coperti a integrazione e smoke API; il deep link browser mostra "Asset non disponibile" senza pagina vuota (smoke frontend) | A-I, M |
| Utenti, Dashboard, Audit, assegnatari | `GET/POST /api/users`, `GET /api/assets/assignees`, `GET /api/dashboard/summary`, `GET /api/audit`; route `/dashboard`, `/audit`, `/users` | Nessuna | API `403`; pagine "Accesso negato" | `GET /api/assets/assignees` verificato `403` a integrazione; dashboard `403` coperta a integrazione; `GET /api/users`, `POST /api/users` e `GET /api/audit` coperti; route `/users` negata in bUnit/E2E | A-I (utenti, assegnatari, dashboard, audit), A-W, A-E, M (pagine) |
| Worker | Nessuna route | Subisce le stesse regole del Worker | — | Stesse regole del Worker coperte a unità per cutoff, esclusione `Closed` e note automatiche | A-U |

### 4. Tecnico

| Area | Route / endpoint | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione e profilo | `/login`, `/account`; endpoint auth | Login, refresh, logout, profilo | Creazione utenti (`POST /api/users`), creazione asset, audit, pagina `/users` | Login, logout, profilo, menu per ruolo e sessioni/refresh coperti da bUnit; `POST /api/users` `403` per ogni ruolo e `/users` negata coperti a integrazione, bUnit ed E2E Playwright | A-I, A-W, A-E, M |
| Ticket | `/tickets`, `/tickets/new`, `/tickets/{id}`; `GET/POST /api/tickets`, `GET /api/tickets/{id}`, `PUT /api/tickets/{id}/assign`, `PUT /api/tickets/{id}/status`, `POST /api/tickets/{id}/comments` | Vedere tutta la coda; creare ticket; commentare i ticket non chiusi; assegnare a un Tecnico; cambiare stato con note quando richieste | Accedere all'audit (`403`); creare asset (`403`); assegnare a utenti non Tecnici (errore di dominio); modificare o commentare un ticket chiuso (`400` senza effetti collaterali) | Filtri singoli/combinati, ricerca case-insensitive, `assignedToMe`, assegnazione a utente inesistente/non Tecnico o ticket chiuso, note obbligatorie, lunghezza 2000, no-op, riaperture da `Resolved` e immutabilità `Closed` coperti a integrazione con assenza di effetti collaterali/audit; commento su ticket chiuso coperto per ruolo; filtri/reset, risposte fuori ordine, loading/empty/error, form assegnazione e note di risoluzione, ticket `Closed` di sola lettura coperti da bUnit; assegnazione e risoluzione con note coperti da E2E Playwright | A-U, A-I, A-W, A-E, M |
| Allegati | `/api/tickets/{id}/attachments*` | Elencare e scaricare allegati di qualunque ticket; caricare su ticket non chiusi | Allegati su ticket chiuso (dominio), ticket inesistente (`404`) | Superficie completa coperta a integrazione: estensioni/MIME ammessi, campioni rifiutati, file vuoto, 10 MB esatti, 10 MB + 1, ticket chiuso con cleanup, `attachmentId` di altro ticket, file fisico mancante, autorizzazioni upload/list/download e cleanup dopo errore di persistenza | A-U, A-I, M |
| Asset | `/assets`, `/assets/{id}`; `GET /api/assets`, `GET /api/assets/{id}`, `GET /api/assets/assignees`, `PUT /api/assets/{id}/assign`, `PUT /api/assets/{id}/unassign`, `PUT /api/assets/{id}/status` | Vedere tutto l'inventario; trovare e assegnare qualunque utente esistente (inclusi gli UtenteBase) tramite l'elenco dedicato; rimuovere assegnazione; cambiare stato tra Disponibile, In riparazione e Dismesso | Creare asset (`403`); impostare lo stato `Assigned` tramite endpoint stato (validazione); usare `GET /api/users` come directory completa | B-02 risolto e coperto; filtri/ricerca, visibilità, assegnazione/rimozione Admin e Tecnico, utente inesistente, transizioni consentite/rifiutate, asset dismesso e no-op senza audit coperti a integrazione; duplicati tag/seriale rifiutati con `400` e normalizzazione campi opzionali coperti; filtri/reset, risposte fuori ordine, form assegnazione/rimozione, stato senza `Assigned`, asset `Retired` di sola lettura coperti da bUnit; assegnazione di un asset a un UtenteBase tramite elenco dedicato coperta da E2E Playwright | A-I, A-U, A-W, A-E, M |
| Utenti | `GET/POST /api/users`; route `/users` | Vedere solo i Tecnici, anche con filtro `role`; nessun accesso a directory completa | `POST /api/users` `403` per ogni ruolo; `role=Admin` e `role=UtenteBase` restituiscono elenco vuoto; pagina `/users` "Accesso negato" | Restrizione coperta a integrazione per directory e creazione; route negata coperta da bUnit ed E2E Playwright; il flusso asset usa l'endpoint dedicato `GET /api/assets/assignees` | A-I, A-W, A-E |
| Dashboard | `/dashboard`; `GET /api/dashboard/summary` | Vedere KPI e ticket aperti più vecchi; pulsante Aggiorna | `inactiveDays` fuori dall'intervallo 1..3650 (`400`) | Ruoli, KPI, esclusione `Resolved`/`Closed` dove previsto, finestra 24 ore, soglia `inactiveDays` e validazione coperti a integrazione; validatore coperto a unità; loading/empty/error, KPI e aggiornamento coperti da bUnit; dashboard con KPI e aggiornamento coperta da E2E Playwright | A-I, A-U, A-W, A-E, M |
| Audit | `/audit`; `GET /api/audit` | Nessuna | Pagina "Accesso negato"; API `403` | Accesso negato alla route coperto da bUnit e da E2E Playwright | A-I, A-W, A-E, M |
| Worker | Nessuna route | Subisce/beneficia delle operazioni del Worker sui ticket | — | Stesse regole del Worker coperte a unità per cutoff, esclusione `Closed` e note automatiche | A-U, M |

### 5. Admin

| Area | Route / endpoint | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione e profilo | `/login`, `/account`, `/users`; endpoint auth | Login, refresh, logout, profilo; creare UtenteBase/Tecnico/Admin da `/users` o `POST /api/users` senza ricevere token per il nuovo utente | — | La creazione amministrativa è un comando dedicato distinto dalla registrazione pubblica: `201` con `UserDto` senza token/refresh token, email duplicata `400`, ruoli limitati a `Roles.All`, password mai loggata/restituita e campo svuotato dopo l'invio; nessun account demo persistente creato in produzione | A-U, A-I, A-W, A-E, M |
| Ticket | Tutte le route/endpoint ticket, inclusi assegnazione e cambio stato | Tutte le operazioni del Tecnico, più visibilità completa sui ticket non chiusi | Commentare o modificare un ticket chiuso (`400` senza effetti collaterali) | Commento su ticket chiuso rifiutato dal dominio (B-01 risolto) e coperto a integrazione; filtri, note, transizioni, no-op, riaperture e verifica assenza di effetti collaterali/audit coperti a integrazione; dettaglio ticket `Closed` di sola lettura, form assegnazione e note di risoluzione coperti da bUnit | A-I, A-W, M |
| Allegati | `/api/tickets/{id}/attachments*` | Elenco, upload e download su qualunque ticket non chiuso | Upload su ticket chiuso | Stessi casi limite del Tecnico coperti a integrazione con storage temporaneo isolato | A-U, A-I, M |
| Asset | `/assets`, `/assets/new`, `/assets/{id}`; `GET/POST /api/assets`, `GET /api/assets/assignees`, `PUT /api/assets/{id}/assign`, `PUT /api/assets/{id}/unassign`, `PUT /api/assets/{id}/status` | Vedere tutto; creare asset; assegnare a qualunque utente; rimuovere assegnazione; cambiare stato; dropdown assegnatari da `/api/assets/assignees` con tutti gli utenti | Stato `Assigned` tramite endpoint stato (`400` di validazione) | Creazione Admin/non Admin, normalizzazione campi opzionali, duplicati tag/seriale con `400` senza persistenza, `PurchaseDate` oggi/futura con clock applicativo, filtri/ricerca, transizioni complete, asset dismesso e no-op senza audit coperti a integrazione e unità; indici univoci PostgreSQL mantenuti; creazione con errori per campo/doppio submit, filtri/reset, risposte fuori ordine, form assegnazione e asset `Retired` coperti da bUnit; creazione asset e controlli riservati coperti da E2E Playwright | A-I, A-U, A-W, A-E, M |
| Utenti | `/users`; `GET/POST /api/users`, `GET /api/assets/assignees` | Elenco completo con filtro `role` su `/api/users` e pagina `/users`; creazione di UtenteBase, Tecnico o Admin da `/users` o `POST /api/users` senza token; `/api/assets/assignees` per il form asset | Modifica ruoli, cancellazione e reset password non disponibili in questo step; ruoli fuori da `Roles.All` e input non validi rifiutati con `400` | `GET /api/users` usato da Audit e directory ticket/asset; creazione per ogni ruolo con assenza di token/refresh token persistiti, duplicati, input non validi, `403` per non Admin e regressione directory coperti a integrazione; pagina con elenco/filtro/form, errori, doppio submit e svuotamento password coperta da bUnit; scenario Admin crea Tecnico e nuovo account accede coperto da E2E Playwright; l'endpoint assegnatari resta minimale (`id`, `fullName`, `email`) | A-U, A-I, A-W, A-E, M |
| Dashboard | `/dashboard`; `GET /api/dashboard/summary` | Vedere KPI e ticket aperti più vecchi | `inactiveDays` fuori dall'intervallo 1..3650 (`400`) | Ruoli, KPI, esclusioni, finestre temporali e validazione coperti a integrazione; validatore coperto a unità; pagina, KPI, loading/empty/error e aggiornamento coperti da bUnit | A-I, A-U, A-W, M |
| Audit | `/audit`; `GET /api/audit` | Consultare eventi, filtrare per azione/risorsa/attore/ID/data, paginare 10/25/50/100 | Modificare o cancellare eventi (non esistono endpoint; `DbContext` rifiuta update/delete); pagine/dimensioni/date non valide (`400`) | Filtri combinati, intervallo date inclusivo, pagina oltre l'ultima, pagina `int.MaxValue` senza overflow, limiti `pageSize` 1/100 e 0/101, assenza di segreti e testo libero (inclusi asset e metadati allegato con soli `attachmentId`/`contentType`/`sizeBytes`) coperti a integrazione; validatore coperto a unità; filtri/reset, validazione filtri, paginazione, loading/empty/error e accesso negato alla route coperti da bUnit; consultazione, filtro per azione/risorsa, paginazione e assenza di controlli di modifica coperti da E2E Playwright | A-I, A-U, A-W, A-E, M |
| Worker | Nessuna route | Configurazione tramite `Worker:*`; osserva gli eventi di audit con attore di sistema (standalone) o nullo (hosted API) | — | Il controllo live dei log Render resta un caveat esterno; in locale `--run-once` riuscito; confini Worker coperti a unità | A-U, M |

### 6. Sistema / Worker

| Area | Route / endpoint / comando | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione | Nessuna route HTTP; `SystemCurrentUserService` | Eseguire operazioni di sistema senza utente HTTP | Non autenticarsi come utente | Gli eventi di audit del Worker standalone usano `ActorUserId=null` e `ActorEmail=system@helpdesk.local`; nel Worker hosted nell'API senza `HttpContext` l'attore è nullo | A-U, M |
| Ticket | `CloseInactiveTicketsCommand` e `GetTicketsQuery` tramite MediatR | Chiudere i ticket non `Closed` con `LastActivityAtUtc < now - InactiveDays`; registrare audit `TicketStatusChanged` con `reason=inactive` | Non toccare i ticket `Closed`; non usare SQL diretto né `DbContext` nel Worker | Cutoff esatto (`==`) non chiuso e oltre il cutoff chiuso, esclusione `Closed`, `DisableAutoClose`, seconda esecuzione senza duplicazioni, audit con attore di sistema, note automatiche solo se mancanti e preservazione delle note esistenti su `Resolved` e ticket riaperti coperti a unità | A-U, M |
| Riepilogo giornaliero | `GetDashboardSummaryQuery`, `IEmailService`, `MaintenanceRunner` | Inviare una volta al giorno dopo `SummaryHourUtc` a `SummaryRecipient` con provider Console o SMTP | Inviare prima dell'orario configurato; inviare due volte nello stesso processo nella stessa giornata | Lo stato "una volta al giorno" è in memoria/per processo: un restart può ripetere l'invio (persistenza scheduler scelta futura separata); titolo e nome assegnatario sono HTML-encoded; prima/dopo `SummaryHourUtc`, stessa giornata, giorno successivo, errore SMTP con retry e assenza di segreti nei log coperti a unità | A-U, M |
| Configurazione e ciclo | `DailyMaintenanceWorker`, `--run-once`, `WorkerOptions` | Loop con `PeriodicTimer`; `--run-once` esegue un ciclo ed esce; errori loggati senza fermare il loop; `--run-once` termina in errore se l'invio non riesce | Nessuna route o endpoint per pilotare il Worker | `InactiveTicketDays`, `SummaryHourUtc`, `CheckIntervalMinutes` non hanno validazione esplicita; `MaintenanceRunner` usa `IDateTimeProvider`; `--run-once` coperto a unità per successo, orario e propagazione errore; errori del loop loggati e ritentati | A-U, M |

## Bug e gap rilevati

### B-01 - I ticket `Closed` accettano ancora commenti via API (priorità alta) - RISOLTO

- **Stato:** risolto nel commit `fix(tickets): make closed tickets read-only`.
- **Correzione:** `Ticket.AddComment` rifiuta i ticket `Closed` con `DomainException`
  ("Non è possibile commentare un ticket chiuso."); il middleware la traduce in
  `400 Bad Request` ProblemDetails. Il rifiuto avviene prima di aggiungere commenti,
  audit o salvare, quindi `UpdatedAtUtc`, `LastActivityAtUtc`, commenti e audit restano
  invariati. I commenti sui ticket non chiusi restano consentiti secondo visibilità.
- **Test aggiunti:** dominio (`ClosedTicket_CannotReceiveComments`,
  `ClosedTicket_CannotBeAssigned`), handler applicativo (rifiuto senza `Add`, audit o
  `SaveChangesAsync`) e integrazione per proprietario, Tecnico, Admin e altro UtenteBase,
  commento vuoto, lunghezza massima 4000/4001, ticket inesistente e assenza di effetti
  collaterali.
- **Comportamento baseline osservato:** nella UI il ticket chiuso mostra l'avviso di sola lettura e
  nasconde il form commenti. Una chiamata diretta `POST /api/tickets/{id}/comments` su un
  ticket `Closed` ha restituito **`201 Created`**: i commenti sono passati da 1 a 2 e sia
  `updatedAtUtc` sia `lastActivityAtUtc` sono cambiati. Riprodotto in baseline su un ticket
  di prova chiuso con note di risoluzione.
- **Causa individuata:** `Ticket.AddComment` non controlla `Status == TicketStatus.Closed`,
  mentre `AssignTo`, `ChangeStatus` e `AddAttachment` sì. L'handler
  `AddTicketCommentCommandHandler` non aggiunge il controllo.
- **Impatto:** un ticket chiuso non è realmente immutabile; l'audit registra un
  `TicketCommentAdded` e il ticket torna ad avere attività pur essendo chiuso.
- **Copertura attuale:** nessun test unitario o di integrazione su commento a ticket chiuso.
  Lo smoke frontend verifica solo che il form sia nascosto.

### B-02 - Il Tecnico non vede gli assegnatari asset che l'API gli consente di scegliere (priorità alta) - RISOLTO

- **Stato:** risolto nel commit `fix(assets): provide assignees for technician workflow`.
- **Correzione:** nuova query CQRS `GetAssetAssigneesQuery` con handler che ricontrolla il
  ruolo (`Roles.Admin` o `Roles.Technician`) e lancia `ForbiddenAccessException` per gli
  altri; nuovo endpoint `GET /api/assets/assignees` protetto con
  `[Authorize(Roles = Admin,Technician)]`. Il DTO `AssetAssigneeDto` espone solo `id`,
  `fullName` ed `email` di tutti gli utenti che `AssignAssetCommand` accetta. Il client
  tipizzato espone `GetAssetAssigneesAsync`, usato da `AssetDetail.razor`; `TicketDetail`
  continua a usare `GetTechniciansAsync` (`GET /api/users?role=Tecnico`) e `Audit`
  continua a usare la directory `GET /api/users` per Admin.
- **Protezione mantenuta:** `GET /api/users` non è stato modificato: per il Tecnico
  restituisce solo i Tecnici e i filtri `role=Admin`/`role=UtenteBase` restano vuoti.
- **Test aggiunti:** 2 test unitari sull'handler (rifiuto non autorizzato senza chiamare
  l'identity service; Tecnico che riceve tutti gli utenti con dati minimi) e 5 test di
  integrazione (Tecnico che trova e assegna un UtenteBase, Admin con tutti gli utenti e
  soli campi `id`/`fullName`/`email`, UtenteBase `403`, anonimo `401`, più regressione
  `GET /api/users` anonimo `401` e filtro Admin `role=UtenteBase`).
- **Comportamento baseline osservato:** nella pagina `/assets/{id}` di un asset disponibile, il
  dropdown "Dipendente" del Tecnico contiene solo i Tecnici (3 voci). Una chiamata diretta
  del Tecnico a `PUT /api/assets/{id}/assign` con l'ID di `utente@helpdesk.local` ha
  restituito **`204 No Content`** e l'asset è risultato assegnato a `Luca Utente`
  (poi rimosso con `unassign`, anch'esso `204`).
- **Causa individuata:** `AssetDetail.razor` carica gli utenti con `GetUsersAsync()`, che
  chiama `GET /api/users`. Dopo la restrizione del commit `fa34ce9`, per il Tecnico
  quell'endpoint restituisce solo i Tecnici. `AssignAssetCommand` invece accetta qualunque
  utente restituito da `IUserDirectory`.
- **Impatto:** il flusso di assegnazione asset dal frontend non è completo per il Tecnico;
  la protezione della directory utenti non va annullata, serve un elenco dedicato agli
  assegnatari.
- **Copertura baseline:** test su `GET /api/users` per Admin/Tecnico/UtenteBase e test di
  visibilità asset; nessun test che collegasse il dropdown al comando di assegnazione.

### B-03 - Frontend senza test automatici né suite E2E (priorità alta per la copertura) - RISOLTO

- **Stato:** risolto per i test automatici di componenti e sessione nel commit
  `test(web): add component and session coverage`. Il progetto `tests/Helpdesk.WebTests`
  (xUnit + bUnit 2.15.2, incluso in `ITHelpdesk.sln`) usa `FakeHttpMessageHandler`,
  JSInterop fake e autenticazione di test per coprire login, `returnUrl` locali e valori
  esterni/protocol-relative/backslash, logout, profilo, menu per ruolo, accesso negato alle
  route, `sessionStorage` assente/corrotto/bloccato, access token scaduto, refresh
  riuscito/rifiutato, errore di rete durante il refresh, richieste `401` concorrenti, un
  solo retry, assenza di token nei messaggi di errore, creazione ticket/asset con errori
  per campo e doppio submit, filtri e reset, risposte fuori ordine, stati
  loading/empty/error, pulsanti nascosti per ruolo, ticket `Closed`, asset `Retired`, note
  di risoluzione e form di assegnazione. I fix separati sono
  `fix(web): sanitize login return url`, `fix(web): handle transient refresh failures and
  coalesce refresh` e `fix(web): prevent duplicate create submissions`.
- **Risolto anche per il browser:** il commit `test(e2e): cover role-based browser workflows`
  aggiunge la suite Playwright `tests/Helpdesk.E2ETests`, separata da `ITHelpdesk.sln`, con
  9 scenari end-to-end su anonimo, UtenteBase, Tecnico, Admin, logout, viewport mobile ed
  errori API. La suite è eseguita automaticamente dalla CI nel job **E2E tests (Playwright)**
  con PostgreSQL 18 come service container e Chromium; localmente resta opt-in.

### B-04 - Copertura API e Worker incompleta (priorità media) - PARZIALMENTE RISOLTO

- **Autenticazione, ticket e allegati:** coperti dal commit
  `test(api): cover auth ticket and attachment boundaries`. La suite automatica verifica
  ora email duplicata, creazione Admin di ruoli elevati, ruolo sconosciuto, confini dei
  campi (100/101 caratteri, password 7/8, email >256), access token scaduto/non valido,
  refresh concorrente con lo stesso token, logout ripetuto e indipendenza dei dispositivi;
  filtri singoli/combinati, ricerca case-insensitive, `assignedToMe` per ruolo,
  assegnazioni a utente inesistente/non Tecnico o ticket chiuso, note obbligatorie per
  `Resolved`/`Closed`, no-op, riaperture da `Resolved` e immutabilità dei ticket `Closed`;
  tutte le estensioni/MIME ammessi e i campioni rifiutati degli allegati, file vuoto,
  esattamente 10 MB, 10 MB + 1, ticket chiuso con cleanup, `attachmentId` di altro ticket,
  file fisico mancante, autorizzazioni upload/list/download e cleanup dopo errore di
  persistenza con storage fake. I casi negati verificano l'assenza di modifiche e di
  eventi di audit ingannevoli.
- **Asset, dashboard e audit:** coperti dal commit
  `test(api): cover asset dashboard and audit workflows`. La suite automatica verifica
  creazione asset solo Admin, normalizzazione dei campi opzionali (vuoti/spazi -> `null`),
  duplicati di asset tag/seriale con `400` senza persistenza, `PurchaseDate` odierna
  accettata e futura rifiutata tramite `IDateTimeProvider`, filtri e ricerca
  case-insensitive, visibilità UtenteBase, assegnazione/rimozione per Admin e Tecnico,
  utente inesistente, tutte le transizioni consentite/rifiutate, divieto di `Assigned`
  tramite endpoint stato e no-op senza eventi audit; per la dashboard ruoli, KPI,
  esclusione di `Resolved`/`Closed` dove previsto, finestra 24 ore, soglia `inactiveDays`
  (default e 60 giorni) e valori non validi `400`; per l'audit filtri combinati e
  intervallo date inclusivo, pagina oltre l'ultima, pagina `int.MaxValue` senza overflow,
  limiti `pageSize` estremi, paginazione/date non valide `400` e assenza di segreti,
  testo libero e nome file originale. I metadati dell'evento `TicketAttachmentUploaded`
  contengono solo `attachmentId`, `contentType` e `sizeBytes` (già corretto nel commit
  `fix(audit): omit file name from attachment metadata`).
- **Casi limite corretti durante la copertura:** la registrazione con email oltre 256
  caratteri non causa più `500` dal vincolo PostgreSQL ma `400` di validazione
  (`fix(auth): reject email addresses longer than 256 characters`); anche il login
  restituisce errori per campo. I metadati audit dell'upload non includono più `fileName`
  (`fix(audit): omit file name from attachment metadata`). I fix asset, dashboard e audit
  di questo step sono `fix(assets): normalize blank optional fields`,
  `fix(assets): reject duplicate asset tags and serial numbers`,
  `fix(assets): validate purchase date with application clock`,
  `fix(dashboard): validate inactive days parameter` e
  `fix(audit): prevent pagination skip overflow`.
- **Worker:** coperto dal commit `test(worker): cover maintenance boundaries`. La suite
  automatica verifica auto-close abilitato/disabilitato, ticket esattamente sul cutoff e
  oltre il cutoff, esclusione dei `Closed`, seconda esecuzione senza duplicazioni, audit
  con attore di sistema, note automatiche aggiunte solo se necessarie e preservazione
  delle note esistenti su ticket `Resolved` e riaperti, invio prima/dopo
  `SummaryHourUtc`, una sola esecuzione nella stessa giornata del processo, giorno
  successivo, errore SMTP con retry al ciclo successivo, encoding HTML di titolo e nome
  assegnatario, log senza segreti né contenuto utente, comportamento di `--run-once` e
  gestione dell'errore nel loop. I fix separati sono
  `fix(worker): use application clock in maintenance runner`,
  `fix(tickets): preserve resolution notes on auto close` e
  `fix(worker): encode user content in summary html`; il refactor è
  `refactor(worker): make run-once and loop execution testable`.
- **Ancora aperti:** conferma esterna dei log Worker su Render. La suite E2E Playwright copre i
  flussi browser principali ed è eseguita automaticamente in CI nel job dedicato con
  PostgreSQL 18 e Chromium; localmente resta opt-in. Lo stato "una volta al
  giorno" del Worker è in memoria e quindi per processo: un restart può ripetere l'invio;
  la persistenza dello scheduler resta una scelta futura separata e non è stata introdotta
  alcuna tabella di stato Worker. La gestione utenti Admin (B-05) è stata completata nel
  commit `feat(users): add admin user management`. La verifica finale del 23 dicembre 2026
  ha confermato 212 unitari, 143 bUnit, 133 integrazione, 11 E2E (tre esecuzioni
  consecutive), format pulito, migrazioni senza modifiche pendenti, seed idempotente,
  Worker `--run-once`, smoke API 117 controlli, smoke frontend 80 controlli e smoke live
  non distruttivo 29 controlli; resta il caveat dei log Worker Render e resta non eseguito
  lo smoke live completo con Admin per assenza di credenziali Admin fuori dal repository.

### B-05 - Funzionalità mancanti per usare tutto dal frontend (priorità media) - RISOLTO

- **Registrazione pubblica (RISOLTA):** l'endpoint `POST /api/auth/register` esisteva già,
  ma mancava la pagina `/register`. Ora un visitatore anonimo può registrarsi da
  `/register` con email, password, nome, cognome e reparto: non esiste alcun campo ruolo e
  il server crea solo `UtenteBase`. La pagina salva la sessione, recupera `/api/auth/me`,
  aggiorna `AuthenticationState` e naviga a una destinazione locale sicura (default
  `/account`); gestisce errori per campo, email duplicata, `401`, rete non disponibile e
  fallimento del recupero profilo senza lasciare sessioni parziali. In produzione il seed
  demo è disabilitato: un visitatore può quindi creare autonomamente un `UtenteBase`, mentre
  l'Admin resta quello bootstrap. Copertura: test bUnit del form e del servizio, test di
  integrazione del payload pubblico e scenario E2E completo.
- **Gestione utenti Admin (RISOLTA):** il commit `feat(users): add admin user management`
  aggiunge `CreateUserCommand` (distinto da `RegisterUserCommand`) e l'endpoint
  `POST /api/users` riservato agli Admin, con ruolo ricontrollato nell'handler. Il comando
  condivide con la registrazione pubblica solo l'implementazione Identity di creazione
  utente e non restituisce né persiste token/refresh token per il nuovo utente; accetta
  solo ruoli di `Roles.All`, valida i campi, rifiuta email duplicate (`400` con
  `errors.UserCreation`) e non introduce modifica ruoli, cancellazione o reset password.
  La pagina `/users` (solo Admin) offre elenco con filtro per ruolo e form di creazione;
  la password non viene mai mostrata negli errori o nei log e il campo viene svuotato dopo
  l'invio. Copertura: test unitari su validator/handler, test bUnit della pagina e delle
  route, test di integrazione per ogni ruolo creatore/creato con assenza di token e
  refresh token persistiti, duplicati, input non validi e regressione delle directory
  ticket/asset, più scenario E2E Admin che crea un Tecnico e accede con il nuovo account.

### B-06 - Download allegato cross-origin senza nome file originale (priorità media) - RISOLTO

- **Stato:** risolto nel commit `fix(api): expose attachment filename header to frontend`.
- **Comportamento osservato:** con frontend e API su origini diverse (sviluppo locale
  `localhost:5254` → `localhost:5253`), il browser non esponeva `Content-Disposition` al
  client JavaScript perché la policy CORS non lo includeva tra gli header esposti. Il
  download ricadeva sul nome generico `allegato` invece del nome originale.
- **Correzione:** la policy CORS `Frontend` usa ora
  `.WithExposedHeaders("Content-Disposition")`; il client continua a leggere il nome dal
  `Content-Disposition` e il test E2E verifica nome file e contenuto del download.
- **Test aggiunti:** test di integrazione sull'header esposto in una richiesta di download
  con `Origin` del frontend e verifica E2E del nome file suggerito e del contenuto.

## Elementi verificati ma non ancora automatizzati

- Smoke test API live su Render/Neon (`deploy/smoke-test.ps1`): 22 controlli su health,
  login, refresh, creazione Tecnico e UtenteBase, ticket, autorizzazioni UtenteBase,
  assegnazione/risoluzione Tecnico, dashboard, audit e logout.
- Worker `--run-once` live: chiusura automatica di 3 ticket inattivi, invio del riepilogo
  Console e uscita 0; il ciclo live su Render resta da confermare nei log esterni.
- Controlli visuali manuali e smoke browser live: i flussi browser principali sono ora
  coperti dalla suite E2E Playwright locale (anonimo, registrazione pubblica, UtenteBase,
  Tecnico, Admin, gestione utenti Admin, logout, viewport mobile, errori API). Restano
  manuali la revisione visiva e lo smoke del deploy pubblico.
- Smoke test locale della gestione utenti Admin: 29 controlli API superati, inclusi
  Swagger, creazione per ogni ruolo senza token, login dei nuovi account, duplicati, input
  non valido, autorizzazioni e regressione delle directory; lo screenshot della pagina
  `/users` è in `docs/web-users.png`.
- Verifica finale del 23 dicembre 2026: smoke API locale con 117 controlli superati
  (inclusi tutti i casi negativi elencati sopra), smoke frontend browser con 80 controlli
  superati (Anonimo, due UtenteBase distinti, Tecnico, Admin, ticket chiuso, asset
  dismesso, route negate, logout, mobile), suite E2E ripetuta tre volte senza flakiness,
  migrazioni senza modifiche pendenti, seed idempotente e Worker `--run-once` riuscito.
  Lo smoke live non distruttivo sul deploy pubblico ha superato 29 controlli con un
  account `UtenteBase` temporaneo creato da `/register`; residui documentati in
  `README.md` e `deploy/README.md`. I log Render del Worker e lo smoke live completo con
  Admin restano limiti esterni documentati (nessun accesso al pannello Render e nessuna
  credenziale Admin fuori dal repository).

I test frontend bUnit coprono automaticamente componenti, sessione, servizi e routing per
ruolo; la suite E2E Playwright copre i flussi browser end-to-end. I confini di
autenticazione, ticket, allegati, asset, dashboard, audit e Worker sono coperti dalle suite
automatiche `Helpdesk.UnitTests`, `Helpdesk.WebTests`, `Helpdesk.IntegrationTests` e
`Helpdesk.E2ETests`, eseguite automaticamente dalla CI in job separati (unitari/bUnit,
format, integrazione PostgreSQL 18, E2E Playwright); non vengono eseguiti test live contro
Render o Neon a ogni push. Lo smoke test locale
dello step asset, dashboard e audit ha verificato 47 controlli, oltre al Worker
`--run-once` con la query dashboard validata.
