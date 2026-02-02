using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Server.IIS;
using Microsoft.Extensions.Configuration;
using System.Threading.RateLimiting;
using System.IO;
using System.Text;
using System.Text.Json;

if (args.Length is 1 or 2)
{
    var inputPath = args[0];
    if (!File.Exists(inputPath))
    {
        Console.Error.WriteLine("Input file not found: " + inputPath);
        return;
    }

    var outputPath = args.Length == 2 ? args[1] : inputPath;
    var inputText = File.ReadAllText(inputPath);
    var formatted = PickBasicFormatter.Format(inputText, LoadDefaultOptions());
    File.WriteAllText(outputPath, formatted);
    Console.WriteLine("Formatted " + inputPath + " -> " + outputPath);
    return;
}

if (args.Length > 2)
{
    Console.Error.WriteLine("Usage: PickBasicFormatterApi <inputPath> [outputPath]");
    return;
}

var builder = WebApplication.CreateBuilder(args);
var formatterDefaults = builder.Configuration.GetSection("FormatterDefaults").Get<FormatterDefaults>() ?? new FormatterDefaults();
var securityOptions = builder.Configuration.GetSection("ApiSecurity").Get<ApiSecurityOptions>() ?? new ApiSecurityOptions();
var defaultOptions = formatterDefaults.ToFormatOptions();

// Allow large requests (default is typically ~30MB for Kestrel, but can be smaller depending on hosting).
// This covers your stated range (~600 KB) comfortably.
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024; // 10 MB
});

builder.Services.Configure<IISServerOptions>(options =>
{
    options.MaxRequestBodySize = 10 * 1024 * 1024; // 10 MB
});

if (securityOptions.RateLimitPerMinute > 0)
{
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var key = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            return RateLimitPartition.GetFixedWindowLimiter(
                key,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = securityOptions.RateLimitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = securityOptions.RateLimitPerMinute,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                });
        });
    });
}

var app = builder.Build();

if (securityOptions.RateLimitPerMinute > 0)
{
    app.UseRateLimiter();
}

if (!string.IsNullOrWhiteSpace(securityOptions.ApiKey))
{
    app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/format", StringComparison.OrdinalIgnoreCase))
        {
            if (!context.Request.Headers.TryGetValue("X-API-Key", out var apiKeyHeader) ||
                !string.Equals(apiKeyHeader.ToString(), securityOptions.ApiKey, StringComparison.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsync("Unauthorized");
                return;
            }
        }

        await next();
    });
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api", () => Results.Text("Pick BASIC Formatter API. POST /format", "text/plain"));

app.MapPost("/format",
    async (HttpRequest request) =>
    {
        // Support both JSON and text/plain.
        string inputText;

        if (request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) == true)
        {
            request.EnableBuffering();
            using var reader = new StreamReader(request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 64 * 1024, leaveOpen: true);
            var bodyText = await reader.ReadToEndAsync();
            request.Body.Position = 0;

            try
            {
                var body = JsonSerializer.Deserialize<FormatRequest>(bodyText);
                inputText = body?.Text ?? string.Empty;
            }
            catch (JsonException)
            {
                inputText = string.Empty;
            }
        }
        else
        {
            // text/plain or anything else: read raw body
            request.EnableBuffering();
            using var reader = new StreamReader(request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 64 * 1024, leaveOpen: true);
            inputText = await reader.ReadToEndAsync();
            request.Body.Position = 0;
        }

        var formatted = PickBasicFormatter.Format(inputText, defaultOptions);
        return Results.Text(formatted, "text/plain; charset=utf-8");
    })
    // Also allow big payloads per-endpoint (useful if a reverse proxy overrides global limits).
    .WithMetadata(new RequestSizeLimitAttribute(10 * 1024 * 1024));

app.MapPost("/format/options",
    async (HttpRequest request) =>
    {
        if (request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) != true)
        {
            return Results.BadRequest("Content-Type must be application/json");
        }

        request.EnableBuffering();
        using var reader = new StreamReader(request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 64 * 1024, leaveOpen: true);
        var bodyText = await reader.ReadToEndAsync();
        request.Body.Position = 0;

        try
        {
            var body = JsonSerializer.Deserialize<FormatRequestWithOptions>(bodyText);
            var inputText = body?.Text ?? string.Empty;
            var options = body?.Options ?? defaultOptions;
            var formatted = PickBasicFormatter.Format(inputText, options);
            return Results.Text(formatted, "text/plain; charset=utf-8");
        }
        catch (JsonException)
        {
            return Results.BadRequest("Invalid JSON payload.");
        }
    })
    .WithMetadata(new RequestSizeLimitAttribute(10 * 1024 * 1024));

app.Run();

static PickBasicFormatter.FormatOptions LoadDefaultOptions()
{
    var config = new ConfigurationBuilder()
        .SetBasePath(Directory.GetCurrentDirectory())
        .AddJsonFile("appsettings.json", optional: true)
        .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: true)
        .Build();

    var defaults = config.GetSection("FormatterDefaults").Get<FormatterDefaults>() ?? new FormatterDefaults();
    return defaults.ToFormatOptions();
}
