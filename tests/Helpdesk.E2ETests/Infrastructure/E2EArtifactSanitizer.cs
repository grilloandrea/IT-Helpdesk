using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Helpdesk.E2ETests.Infrastructure;

/// <summary>
/// Removes credentials and tokens from Playwright trace archives before they
/// can be uploaded as CI failure artifacts.
/// </summary>
internal static class E2EArtifactSanitizer
{
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".trace",
        ".network",
        ".stacks",
        ".json",
        ".html",
        ".htm",
        ".css",
        ".txt",
        ".xml",
        ".svg",
        ".js"
    };

    private static readonly string[] KnownSecrets =
    [
        "Admin123!",
        "Tecnico123!",
        "Utente123!",
        "E2eUser123!"
    ];

    private static readonly Regex JsonSecretPropertyRegex = new(
        "\"(token|refreshToken|accessToken|password|currentPassword|newPassword|authorization)\"\\s*:\\s*\"[^\"]*\"",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex BearerRegex = new(
        @"\bBearer\s+[A-Za-z0-9._~+/=-]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex JwtRegex = new(
        @"\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\b",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static void SanitizeTrace(string tracePath)
    {
        if (!File.Exists(tracePath))
        {
            return;
        }

        var tempPath = tracePath + ".sanitized";
        File.Delete(tempPath);

        try
        {
            using (var source = ZipFile.OpenRead(tracePath))
            using (var destination = ZipFile.Open(tempPath, ZipArchiveMode.Create))
            {
                foreach (var entry in source.Entries)
                {
                    var output = destination.CreateEntry(entry.FullName, CompressionLevel.Optimal);
                    using var input = entry.Open();
                    using var outputStream = output.Open();

                    if (IsTextEntry(entry.FullName))
                    {
                        using var reader = new StreamReader(input, Encoding.UTF8, detectEncodingFromByteOrderMarks: false);
                        var text = reader.ReadToEnd();
                        var sanitized = SanitizeText(text);
                        var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(sanitized);
                        outputStream.Write(bytes);
                    }
                    else
                    {
                        input.CopyTo(outputStream);
                    }
                }
            }

            File.Move(tempPath, tracePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static bool IsTextEntry(string entryName)
        => TextExtensions.Contains(Path.GetExtension(entryName));

    private static string SanitizeText(string text)
    {
        var sanitized = JsonSecretPropertyRegex.Replace(
            text,
            match => $"\"{match.Groups[1].Value}\":\"[REDACTED]\"");

        sanitized = BearerRegex.Replace(sanitized, "Bearer [REDACTED]");
        sanitized = JwtRegex.Replace(sanitized, "[REDACTED_JWT]");

        foreach (var secret in KnownSecrets)
        {
            sanitized = sanitized.Replace(secret, "[REDACTED]", StringComparison.Ordinal);
        }

        return sanitized;
    }
}
