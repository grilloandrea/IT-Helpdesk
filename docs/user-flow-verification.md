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
restrizioni precedenti. La suite attuale conta **67 test unitari + 55 test di
integrazione**; le righe della matrice sotto sono aggiornate per riflettere la copertura
dei flussi corretti.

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
| **A-I** | Test di integrazione automatico PostgreSQL in `tests/Helpdesk.IntegrationTests` |
| **M** | Verificato manualmente in questa baseline (smoke API, Worker o browser) |
| **—** | Copertura assente o non verificata in questa baseline |

La copertura indica i casi **attualmente** verificati, non quelli desiderabili. I casi
limite non coperti sono elencati nella colonna dedicata e ripresi in "Bug e gap rilevati".

## Matrice dei flussi

### 1. Anonimo

| Area | Route / endpoint | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione | `/`, `/login`; `POST /api/auth/register`, `POST /api/auth/login`, `POST /api/auth/refresh`, `POST /api/auth/logout` | Home e login; registrazione pubblica come solo `UtenteBase`; login; rotazione refresh token; logout del token corrente | `GET /api/auth/me` senza token (`401`); registrazione con ruolo elevato (`403`); accesso alle aree protette | Email duplicata, ruolo sconosciuto, campi al limite, refresh concorrente e logout ripetuto non coperti; pagina `/register` assente nel frontend | A-I, M |
| Route protette | `/account`, `/tickets`, `/tickets/new`, `/tickets/{id}`, `/assets`, `/assets/{id}`, `/assets/new`, `/dashboard`, `/audit` | Nessuna: redirect a `/login?returnUrl=...` | Accesso diretto alle pagine | `returnUrl` esterno/protocol-relative/backslash non coperto da test automatici; verifica manuale solo su `/tickets` | M |
| Ticket | `/api/tickets`, `/api/tickets/{id}`, `/api/tickets/{id}/comments`, `/api/tickets/{id}/attachments*` | Nessuna | Tutti gli endpoint rispondono `401` senza JWT | Manca test sistematico di ogni endpoint senza token | A-I (solo `GET /api/tickets`), M |
| Asset | `/api/assets`, `/api/assets/{id}`, `/api/assets/{id}/assign`, `/api/assets/{id}/unassign`, `/api/assets/{id}/status`, `/api/assets/assignees` | Nessuna | Tutti gli endpoint rispondono `401` senza JWT, incluso l'elenco assegnatari | Manca test sistematico di ogni endpoint senza token; `GET /api/assets/assignees` verificato `401` | A-I (solo `GET /api/assets` e `assignees`), M |
| Utenti e assegnatari asset | `GET /api/users`, `GET /api/assets/assignees` | Nessuna | `401` senza JWT | Non esiste una directory pubblica né un endpoint assegnatari aperto | A-I |
| Dashboard | `GET /api/dashboard/summary` | Nessuna | `401` senza JWT | — | — |
| Audit | `GET /api/audit` | Nessuna | `401` senza JWT | — | A-I |
| Worker | Nessuna route o endpoint | Nessuna | Non esposto agli utenti | È un processo/hosted service di sistema | — |

### 2. UtenteBase proprietario

| Area | Route / endpoint | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione e profilo | `/login`, `/account`; `POST /api/auth/login`, `POST /api/auth/refresh`, `POST /api/auth/logout`, `GET /api/auth/me` | Login, refresh, logout, lettura del proprio profilo | Creazione di utenti con ruolo elevato; `GET /api/users` | Sessione in `sessionStorage`; scadenza e refresh automatico coperti solo indirettamente | A-I, M |
| Ticket proprietario | `/tickets`, `/tickets/new`, `/tickets/{id}`; `GET/POST /api/tickets`, `GET /api/tickets/{id}`, `POST /api/tickets/{id}/comments` | Vedere solo i propri ticket, crearne di nuovi, leggere il dettaglio, commentare i propri ticket non chiusi | Assegnare (`403`), cambiare stato (`403`), vedere ticket altrui (`403`), commentare un ticket chiuso (`400` senza effetti collaterali) | La UI nasconde i commenti sui ticket chiusi e l'API li rifiuta nel dominio (B-01 risolto); commenti vuoti/lunghi, lunghezza massima 4000, ticket inesistente e assenza di effetti collaterali coperti a integrazione; filtri, ricerca e limiti 200 non coperti sistematicamente | A-I, M |
| Allegati | `/api/tickets/{id}/attachments`, `/api/tickets/{id}/attachments/{attachmentId}/download` | Caricare, elencare e scaricare allegati dei propri ticket | Allegati di ticket altrui (`403`) | Upload su ticket chiuso rifiutato dal dominio, ma non coperto a livello HTTP; file esattamente 10 MB, MIME/estensioni complete, file vuoto HTTP, file fisico mancante e cleanup dopo errore non coperti a livello integrazione | A-U, A-I (parziale), M |
| Asset | `/assets`, `/assets/{id}`; `GET /api/assets`, `GET /api/assets/{id}` | Vedere solo gli asset assegnati a sé e il relativo dettaglio; vista di sola lettura | Creare asset (`403`), assegnare/rimuovere assegnazione/cambiare stato (`403`), vedere asset non assegnati a sé (`403`) | Filtri e ricerca non coperti; asset dismesso assegnato all'utente non verificato manualmente | A-I, M |
| Utenti | `GET /api/users`, `GET /api/assets/assignees` | Nessuna | `403` su entrambi gli endpoint | Restrizione verificata a livello integrazione per directory e assegnatari asset | A-I |
| Dashboard | `/dashboard`; `GET /api/dashboard/summary` | Nessuna | Pagina "Accesso negato"; API `403` | Verificato anche nello smoke API | M |
| Audit | `/audit`; `GET /api/audit` | Nessuna | Pagina "Accesso negato"; API `403` | - | A-I, M |
| Worker | Nessuna route | Subisce la chiusura automatica dei propri ticket inattivi e vede l'effetto nell'elenco/dettaglio | Non avvia/configura il Worker dal frontend | Soglia, cutoff e note automatiche non coperte nei test del Worker | A-U (parziale), M |

### 3. Altro UtenteBase

| Area | Route / endpoint | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione e profilo | Come UtenteBase proprietario | Login, refresh, logout, proprio profilo | Ruoli elevati | Stessi limiti del proprietario | A-I, M |
| Ticket altrui | `/tickets/{id}`; `GET /api/tickets/{id}`, commenti e allegati | Nessuna sui ticket di altri | Dettaglio (`403`), commenti (`403`), elenco/download allegati (`403`), upload (`403`) | Non è verificato manualmente nel browser il messaggio di errore su deep link; l'upload verso ticket altrui non ha test integrazione dedicato | A-I (dettaglio, elenco/download), M (solo elenco proprio) |
| Asset altrui | `/assets/{id}`; `GET /api/assets/{id}` | Vedere solo i propri asset | Dettaglio di asset non assegnati a sé (`403`); operazioni manageriali (`403`) | Nessun test su UI per errore di dettaglio asset altrui | A-I |
| Utenti, Dashboard, Audit, assegnatari | `GET /api/users`, `GET /api/assets/assignees`, `GET /api/dashboard/summary`, `GET /api/audit`; route `/dashboard`, `/audit` | Nessuna | API `403`; pagine "Accesso negato" | `GET /api/assets/assignees` verificato `403` a integrazione | A-I (utenti, assegnatari, audit, dashboard tramite smoke), M (pagine) |
| Worker | Nessuna route | Subisce le stesse regole del Worker | — | — | A-U (parziale) |

### 4. Tecnico

| Area | Route / endpoint | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione e profilo | `/login`, `/account`; endpoint auth | Login, refresh, logout, profilo | Creazione asset, audit | — | A-I, M |
| Ticket | `/tickets`, `/tickets/new`, `/tickets/{id}`; `GET/POST /api/tickets`, `GET /api/tickets/{id}`, `PUT /api/tickets/{id}/assign`, `PUT /api/tickets/{id}/status`, `POST /api/tickets/{id}/comments` | Vedere tutta la coda; creare ticket; commentare i ticket non chiusi; assegnare a un Tecnico; cambiare stato con note quando richieste | Accedere all'audit (`403`); creare asset (`403`); assegnare a utenti non Tecnici (errore di dominio); modificare o commentare un ticket chiuso (`400` senza effetti collaterali) | Filtri combinati, ricerca case-insensitive, `assignedToMe`, assegnazione a utente inesistente/non Tecnico, no-op, riaperture e note di risoluzione non sono coperti sistematicamente; commento su ticket chiuso rifiutato dal dominio e coperto a integrazione | A-U, A-I (flusso base e chiuso), M |
| Allegati | `/api/tickets/{id}/attachments*` | Elencare e scaricare allegati di qualunque ticket; caricare su ticket non chiusi | Allegati su ticket chiuso (dominio), ticket inesistente (`404`) | Manca copertura HTTP per upload su ticket chiuso, file vuoto, 10 MB esatti, tutti i MIME e attachmentId di altro ticket | A-I (parziale), A-U, M |
| Asset | `/assets`, `/assets/{id}`; `GET /api/assets`, `GET /api/assets/{id}`, `GET /api/assets/assignees`, `PUT /api/assets/{id}/assign`, `PUT /api/assets/{id}/unassign`, `PUT /api/assets/{id}/status` | Vedere tutto l'inventario; trovare e assegnare qualunque utente esistente (inclusi gli UtenteBase) tramite l'elenco dedicato; rimuovere assegnazione; cambiare stato tra Disponibile, In riparazione e Dismesso | Creare asset (`403`); impostare lo stato `Assigned` tramite endpoint stato (validazione); usare `GET /api/users` come directory completa | La pagina `/assets/{id}` usa `GET /api/assets/assignees` e mostra anche gli UtenteBase: B-02 risolto e coperto a integrazione (elenco, assegnazione, rifiuti, campi minimi); transizioni asset e duplicati restano non coperti | A-I (visibilità e assegnatari), A-U (dominio), M |
| Utenti | `GET /api/users` | Vedere solo i Tecnici, anche con filtro `role`; nessun accesso a directory completa | `role=Admin` e `role=UtenteBase` restituiscono elenco vuoto; `UtenteBase` non può accedere | Restrizione coperta a integrazione; il flusso asset usa l'endpoint dedicato `GET /api/assets/assignees`; non esiste pagina frontend dedicata | A-I |
| Dashboard | `/dashboard`; `GET /api/dashboard/summary` | Vedere KPI e ticket aperti più vecchi; pulsante Aggiorna | - | Nessun test automatico dedicato; verifica manuale della pagina riuscita; `inactiveDays` non validato | M |
| Audit | `/audit`; `GET /api/audit` | Nessuna | Pagina "Accesso negato"; API `403` | - | A-I, M |
| Worker | Nessuna route | Subisce/beneficia delle operazioni del Worker sui ticket | — | — | A-U (parziale), M |

### 5. Admin

| Area | Route / endpoint | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione e profilo | `/login`, `/account`; endpoint auth | Login, refresh, logout, profilo; creare utenti con ruolo elevato tramite `POST /api/auth/register` | — | Non esiste una gestione utenti Admin dedicata: per creare Tecnici/Admin senza Swagger non c'è una pagina frontend; `/api/auth/register` restituisce e persiste token per il nuovo utente | A-I (parziale), M |
| Ticket | Tutte le route/endpoint ticket, inclusi assegnazione e cambio stato | Tutte le operazioni del Tecnico, più visibilità completa sui ticket non chiusi | Commentare o modificare un ticket chiuso (`400` senza effetti collaterali) | Commento su ticket chiuso rifiutato dal dominio (B-01 risolto) e coperto a integrazione; filtri, note, transizioni e chiusura non coperti sistematicamente | A-I, M |
| Allegati | `/api/tickets/{id}/attachments*` | Elenco, upload e download su qualunque ticket non chiuso | Upload su ticket chiuso | Stessi gap di copertura del Tecnico | A-I (parziale), M |
| Asset | `/assets`, `/assets/new`, `/assets/{id}`; `GET/POST /api/assets`, `GET /api/assets/assignees`, `PUT /api/assets/{id}/assign`, `PUT /api/assets/{id}/unassign`, `PUT /api/assets/{id}/status` | Vedere tutto; creare asset; assegnare a qualunque utente; rimuovere assegnazione; cambiare stato; dropdown assegnatari da `/api/assets/assignees` con tutti gli utenti | Stato `Assigned` tramite endpoint stato | Duplicati asset tag/seriale possono arrivare al vincolo PostgreSQL e diventare `500`; `SerialNumber` di soli spazi viene salvato come stringa vuota; validazione `PurchaseDate` usa `DateTime.UtcNow`; nessun test integrazione per creazione riuscita Admin, filtri, transizioni e duplicati | A-I (solo creazione non Admin/input invalido/visibilità e assegnatari), A-U (dominio), M |
| Utenti | `GET /api/users`, `GET /api/assets/assignees` | Elenco completo e filtro `role` su `/api/users`; usato dalla pagina Audit per il filtro attore; `/api/assets/assignees` per il form asset | Nessuna | Non esiste pagina `/users` o `/admin/users`; manca creazione amministrativa senza token; l'endpoint assegnatari restituisce solo `id`, `fullName`, `email` | A-I, M (indiretto) |
| Dashboard | `/dashboard`; `GET /api/dashboard/summary` | Vedere KPI e ticket aperti più vecchi | — | Nessun test automatico dedicato; `inactiveDays` non validato | M |
| Audit | `/audit`; `GET /api/audit` | Consultare eventi, filtrare per azione/risorsa/attore/ID/data, paginare 10/25/50/100 | Modificare o cancellare eventi (non esistono endpoint; `DbContext` rifiuta update/delete) | Filtri combinati, pagina oltre l'ultima, limiti estremi e overflow non coperti; i metadati di upload includono `fileName` (testo libero fornito dall'utente) in tensione con la regola "niente testo libero nell'audit" | A-I, A-U, M |
| Worker | Nessuna route | Configurazione tramite `Worker:*`; osserva gli eventi di audit con attore nullo | — | Il controllo live dei log Render resta un caveat esterno; in locale `--run-once` riuscito | A-U (parziale), M |

### 6. Sistema / Worker

| Area | Route / endpoint / comando | Operazioni consentite | Operazioni negate | Casi limite e note | Copertura |
|---|---|---|---|---|---|
| Autenticazione | Nessuna route HTTP; `SystemCurrentUserService` | Eseguire operazioni di sistema senza utente HTTP | Non autenticarsi come utente | Gli eventi di audit delle operazioni di sistema hanno attore nullo | A-U (indiretto), M |
| Ticket | `CloseInactiveTicketsCommand` e `GetTicketsQuery` tramite MediatR | Chiudere i ticket non `Closed` con `LastActivityAtUtc < now - InactiveDays`; registrare audit `TicketStatusChanged` con `reason=inactive` | Non toccare i ticket `Closed`; non usare SQL diretto né `DbContext` nel Worker | Il cutoff esatto (`==`), la disabilitazione `DisableAutoClose`, l'esclusione dei `Closed`, la seconda esecuzione e le note automatiche non sono coperti; su un ticket `Resolved` con note esistenti la chiusura passa nuove note e può sovrascriverle | A-U (parziale), M |
| Riepilogo giornaliero | `GetDashboardSummaryQuery`, `IEmailService`, `MaintenanceRunner` | Inviare una volta al giorno dopo `SummaryHourUtc` a `SummaryRecipient` con provider Console o SMTP | Inviare prima dell'orario configurato; inviare due volte nello stesso processo nella stessa giornata | Lo stato "una volta al giorno" è in memoria: un restart del processo può ripetere l'invio; titolo e nome assegnatario sono interpolati nell'HTML senza encoding; prima/dopo `SummaryHourUtc`, errore SMTP e retry non coperti | A-U (solo test principale con fake email), M |
| Configurazione e ciclo | `DailyMaintenanceWorker`, `--run-once`, `WorkerOptions` | Loop con `PeriodicTimer`; `--run-once` esegue un ciclo ed esce; errori loggati senza fermare il loop; `--run-once` termina in errore se l'invio non riesce | Nessuna route o endpoint per pilotare il Worker | `InactiveTicketDays`, `SummaryHourUtc`, `CheckIntervalMinutes` non hanno validazione esplicita; `MaintenanceRunner` usa `DateTimeOffset.UtcNow` invece di `IDateTimeProvider` | A-U (parziale), M |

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

### B-03 - Frontend senza test automatici né suite E2E (priorità alta per la copertura)

- **Stato:** `Helpdesk.Web` viene compilato dalla soluzione e dalla CI, ma non esiste un
  progetto di test per componenti/sessione e non esiste una suite browser. Login, routing
  per ruolo, refresh, logout, form, filtri e download sono coperti solo da smoke manuale.
- **Rischio:** regressioni di UI, sessione, `returnUrl`, refresh concorrente e permessi
  visuali possono passare la CI senza essere rilevate.

### B-04 - Copertura API e Worker incompleta (priorità media)

- **Autenticazione:** non coperti email duplicata, creazione Admin di ruoli elevati
  positivamente, ruolo sconosciuto, campi ai limiti, access token scaduto/non valido,
  refresh concorrente, logout ripetuto e `returnUrl` anomali.
- **Ticket:** non coperti filtri singoli/combinati, ricerca case-insensitive,
  `assignedToMe`, assegnazione a utente inesistente/non Tecnico, assegnazione su chiuso,
  note obbligatorie Resolved/Closed, no-op e riaperture; manca un test che dimostri
  l'assenza di effetti collaterali e audit ingannevoli in tutti i casi negati. Il commento
  su ticket chiuso è ora coperto per ruoli, validazione, 404 e assenza di effetti
  collaterali; restano scoperti gli altri casi negati elencati.
- **Allegati:** non coperti file vuoto via HTTP, esattamente 10 MB, 10 MB + 1 già coperto,
  tutte le estensioni/MIME, ticket chiuso, `attachmentId` di altro ticket, file fisico
  mancante e autorizzazioni di upload/list/download in modo sistematico.
- **Asset:** non coperti filtri/ricerca, ciclo completo di transizioni, utente inesistente,
  asset dismesso, stato `Assigned` via endpoint stato, no-op audit. Sono presenti rischi
  applicativi: duplicati asset tag/seriale che possono diventare `500` dal vincolo
  PostgreSQL; `SerialNumber` composto da spazi normalizzato a `""` invece di `null`;
  `PurchaseDate` validata con `DateTime.UtcNow` invece di `IDateTimeProvider`.
- **Dashboard:** nessun test automatico dedicato; `inactiveDays` non ha un validatore e
  valori negativi/estremi non sono coperti.
- **Audit:** parzialmente coperto; mancano filtri combinati, pagina oltre l'ultima, limiti
  estremi/overflow e la verifica del nome file originale nei metadati di upload, che è
  testo libero fornito dall'utente e va valutato rispetto alla regola di non conservare
  testo libero nell'audit.
- **Worker:** un solo test principale (`RunAsync_SendsSummaryOncePerDay_WithFakeEmailService`).
  Non coperti auto-close abilitato/disabilitato, cutoff esatto/oltre, esclusione `Closed`,
  seconda esecuzione, audit con attore nullo, note automatiche, prima/dopo
  `SummaryHourUtc`, giorno successivo, errore SMTP con retry, `--run-once` in errore e
  contenuto HTML. Il runner usa `DateTimeOffset.UtcNow`; l'HTML non codifica titolo e nome
  assegnatario; la chiusura automatica può sovrascrivere note di risoluzione esistenti; lo
  stato "una volta al giorno" è solo in memoria e un restart può duplicare l'invio.

### B-05 - Funzionalità mancanti per usare tutto dal frontend (priorità media)

- **Registrazione pubblica:** l'endpoint `POST /api/auth/register` esiste, ma non esiste la
  pagina `/register`. In produzione il seed demo è disabilitato, quindi un visitatore non
  può creare autonomamente un account dal frontend.
- **Gestione utenti Admin:** non esiste una pagina dedicata né un comando amministrativo
  dedicato per creare UtenteBase/Tecnico/Admin senza restituire token. L'unica via attuale
  è chiamare `/api/auth/register` con un token Admin (ad esempio da Swagger), che però
  restituisce e persiste una sessione per il nuovo utente.

## Elementi verificati ma non ancora automatizzati

- Smoke test API locale: 22 controlli su health, login, refresh, creazione Tecnico e
  UtenteBase, ticket, autorizzazioni UtenteBase, assegnazione/risoluzione Tecnico,
  dashboard, audit e logout.
- Worker `--run-once`: chiusura automatica di 3 ticket inattivi, invio del riepilogo
  Console e uscita 0.
- Frontend: login dei tre ruoli demo, deep link non autenticato, creazione ticket e
  commento UtenteBase, dettaglio ticket chiuso di sola lettura, inventario asset in sola
  lettura per UtenteBase, creazione asset Admin, coda ticket e dashboard Tecnico,
  dashboard Admin e audit Admin. Dopo la correzione B-02, smoke browser con Tecnico e
  Admin: dettaglio ticket con dropdown dei soli Tecnici, dettaglio asset con tutti gli
  utenti assegnabili (incluso `Luca Utente`), assegnazione e rimozione dell'assegnazione
  riuscite, lista Audit Admin ancora popolata dalla directory utenti.

Questi elementi restano manuali finché non saranno aggiunti test frontend, E2E e job CI
dedicati.
