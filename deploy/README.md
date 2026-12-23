# Deploy gratuito: Render + Neon

Questa cartella contiene la procedura per pubblicare l'intera applicazione su
**Render Free** con **Neon PostgreSQL Free**, senza Docker installato sul computer
locale. Il Dockerfile viene costruito da Render sui suoi server.

> Questo è un deploy portfolio/demo. Non è una produzione con SLA: il servizio
> Render free va in standby dopo 15 minuti di inattività, il filesystem è
> effimero e il Worker gira solo mentre il Web Service è sveglio.
>
> **Stato:** attivo su <https://it-helpdesk-portfolio-2026.onrender.com>. Smoke test
> live del 2 dicembre 2026: 22 controlli superati. Il 3 dicembre 2026 la suite è stata
> rieseguita in locale (22/22) insieme a Worker `--run-once` e frontend. Il 23 dicembre
> 2026 la verifica finale ha eseguito uno smoke test live non distruttivo con un account
> `UtenteBase` temporaneo creato da `/register`: 29 controlli superati (health,
> registrazione pubblica, profilo, login, refresh/riuso, ticket, `403` per ruolo, logout,
> indipendenza dispositivi). Il ciclo Worker live resta da confermare nei log Render
> (`Worker avviato`, riepilogo Console) perché non è disponibile accesso al pannello o
> alle API Render.

## Architettura

```text
Browser
  │ HTTPS
  ▼
Render Web Service (Docker, piano free)
  ├── Helpdesk.Api                 → /api/*, /health
  ├── Helpdesk.Worker (in-process) → ciclo di manutenzione
  └── Blazor WebAssembly           → /, /tickets, /assets, /dashboard, /audit
  │
  ▼
Neon PostgreSQL Free
```

- Un solo Web Service Render: API, Worker e frontend sullo stesso dominio.
- `ApiBaseUrl` del frontend vale `/`: nessun URL API da incorporare nell'immagine.
- Il Worker viene registrato come `HostedService` nell'API quando
  `Worker__Enabled=true`.
- PostgreSQL è esterno, gestito da Neon.
- Nessun Docker locale: Render esegue il build del `Dockerfile` nel cloud.

## Prerequisiti

- Account GitHub con il repository del progetto.
- Account Render (piano Free, senza carta per il Web Service free).
- Account Neon (piano Free, senza carta).
- Un indirizzo email autorizzato per il riepilogo del Worker.
- Password robusta per l'Admin bootstrap: almeno 8 caratteri, maiuscola,
  minuscola, numero e carattere speciale.

## 1. Creare PostgreSQL su Neon

1. Crea un progetto Neon nella regione più vicina (ad esempio Frankfurt).
2. Crea un database dedicato al progetto.
3. Copia la **connection string diretta**, non quella con `-pooler`.
   Le migrazioni EF Core all'avvio richiedono una connessione diretta.
4. Verifica che contenga `sslmode=require`.

Esempio di forma:

```text
Host=ep-xxxx.eu-central-1.aws.neon.tech;Port=5432;Database=helpdesk;Username=...;Password=...;SSL Mode=Require
```

Limiti del piano Neon Free: 1 GB di storage per progetto, 100 CU-ore al mese,
5 GB di egress e scale-to-zero dopo 5 minuti di inattività. I dati non vengono
cancellati quando il compute si sospende.

## 2. Pubblicare su Render

1. In Render scegli **New → Blueprint** e collega il repository.
2. Render legge `render.yaml` e propone il servizio `it-helpdesk-portfolio-2026`.
3. Compila le variabili richieste (`sync: false`):
   - `ConnectionStrings__DefaultConnection`: connection string Neon diretta.
   - `Database__BootstrapAdmin__Email`: email dell'Admin iniziale.
   - `Database__BootstrapAdmin__Password`: password robusta dell'Admin iniziale.
   - `Worker__SummaryRecipient`: email autorizzata per il riepilogo del Worker.
4. `Jwt__Key` viene generata da Render con `generateValue: true`.
5. Avvia il deploy e attendi che `/health` risponda.
6. L'URL sarà del tipo `https://it-helpdesk-portfolio-2026.onrender.com`.
   Se il nome è già occupato, Render può assegnare un URL diverso: in quel caso
   aggiorna `Cors__AllowedOrigins__0` con l'URL reale. L'API aggiunge comunque
   automaticamente `RENDER_EXTERNAL_URL` alle origini CORS.

### Variabili principali

| Variabile | Obbligatoria | Note |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | Sì | Neon, connessione diretta e SSL |
| `Jwt__Key` | Sì | Generata da Render, almeno 32 caratteri |
| `Jwt__Issuer` | Sì | `Helpdesk.Api` |
| `Jwt__Audience` | Sì | `Helpdesk.Client` |
| `Cors__AllowedOrigins__0` | Consigliata | URL pubblico del Web Service |
| `Database__ApplyMigrationsOnStartup` | Sì | `true` in questo deploy a istanza singola |
| `Database__SeedDemoData` | Sì | `false`: nessun utente/asset/ticket demo |
| `Database__BootstrapAdmin__Email` | Sì | Admin creato al primo avvio |
| `Database__BootstrapAdmin__Password` | Sì | Solo creazione iniziale |
| `Worker__Enabled` | Sì | `true`: Worker in-process nell'API |
| `Worker__SummaryRecipient` | Sì | Destinazione del riepilogo |
| `Worker__SummaryHourUtc` | No | Default `7` UTC |
| `Email__Provider` | No | `Console` per questo deploy |

### Primo avvio e dati

- Le migrazioni vengono applicate dall'API all'avvio, prima di accettare richieste.
- `Database__SeedDemoData=false` evita `Admin123!`, `Tecnico123!`, `Utente123!`,
  asset demo e ticket demo.
- Viene creato solo l'Admin bootstrap se non esiste già.
- La password bootstrap viene usata **solo alla creazione**. Modificare la
  variabile dopo il primo avvio non ruota la password di un utente esistente.
  Conservala nel password manager e non condividerla nel repository.
- Al primo accesso non ci sono ticket o asset: l'Admin può crearli dall'interfaccia.

### SMTP opzionale

Il deploy usa `Email__Provider=Console`: nessuna email reale viene inviata. Se in futuro
serve SMTP, Render free blocca le porte 25, 465 e 587; usa solo un provider che espone una
porta consentita (ad esempio 2525) e verifica il comportamento. Le variabili sono:

```text
Email__Provider=Smtp
Email__Smtp__Host=...
Email__Smtp__Port=2525
Email__Smtp__TlsMode=StartTls
Email__Smtp__UserName=...
Email__Smtp__Password=...
Email__Smtp__FromAddress=...
Email__Smtp__FromName=IT Helpdesk
```

Non inserire questi valori in `render.yaml` o nel repository: vanno nel pannello
Environment di Render. Lo smoke test standard non invia email.

## 3. Heartbeat del Worker

Render free mette il servizio in standby dopo 15 minuti senza traffico. Il Worker
in-process quindi non può essere garantito come servizio continuo.

Il workflow `.github/workflows/worker-heartbeat.yml` esegue una richiesta a
`/health` ogni giorno alle 08:00 UTC. Il risveglio avvia di nuovo l'applicazione
e il Worker con `RunOnStartup=true`.

1. Nel repository GitHub apri **Settings → Secrets and variables → Actions → Variables**.
2. Crea la variabile `API_HEALTH_URL` con valore:
   `https://<servizio>.onrender.com/health`.
3. Esegui manualmente il workflow una volta da **Actions → Worker heartbeat →
   Run workflow** per verificarlo.

Il cron di GitHub Actions può subire ritardi. Per un Worker continuo servirebbe
un piano Render a pagamento o un host always-on.

## 4. Smoke test

Lo script crea utenti di prova, un ticket, verifica refresh token, autorizzazioni
per ruolo e stato finale. Non invia email perché il Worker usa il provider Console.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ./deploy/smoke-test.ps1 `
  -BaseUrl "https://<servizio>.onrender.com" `
  -AdminEmail "admin@example.com" `
  -AdminPassword "<password-admin>"
```

Lo script:
- verifica `/health`;
- esegue login e rotazione del refresh token;
- crea un Tecnico e un UtenteBase tramite l'Admin;
- crea un ticket come UtenteBase;
- verifica che l'UtenteBase riceva `403` su assegnazione, cambio stato, dashboard,
  audit e creazione asset;
- assegna e risolve il ticket come Tecnico;
- verifica dashboard e audit come Admin.

Le credenziali di smoke test sono generate dallo script e non vengono stampate.
Gli utenti e il ticket restano nel database di deploy: sono dati di test, non
segreti.

### Verifica finale del 23 dicembre 2026

La verifica finale non aveva credenziali Admin disponibili fuori dal repository, quindi
non ha eseguito `deploy/smoke-test.ps1` contro il deploy live. Ha eseguito uno smoke live
non distruttivo con un account `UtenteBase` temporaneo creato dalla registrazione
pubblica: **29 controlli superati** su `/health`, registrazione senza ruolo, profilo,
login, rotazione e riuso del refresh token, creazione/lettura di un ticket, `403` per le
operazioni manageriali, logout e indipendenza dei dispositivi. Residui sul deploy (non
esiste cleanup):

- account `smoke-live-10ea1be34e@example.com` e ticket
  `e184a51c-aae4-4900-913c-314ef9ae5832`;
- una prima esecuzione interrotta da un errore dello script di smoke aveva creato un
  ulteriore account `smoke-live-*@example.com` e un ticket `Smoke live finale *`.

I flussi Admin/Tecnico equivalenti sono coperti dallo smoke API locale (117 controlli) e
dalle suite automatiche. I log Render del Worker restano da confermare esternamente.

Per il Worker controlla i log Render del servizio: cerca `Worker avviato` e, dopo
l'heartbeat, `Riepilogo giornaliero inviato`. Con `Email__Provider=Console` il
riepilogo viene scritto nei log, non inviato.

## 5. Rollback

### Codice

- Da Render: **Service → Deploys → Rollback** alla build precedente.
- Da Git: `git revert` del commit problematico e push; Render ricostruisce.
- Evita di applicare una migrazione distruttiva senza un piano di ripristino.

### Database

- Neon Free conserva una history breve (6 ore) e consente branch/restore.
- Prima di una migrazione rischiosa crea un branch Neon o un backup.
- Le migrazioni EF Core sono in avanti: un rollback del codice non annulla lo
  schema. Se la nuova versione ha cambiato lo schema in modo incompatibile,
  ripristina il branch Neon precedente.

### Servizio

Se il deploy non parte:

1. Controlla i log di build Render.
2. Verifica che la connection string Neon sia quella **diretta** e con SSL.
3. Verifica che `Jwt__Key` sia presente e lunga almeno 32 caratteri.
4. Verifica che l'Admin bootstrap abbia una password conforme alla policy Identity.
5. Controlla `/health`; se il servizio è in standby, la prima richiesta può
   richiedere circa un minuto.

## 6. Limiti del piano free

| Limite | Effetto |
|---|---|
| Web Service free: 512 MB, 0.1 CPU | API e Worker condividono la stessa memoria |
| Standby dopo 15 minuti | Il Worker non è continuo; serve l'heartbeat |
| 750 instance hours/mese | Un solo servizio free continuo; niente seconda istanza |
| Filesystem effimero | Gli allegati in `/tmp/helpdesk-uploads` si perdono a restart/redeploy |
| Nessun disco persistente free | Per allegati durevoli serve storage esterno (R2/S3) o piano a pagamento |
| SMTP 25/465/587 bloccati | Provider Console; SMTP reale non testato su Render free |
| Neon Free 1 GB / 100 CU-ore / 5 GB egress | Sufficiente per demo; scale-to-zero dopo 5 minuti |
| Nessuna SLA | Non usare per dati reali o produzione |

## 7. Sicurezza

- Nessun segreto è nel repository: `render.yaml` usa `sync: false` e
  `generateValue` per la chiave JWT.
- Il seed demo è disabilitato; l'Admin bootstrap arriva solo da variabili Render.
- HTTPS è terminato da Render; `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` mantiene
  corretti schema e redirect.
- CORS è ristretto all'origine del servizio e a `RENDER_EXTERNAL_URL`.
- Gli allegati sono esclusi da Git e non sono serviti senza i controlli di
  visibilità del ticket.
- Non inserire connection string, password o token in `render.yaml`, README,
  workflow o messaggi di commit.

## 8. Verifica locale prima del push

```powershell
dotnet build ITHelpdesk.sln -c Release
dotnet test ITHelpdesk.sln -c Release
dotnet format ITHelpdesk.sln --verify-no-changes
```

Non è richiesto Docker locale. Il Dockerfile viene validato solo dal build Render.
