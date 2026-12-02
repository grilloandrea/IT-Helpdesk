[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $BaseUrl,

    [Parameter(Mandatory = $true)]
    [string] $AdminEmail,

    [Parameter(Mandatory = $true)]
    [string] $AdminPassword
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$script:checks = 0
$base = $BaseUrl.TrimEnd('/')

function Assert-True {
    param(
        [bool] $Condition,
        [string] $Message
    )

    if (-not $Condition) {
        throw "Controllo fallito: $Message"
    }

    $script:checks++
    Write-Host "[OK] $Message"
}

function Invoke-Api {
    param(
        [string] $Method,
        [string] $Path,
        [string] $Token,
        [hashtable] $Body
    )

    $headers = @{}
    if (-not [string]::IsNullOrWhiteSpace($Token)) {
        $headers.Authorization = "Bearer $Token"
    }

    $params = @{
        Method = $Method
        Uri = "$base$Path"
        Headers = $headers
        UseBasicParsing = $true
    }

    if ($null -ne $Body) {
        $params.ContentType = "application/json"
        $params.Body = ($Body | ConvertTo-Json -Depth 8)
    }

    return Invoke-RestMethod @params
}

function Get-HttpStatus {
    param(
        [string] $Method,
        [string] $Path,
        [string] $Token,
        [hashtable] $Body
    )

    $headers = @{}
    if (-not [string]::IsNullOrWhiteSpace($Token)) {
        $headers.Authorization = "Bearer $Token"
    }

    $params = @{
        Method = $Method
        Uri = "$base$Path"
        Headers = $headers
        UseBasicParsing = $true
    }

    if ($null -ne $Body) {
        $params.ContentType = "application/json"
        $params.Body = ($Body | ConvertTo-Json -Depth 8)
    }

    try {
        $response = Invoke-WebRequest @params
        return [int] $response.StatusCode
    }
    catch {
        if ($null -eq $_.Exception.Response) {
            return 0
        }

        return [int] $_.Exception.Response.StatusCode
    }
}

function New-SmokePassword {
    return "Smoke" + [Guid]::NewGuid().ToString("N").Substring(0, 12) + "!aA9"
}

function New-SmokeEmail {
    param([string] $Prefix)

    return "smoke-$Prefix-$([Guid]::NewGuid().ToString('N').Substring(0, 8))@example.com"
}

try {
    Write-Host "Smoke test su $base"

    $health = Invoke-Api -Method Get -Path "/health" -Token $null -Body $null
    Assert-True ($health.status -eq "ok") "Health check risponde ok"

    $admin = Invoke-Api -Method Post -Path "/api/auth/login" -Token $null -Body @{
        email = $AdminEmail
        password = $AdminPassword
    }
    Assert-True (-not [string]::IsNullOrWhiteSpace($admin.token)) "Login Admin"
    Assert-True (-not [string]::IsNullOrWhiteSpace($admin.refreshToken)) "Refresh token Admin ricevuto"

    $refreshed = Invoke-Api -Method Post -Path "/api/auth/refresh" -Token $null -Body @{
        refreshToken = $admin.refreshToken
    }
    Assert-True (-not [string]::IsNullOrWhiteSpace($refreshed.token)) "Refresh token ruotato"
    Assert-True ($refreshed.refreshToken -ne $admin.refreshToken) "Nuovo refresh token diverso dal precedente"

    $adminToken = $refreshed.token
    $adminRefreshToken = $refreshed.refreshToken

    $techEmail = New-SmokeEmail "tech"
    $techPassword = New-SmokePassword
    $technician = Invoke-Api -Method Post -Path "/api/auth/register" -Token $adminToken -Body @{
        email = $techEmail
        password = $techPassword
        firstName = "Smoke"
        lastName = "Tecnico"
        department = "IT"
        role = "Tecnico"
    }
    Assert-True (-not [string]::IsNullOrWhiteSpace($technician.token)) "Creazione Tecnico da parte dell'Admin"

    $endEmail = New-SmokeEmail "user"
    $endPassword = New-SmokePassword
    $endUser = Invoke-Api -Method Post -Path "/api/auth/register" -Token $adminToken -Body @{
        email = $endEmail
        password = $endPassword
        firstName = "Smoke"
        lastName = "Utente"
        department = "Demo"
    }
    Assert-True (-not [string]::IsNullOrWhiteSpace($endUser.token)) "Creazione UtenteBase"

    $ticket = Invoke-Api -Method Post -Path "/api/tickets" -Token $endUser.token -Body @{
        title = "Smoke test deploy"
        description = "Ticket creato dallo smoke test del deploy Render + Neon."
        priority = 1
    }
    Assert-True (-not [string]::IsNullOrWhiteSpace($ticket.id)) "Creazione ticket da UtenteBase"

    $ticketDetails = Invoke-Api -Method Get -Path "/api/tickets/$($ticket.id)" -Token $endUser.token -Body $null
    Assert-True ($ticketDetails.title -eq "Smoke test deploy") "UtenteBase legge il proprio ticket"

    $assignStatus = Get-HttpStatus -Method Put -Path "/api/tickets/$($ticket.id)/assign" -Token $endUser.token -Body @{
        technicianUserId = $technician.user.id
    }
    Assert-True ($assignStatus -eq 403) "UtenteBase non può assegnare un ticket"

    $changeStatus = Get-HttpStatus -Method Put -Path "/api/tickets/$($ticket.id)/status" -Token $endUser.token -Body @{
        status = 3
        resolutionNotes = "Tentativo non autorizzato."
    }
    Assert-True ($changeStatus -eq 403) "UtenteBase non può cambiare stato"

    $dashboardStatus = Get-HttpStatus -Method Get -Path "/api/dashboard/summary" -Token $endUser.token -Body $null
    Assert-True ($dashboardStatus -eq 403) "UtenteBase non può leggere la dashboard"

    $auditStatus = Get-HttpStatus -Method Get -Path "/api/audit" -Token $endUser.token -Body $null
    Assert-True ($auditStatus -eq 403) "UtenteBase non può leggere l'audit"

    $assetStatus = Get-HttpStatus -Method Post -Path "/api/assets" -Token $endUser.token -Body @{
        assetTag = "SMOKE-$([Guid]::NewGuid().ToString('N').Substring(0, 8))"
        name = "Asset smoke test"
        category = 0
    }
    Assert-True ($assetStatus -eq 403) "UtenteBase non può creare asset"

    $techTickets = Invoke-Api -Method Get -Path "/api/tickets" -Token $technician.token -Body $null
    Assert-True (@($techTickets | Where-Object { $_.id -eq $ticket.id }).Count -eq 1) "Il Tecnico vede il ticket"

    $assignResult = Get-HttpStatus -Method Put -Path "/api/tickets/$($ticket.id)/assign" -Token $technician.token -Body @{
        technicianUserId = $technician.user.id
    }
    Assert-True ($assignResult -eq 204) "Il Tecnico assegna il ticket"

    $resolveResult = Get-HttpStatus -Method Put -Path "/api/tickets/$($ticket.id)/status" -Token $technician.token -Body @{
        status = 3
        resolutionNotes = "Risolto dallo smoke test del deploy."
    }
    Assert-True ($resolveResult -eq 204) "Il Tecnico risolve il ticket"

    $finalTicket = Invoke-Api -Method Get -Path "/api/tickets/$($ticket.id)" -Token $adminToken -Body $null
    Assert-True ($finalTicket.status -eq 3) "L'Admin vede il ticket risolto"
    Assert-True ([string] $finalTicket.assignedToUserId -eq [string] $technician.user.id) "Il ticket è assegnato al Tecnico"

    $dashboard = Invoke-Api -Method Get -Path "/api/dashboard/summary" -Token $adminToken -Body $null
    Assert-True ($null -ne $dashboard.openTickets) "Dashboard Admin disponibile"

    $audit = Invoke-Api -Method Get -Path "/api/audit?page=1&pageSize=5" -Token $adminToken -Body $null
    Assert-True ($audit.totalCount -ge 1) "Audit Admin disponibile"

    $logoutStatus = Get-HttpStatus -Method Post -Path "/api/auth/logout" -Token $null -Body @{
        refreshToken = $adminRefreshToken
    }
    Assert-True ($logoutStatus -eq 204) "Logout e revoca del refresh token"

    Write-Host ""
    Write-Host "Smoke test completato: $script:checks controlli superati."
    Write-Host "Worker: controlla nei log Render 'Worker avviato' e il riepilogo Console."
}
catch {
    Write-Error "Smoke test fallito: $($_.Exception.Message)"
    exit 1
}
