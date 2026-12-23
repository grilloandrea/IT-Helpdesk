using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Helpdesk.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Helpdesk.E2ETests;

[CollectionDefinition(Name)]
public sealed class E2EEnvironmentCollection : ICollectionFixture<E2EEnvironmentFixture>
{
    public const string Name = "e2e-browser";
}

/// <summary>
/// Starts the API and the published Blazor frontend on ephemeral local ports,
/// resets the dedicated PostgreSQL integration database and owns the Chromium
/// browser used by all E2E scenarios. Processes and temporary directories are
/// always cleaned up, including when startup or a test fails.
/// </summary>
public sealed class E2EEnvironmentFixture : IAsyncLifetime
{
    private const string AdminEmail = "admin@helpdesk.local";
    private const string AdminPassword = "Admin123!";
    private const string TestPassword = "E2eUser123!";

    private readonly StringBuilder _apiLog = new();
    private readonly object _apiLogLock = new();
    private Process? _apiProcess;
    private E2EWebServer? _webServer;
    private IPlaywright? _playwright;
    private string? _apiOutputDirectory;
    private string? _webOutputDirectory;
    private string? _uploadsDirectory;
    private string? _downloadsDirectory;
    private string? _previousBrowserPath;
    private string? _previousDriverPath;
    private int _counter;
    private int _disposed;

    public string RepoRoot { get; private set; } = string.Empty;

    public string RunId { get; private set; } = string.Empty;

    public string ApiBaseUrl { get; private set; } = string.Empty;

    public string WebBaseUrl { get; private set; } = string.Empty;

    public string TempDirectory { get; private set; } = string.Empty;

    public string ArtifactsDirectory { get; private set; } = string.Empty;

    internal E2EApiClient Api { get; private set; } = null!;

    public IBrowser Browser { get; private set; } = null!;

    public E2EUser Admin { get; private set; } = null!;

    public E2EUser EndUser { get; private set; } = null!;

    public E2EUser OtherEndUser { get; private set; } = null!;

    public E2EUser Technician { get; private set; } = null!;

    public string WebUrl(string path) => WebBaseUrl.TrimEnd('/') + "/" + path.TrimStart('/');

    public string NewToken(string prefix)
        => $"{prefix}-{RunId}-{Interlocked.Increment(ref _counter)}";

    public Task<Guid> CreateTicketAsync(
        E2EUser owner,
        string title,
        string description,
        int priority = 1)
        => Api.CreateTicketAsync(owner, title, description, priority);

    public Task<Guid> CreateAssetAsync(
        string assetTag,
        string name,
        int category = 0,
        string? manufacturer = null,
        string? model = null,
        string? serialNumber = null)
        => Api.CreateAssetAsync(Admin, assetTag, name, category, manufacturer, model, serialNumber);

    public async Task<string> CreateAttachmentFileAsync(string fileName, string content)
    {
        Directory.CreateDirectory(_downloadsDirectory!);
        var path = Path.Combine(_downloadsDirectory!, fileName);
        await File.WriteAllTextAsync(path, content);
        return path;
    }

    public string GetDownloadPath(string fileName)
    {
        Directory.CreateDirectory(_downloadsDirectory!);
        return Path.Combine(_downloadsDirectory!, fileName);
    }

    public async Task RunScenarioAsync(
        Func<IPage, Task> scenario,
        Action<BrowserNewContextOptions>? configure = null,
        [CallerMemberName] string testName = "")
    {
        var options = new BrowserNewContextOptions
        {
            BaseURL = WebBaseUrl,
            ViewportSize = new ViewportSize { Width = 1280, Height = 900 },
            Locale = "it-IT",
            AcceptDownloads = true
        };
        configure?.Invoke(options);

        await using var context = await Browser.NewContextAsync(options);
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(15_000);
        page.SetDefaultNavigationTimeout(30_000);

        await context.Tracing.StartAsync(new TracingStartOptions
        {
            Screenshots = true,
            Snapshots = true,
            Sources = false
        });

        try
        {
            await scenario(page);
            await context.Tracing.StopAsync();
        }
        catch
        {
            await CaptureFailureAsync(context, page, testName);
            throw;
        }
    }

    public async Task InitializeAsync()
    {
        try
        {
            await StartAsync();
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async Task DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;

        if (Browser is not null)
        {
            try
            {
                await Browser.CloseAsync();
            }
            catch (PlaywrightException)
            {
                // Browser cleanup is best effort.
            }
        }

        _playwright?.Dispose();

        if (_webServer is not null)
        {
            try
            {
                await _webServer.StopAsync();
            }
            catch (Exception)
            {
                // Web server cleanup is best effort.
            }
        }

        if (_apiProcess is not null)
        {
            E2EProcessRunner.TryKill(_apiProcess);

            using var waitSource = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try
            {
                await _apiProcess.WaitForExitAsync(waitSource.Token);
            }
            catch (OperationCanceledException)
            {
                // Process cleanup is best effort.
            }

            _apiProcess.Dispose();
            _apiProcess = null;
        }

        DeleteTempDirectory();

        Environment.SetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH", _previousBrowserPath);
        Environment.SetEnvironmentVariable("PLAYWRIGHT_DRIVER_SEARCH_PATH", _previousDriverPath);
    }

    private async Task StartAsync()
    {
        RepoRoot = FindRepoRoot();
        RunId = Guid.NewGuid().ToString("N")[..8];
        ArtifactsDirectory = Path.Combine(RepoRoot, "tests", "Helpdesk.E2ETests", "artifacts");
        TempDirectory = Path.Combine(Path.GetTempPath(), "helpdesk-e2e", RunId);
        _apiOutputDirectory = Path.Combine(TempDirectory, "api");
        _webOutputDirectory = Path.Combine(TempDirectory, "web");
        _uploadsDirectory = Path.Combine(TempDirectory, "uploads");
        _downloadsDirectory = Path.Combine(TempDirectory, "downloads");
        Directory.CreateDirectory(TempDirectory);
        Directory.CreateDirectory(_uploadsDirectory);
        Directory.CreateDirectory(_downloadsDirectory);

        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;

        var connectionString = E2EDatabase.GetConnectionString();
        await E2EDatabase.ResetAsync(connectionString);

        await PublishAsync(
            Path.Combine(RepoRoot, "src", "Helpdesk.Api", "Helpdesk.Api.csproj"),
            _apiOutputDirectory);
        await PublishAsync(
            Path.Combine(RepoRoot, "src", "Helpdesk.Web", "Helpdesk.Web.csproj"),
            _webOutputDirectory);

        var apiPort = GetFreePort();
        var webPort = GetFreePort(apiPort);
        ApiBaseUrl = $"http://127.0.0.1:{apiPort}";
        WebBaseUrl = $"http://127.0.0.1:{webPort}";

        var webRoot = Path.Combine(_webOutputDirectory, "wwwroot");
        await File.WriteAllTextAsync(
            Path.Combine(webRoot, "appsettings.json"),
            $$"""
            {
              "ApiBaseUrl": "{{ApiBaseUrl}}"
            }
            """);

        _apiProcess = StartApiProcess(connectionString);
        await WaitForUrlAsync($"{ApiBaseUrl}/health", "health check API", TimeSpan.FromSeconds(90));

        _webServer = new E2EWebServer(WebBaseUrl);
        await _webServer.StartAsync(webRoot);
        await WaitForUrlAsync($"{WebBaseUrl}/", "frontend Blazor", TimeSpan.FromSeconds(30));

        await StartBrowserAsync();

        Api = new E2EApiClient(ApiBaseUrl);
        Admin = await Api.LoginAsync(AdminEmail, AdminPassword);
        EndUser = await Api.RegisterAsync(
            Admin.AccessToken,
            $"e2e-user-{RunId}@example.com",
            TestPassword,
            "Elena",
            $"Utente {RunId}",
            "QA",
            role: null);
        OtherEndUser = await Api.RegisterAsync(
            Admin.AccessToken,
            $"e2e-other-{RunId}@example.com",
            TestPassword,
            "Paolo",
            $"Altro {RunId}",
            "Amministrazione",
            role: null);
        Technician = await Api.RegisterAsync(
            Admin.AccessToken,
            $"e2e-tech-{RunId}@example.com",
            TestPassword,
            "Marco",
            $"Tecnico {RunId}",
            "IT Support",
            "Tecnico");
    }

    private Process StartApiProcess(string connectionString)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = _apiOutputDirectory!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        startInfo.ArgumentList.Add(Path.Combine(_apiOutputDirectory!, "Helpdesk.Api.dll"));
        startInfo.ArgumentList.Add("--urls");
        startInfo.ArgumentList.Add(ApiBaseUrl);

        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Testing";
        startInfo.Environment["ConnectionStrings__DefaultConnection"] = connectionString;
        startInfo.Environment["Database__ApplyMigrationsOnStartup"] = "true";
        startInfo.Environment["Database__SeedDemoData"] = "true";
        startInfo.Environment["Attachments__StoragePath"] = _uploadsDirectory!;
        startInfo.Environment["Jwt__Key"] = $"helpdesk-e2e-signing-key-{RunId}-2026-12-23";
        startInfo.Environment["Jwt__Issuer"] = "Helpdesk.Api";
        startInfo.Environment["Jwt__Audience"] = "Helpdesk.Client";
        startInfo.Environment["Cors__AllowedOrigins__0"] = WebBaseUrl;
        startInfo.Environment["Worker__Enabled"] = "false";
        startInfo.Environment["Email__Provider"] = "Console";
        startInfo.Environment["Logging__LogLevel__Default"] = "Warning";
        startInfo.Environment["Logging__LogLevel__Microsoft.AspNetCore"] = "Warning";

        var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, args) => AppendApiLog(args.Data);
        process.ErrorDataReceived += (_, args) => AppendApiLog(args.Data);

        if (!process.Start())
        {
            throw new InvalidOperationException("Impossibile avviare il processo API per i test E2E.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private async Task StartBrowserAsync()
    {
        var browsersPath = Path.Combine(RepoRoot, "tests", "Helpdesk.E2ETests", ".playwright");
        Directory.CreateDirectory(browsersPath);

        _previousBrowserPath = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH");
        _previousDriverPath = Environment.GetEnvironmentVariable("PLAYWRIGHT_DRIVER_SEARCH_PATH");
        Environment.SetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH", browsersPath);
        Environment.SetEnvironmentVariable("PLAYWRIGHT_DRIVER_SEARCH_PATH", AppContext.BaseDirectory);

        if (!Directory.EnumerateDirectories(browsersPath, "chromium-*").Any())
        {
            var exitCode = Microsoft.Playwright.Program.Main(["install", "chromium"]);
            if (exitCode != 0)
            {
                throw new InvalidOperationException(
                    "Installazione di Chromium per Playwright fallita. " +
                    "Esegui tests/Helpdesk.E2ETests/install-browsers.ps1 e riprova.");
            }
        }

        _playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        });
    }

    private static async Task PublishAsync(string projectPath, string outputPath)
    {
        var result = await E2EProcessRunner.RunAsync(
            "dotnet",
            ["publish", projectPath, "-c", "Release", "-o", outputPath, "--nologo", "-v", "quiet"],
            Path.GetDirectoryName(projectPath)!,
            timeout: TimeSpan.FromMinutes(5));

        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Publish fallito per '{projectPath}' (exit {result.ExitCode}): " +
                Truncate(result.StandardError + Environment.NewLine + result.StandardOutput));
        }
    }

    private async Task WaitForUrlAsync(string url, string description, TimeSpan timeout)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        using var timeoutSource = new CancellationTokenSource(timeout);
        Exception? lastError = null;

        while (!timeoutSource.IsCancellationRequested)
        {
            if (_apiProcess is { HasExited: true } && url.StartsWith(ApiBaseUrl, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"L'API è terminata prima di rispondere a {description}. Log:{Environment.NewLine}{GetApiLog()}");
            }

            try
            {
                using var response = await client.GetAsync(url, timeoutSource.Token);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }

                lastError = new HttpRequestException($"HTTP {(int)response.StatusCode}");
            }
            catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
            {
                lastError = exception;
            }

            try
            {
                await Task.Delay(200, timeoutSource.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        throw new TimeoutException(
            $"Timeout in attesa di {description} su {url}: {lastError?.Message}{Environment.NewLine}" +
            $"Log API:{Environment.NewLine}{GetApiLog()}");
    }

    private void AppendApiLog(string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (_apiLogLock)
        {
            _apiLog.AppendLine(line);
            if (_apiLog.Length > 20_000)
            {
                _apiLog.Remove(0, _apiLog.Length - 10_000);
            }
        }
    }

    private string GetApiLog()
    {
        lock (_apiLogLock)
        {
            return _apiLog.ToString();
        }
    }

    private static int GetFreePort(int? excludedPort = null)
    {
        while (true)
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();

            if (port != excludedPort)
            {
                return port;
            }
        }
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "ITHelpdesk.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            "Root del repository non trovata: assicurati di eseguire i test dal checkout del progetto.");
    }

    private async Task CaptureFailureAsync(IBrowserContext context, IPage page, string testName)
    {
        Directory.CreateDirectory(ArtifactsDirectory);
        var safeName = Regex.Replace(testName, "[^A-Za-z0-9_.-]", "_");
        var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
        var screenshotPath = Path.Combine(ArtifactsDirectory, $"{safeName}-{stamp}.png");
        var tracePath = Path.Combine(ArtifactsDirectory, $"{safeName}-{stamp}.zip");

        try
        {
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = screenshotPath,
                FullPage = true
            });
        }
        catch (PlaywrightException)
        {
            // The page may already be closed or the browser may have crashed.
        }

        try
        {
            await context.Tracing.StopAsync(new TracingStopOptions { Path = tracePath });
            E2EArtifactSanitizer.SanitizeTrace(tracePath);
        }
        catch (Exception)
        {
            // Trace capture and sanitization are best effort; never keep an unsanitized trace.
            try
            {
                File.Delete(tracePath);
            }
            catch (IOException)
            {
                // Artifact cleanup is best effort.
            }
            catch (UnauthorizedAccessException)
            {
                // Artifact cleanup is best effort.
            }
        }
    }

    private void DeleteTempDirectory()
    {
        if (string.IsNullOrWhiteSpace(TempDirectory))
        {
            return;
        }

        for (var attempt = 0; attempt < 10 && Directory.Exists(TempDirectory); attempt++)
        {
            try
            {
                Directory.Delete(TempDirectory, recursive: true);
                return;
            }
            catch (IOException)
            {
                Thread.Sleep(200);
            }
            catch (UnauthorizedAccessException)
            {
                Thread.Sleep(200);
            }
        }
    }

    private void OnProcessExit(object? sender, EventArgs e)
    {
        E2EProcessRunner.TryKill(_apiProcess);
        DeleteTempDirectory();
    }

    private static string Truncate(string value)
        => value.Length <= 4000 ? value : value[..4000] + "...";
}
