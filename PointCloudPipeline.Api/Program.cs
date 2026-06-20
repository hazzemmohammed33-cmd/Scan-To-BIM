using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PointCloudEngine.IO;
using PointCloudEngine.Models;
using PointCloudPipeline.Api.Auth;
using PointCloudPipeline.Api.Chat;
using PointCloudPipeline.Api.Jobs;
using PointCloudPipeline.Api.RevitReview;

const string StudioCorsPolicy = "StudioCors";

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 512L * 1024L * 1024L;
});

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 512L * 1024L * 1024L;
});

builder.Services.AddCors(options =>
{
    options.AddPolicy(StudioCorsPolicy, policy =>
    {
        policy
            .SetIsOriginAllowed(origin =>
            {
                if (string.Equals(origin, "https://scan-to-bim-studio.local", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri? parsedOrigin))
                {
                    return false;
                }

                bool isLoopbackHost =
                    string.Equals(parsedOrigin.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(parsedOrigin.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase);

                bool isAllowedDevPort =
                    parsedOrigin.Port == 4175 ||
                    (parsedOrigin.Port >= 5173 && parsedOrigin.Port <= 5199);

                return string.Equals(parsedOrigin.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                       isLoopbackHost &&
                       isAllowedDevPort;
            })
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("X-Scan-Source");
    });
});

builder.Services.AddAuthorization();
builder.Services
    .AddAuthentication(ApiKeyAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
        ApiKeyAuthenticationHandler.SchemeName,
        _ => { });

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        if (HttpMethods.IsOptions(context.Request.Method) ||
            context.Request.Path.StartsWithSegments("/health"))
        {
            return RateLimitPartition.GetNoLimiter("cors-and-health");
        }

        string partitionKey = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
    });
});

builder.Services.Configure<ApiJobOptions>(builder.Configuration.GetSection(ApiJobOptions.SectionName));
builder.Services.AddSingleton<IJobRepository, InMemoryJobRepository>();
builder.Services.AddSingleton<IJobQueue, InMemoryJobQueue>();
builder.Services.AddSingleton<RevitReviewService>();
builder.Services.AddHostedService<PipelineJobProcessor>();

var app = builder.Build();

app.UseCors(StudioCorsPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
app.MapGet("/health/ready", () => Results.Ok(new { status = "ready" }));

app.MapGet("/health/services", async (CancellationToken ct) =>
{
    var services = new Dictionary<string, object>();
    
    // Check API itself
    services["api"] = new { status = "ok", endpoint = "http://localhost:5055" };
    
    // Check Ollama sidecar
    try
    {
        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromSeconds(3);
        var sidecarResponse = await client.GetAsync("http://127.0.0.1:8765/health", ct);
        if (sidecarResponse.IsSuccessStatusCode)
        {
            var sidecarHealth = await JsonSerializer.DeserializeAsync<Dictionary<string, object>>(await sidecarResponse.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            services["sidecar"] = new { status = "ok", endpoint = "http://127.0.0.1:8765", model = sidecarHealth?.GetValueOrDefault("configured_model")?.ToString() };
        }
        else
        {
            services["sidecar"] = new { status = "error", endpoint = "http://127.0.0.1:8765" };
        }
    }
    catch
    {
        services["sidecar"] = new { status = "unreachable", endpoint = "http://127.0.0.1:8765" };
    }
    
    // Check Ollama
    try
    {
        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromSeconds(3);
        var ollamaResponse = await client.GetAsync("http://127.0.0.1:11434/api/version", ct);
        if (ollamaResponse.IsSuccessStatusCode)
        {
            services["ollama"] = new { status = "ok", endpoint = "http://127.0.0.1:11434" };
        }
        else
        {
            services["ollama"] = new { status = "error", endpoint = "http://127.0.0.1:11434" };
        }
    }
    catch
    {
        services["ollama"] = new { status = "unreachable", endpoint = "http://127.0.0.1:11434" };
    }
    
    return Results.Ok(services);
});

app.MapPost("/v1/jobs", [Authorize] async (
    [FromBody] CreateJobRequest request,
    ClaimsPrincipal user,
    IJobRepository repository,
    IJobQueue queue,
    IOptions<ApiJobOptions> options,
    CancellationToken cancellationToken) =>
{
    string? subject = user.FindFirstValue(ClaimTypes.NameIdentifier);
    if (string.IsNullOrWhiteSpace(subject))
    {
        return Results.Unauthorized();
    }

    if (string.IsNullOrWhiteSpace(request.InputFilePath))
    {
        return Results.BadRequest(new { error = "inputFilePath is required." });
    }

    string normalizedInput = Path.GetFullPath(request.InputFilePath);
    if (!File.Exists(normalizedInput))
    {
        return Results.BadRequest(new { error = $"Input file does not exist: {normalizedInput}" });
    }

    string jobsRoot = ResolveJobsRoot(options.Value);

    string jobId = Guid.NewGuid().ToString("N");
    string workDirectory = Path.Combine(jobsRoot, jobId);

    string pythonExecutable = ApiJobPathResolver.ResolvePythonExecutable(
        options.Value.PythonExecutable,
        options.Value.ScriptsRootDirectory);
    var config = request.ToPipelineConfig(
        normalizedInput,
        workDirectory,
        pythonExecutable);

    var job = JobRecord.CreateQueued(
        id: jobId,
        createdBy: subject,
        inputFilePath: normalizedInput,
        outputDirectory: workDirectory,
        pipelineConfig: config,
        processingDirectives: request.ToProcessingDirectives());

    await repository.CreateAsync(job, cancellationToken);
    await queue.EnqueueAsync(jobId, cancellationToken);

    return Results.Accepted($"/v1/jobs/{jobId}", new
    {
        id = jobId,
        status = job.Status.ToString().ToLowerInvariant(),
        outputDirectory = workDirectory
    });
});

app.MapPost("/v1/jobs/upload", [Authorize] async (
    HttpRequest httpRequest,
    ClaimsPrincipal user,
    IJobRepository repository,
    IJobQueue queue,
    IOptions<ApiJobOptions> options,
    CancellationToken cancellationToken) =>
{
    try
    {
        string? subject = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(subject))
        {
            return Results.Unauthorized();
        }

        if (!httpRequest.HasFormContentType)
        {
            return Results.BadRequest(new { error = "multipart/form-data is required." });
        }

        IFormCollection form = await httpRequest.ReadFormAsync(cancellationToken);
        IFormFile? inputFile = form.Files.GetFile("file") ?? form.Files.GetFile("inputFile");
        if (inputFile is null || inputFile.Length == 0)
        {
            return Results.BadRequest(new { error = "file is required." });
        }

        string inputExtension = Path.GetExtension(inputFile.FileName);
        if (!string.Equals(inputExtension, ".xyz", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(inputExtension, ".txt", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(inputExtension, ".e57", StringComparison.OrdinalIgnoreCase))
        {
            return Results.BadRequest(new { error = "Only .xyz, .txt, or .e57 upload jobs are supported by the current API." });
        }

        CreateJobRequest request = CreateJobRequest.FromForm(form);
        string areaName = SafePathPart(request.AreaName, "Area");
        string roomName = SafePathPart(request.RoomName, Path.GetFileNameWithoutExtension(inputFile.FileName));
        string roomRoot = Path.Combine(ResolveJobsRoot(options.Value), areaName, roomName);
        string outputDirectory = Path.Combine(roomRoot, "IntegratedMode");
        string inputDirectory = Path.Combine(roomRoot, "Input");

        bool previewOnly = form.TryGetValue("PreviewOnly", out var previewOnlyValue) &&
            bool.TryParse(previewOnlyValue, out bool previewOnlyParsed) && previewOnlyParsed;

        if (!previewOnly)
        {
            if (request.Force && Directory.Exists(outputDirectory))
            {
                Directory.Delete(outputDirectory, recursive: true);
            }

            Directory.CreateDirectory(outputDirectory);
        }

        Directory.CreateDirectory(inputDirectory);

        string safeFileName = SafePathPart(Path.GetFileNameWithoutExtension(inputFile.FileName), "upload") + inputExtension.ToLowerInvariant();
        string uploadPath = Path.Combine(inputDirectory, safeFileName);
        await using (var output = File.Create(uploadPath))
        {
            await inputFile.CopyToAsync(output, cancellationToken);
        }

        if (string.Equals(inputExtension, ".e57", StringComparison.OrdinalIgnoreCase))
        {
            E57PreviewConversionWorker.Queue(uploadPath, inputDirectory);
        }

        if (previewOnly)
        {
            string previewId = "preview-" + Guid.NewGuid().ToString("N");
            return Results.Accepted($"/v1/jobs/{previewId}", new
            {
                id = previewId,
                status = "queued",
                outputDirectory = inputDirectory,
                uploadedFilePath = uploadPath
            });
        }

        request = CreateJobRequest.FromForm(form, uploadPath);
        string pythonExecutable = ApiJobPathResolver.ResolvePythonExecutable(
            options.Value.PythonExecutable,
            options.Value.ScriptsRootDirectory);
        var config = request.ToPipelineConfig(
            uploadPath,
            outputDirectory,
            pythonExecutable);

        string jobId = Guid.NewGuid().ToString("N");
        var job = JobRecord.CreateQueued(
            id: jobId,
            createdBy: subject,
            inputFilePath: uploadPath,
            outputDirectory: outputDirectory,
            pipelineConfig: config,
            processingDirectives: request.ToProcessingDirectives());

        await repository.CreateAsync(job, cancellationToken);
        await queue.EnqueueAsync(jobId, cancellationToken);

        return Results.Accepted($"/v1/jobs/{jobId}", new
        {
            id = jobId,
            status = job.Status.ToString().ToLowerInvariant(),
            outputDirectory,
            uploadedFilePath = uploadPath
        });
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Upload endpoint error: {ex}");
        return Results.Problem($"Upload failed: {ex.Message}", statusCode: 500);
    }
});

app.MapDelete("/v1/scan-storage", [Authorize] (
    [FromQuery] string areaName,
    [FromQuery] string roomName,
    IOptions<ApiJobOptions> options) =>
{
    string jobsRoot = Path.GetFullPath(ResolveJobsRoot(options.Value));
    string safeAreaName = SafePathPart(areaName, "Area");
    string safeRoomName = SafePathPart(roomName, "Room");
    string roomRoot = Path.GetFullPath(Path.Combine(jobsRoot, safeAreaName, safeRoomName));
    string relative = Path.GetRelativePath(jobsRoot, roomRoot);
    if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
    {
        return Results.BadRequest(new { error = "Scan storage path is outside the configured jobs root." });
    }

    if (Directory.Exists(roomRoot))
    {
        Directory.Delete(roomRoot, recursive: true);
    }

    return Results.NoContent();
});

app.MapGet("/v1/scan-storage/input", [Authorize] (
    [FromQuery] string areaName,
    [FromQuery] string roomName,
    HttpResponse response,
    IOptions<ApiJobOptions> options) =>
{
    string jobsRoot = Path.GetFullPath(ResolveJobsRoot(options.Value));
    string safeAreaName = SafePathPart(areaName, "Area");
    string safeRoomName = SafePathPart(roomName, "Room");
    string inputDirectory = Path.GetFullPath(Path.Combine(jobsRoot, safeAreaName, safeRoomName, "Input"));
    string relative = Path.GetRelativePath(jobsRoot, inputDirectory);
    if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
    {
        return Results.BadRequest(new { error = "Scan input path is outside the configured jobs root." });
    }

    if (!Directory.Exists(inputDirectory))
    {
        return Results.NotFound(new { error = "Scan input directory does not exist." });
    }

    string? inputPath = Directory
        .EnumerateFiles(inputDirectory)
        .Where(path =>
            string.Equals(Path.GetExtension(path), ".xyz", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Path.GetExtension(path), ".txt", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Path.GetExtension(path), ".e57", StringComparison.OrdinalIgnoreCase))
        .OrderBy(path => string.Equals(Path.GetExtension(path), ".xyz", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
        .ThenBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
        .FirstOrDefault();

    if (inputPath is null)
    {
        return Results.NotFound(new { error = "No XYZ or TXT input file is available for this scan." });
    }

    // Never serve raw E57 binary as text — the E57PreviewConversionWorker writes a .xyz alongside it.
    // Return 404 so the caller knows to retry until the XYZ is ready.
    if (string.Equals(Path.GetExtension(inputPath), ".e57", StringComparison.OrdinalIgnoreCase))
    {
        return Results.NotFound(new { error = "E57 to XYZ preview conversion is still in progress; retry shortly." });
    }

    response.Headers["X-Scan-Source"] = $"{safeAreaName}/{safeRoomName}/Input/{Path.GetFileName(inputPath)}";
    return Results.File(
        inputPath,
        ContentTypeForArtifactPath(inputPath),
        Path.GetFileName(inputPath),
        enableRangeProcessing: true);
});

app.MapGet("/v1/scan-storage/artifact", [Authorize] (
    [FromQuery] string areaName,
    [FromQuery] string roomName,
    [FromQuery] string kind,
    HttpResponse response,
    IOptions<ApiJobOptions> options) =>
{
    if (!TryGetArtifactSuffix(kind, out string? suffix))
    {
        return Results.BadRequest(new { error = $"Unsupported artifact kind: {kind}" });
    }

    string jobsRoot = Path.GetFullPath(ResolveJobsRoot(options.Value));
    string safeAreaName = SafePathPart(areaName, "Area");
    string safeRoomName = SafePathPart(roomName, "Room");
    string outputDirectory = Path.GetFullPath(Path.Combine(jobsRoot, safeAreaName, safeRoomName, "IntegratedMode"));
    string relative = Path.GetRelativePath(jobsRoot, outputDirectory);
    if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
    {
        return Results.BadRequest(new { error = "Scan artifact path is outside the configured jobs root." });
    }

    if (!Directory.Exists(outputDirectory))
    {
        return Results.NotFound(new { error = "IntegratedMode artifact directory does not exist." });
    }

    string? artifactPath = Directory
        .EnumerateFiles(outputDirectory, $"*_{suffix}")
        .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
        .FirstOrDefault();

    if (artifactPath is null)
    {
        return Results.NotFound(new { error = $"Artifact is not available: {kind}" });
    }

    response.Headers["X-Scan-Source"] = $"{safeAreaName}/{safeRoomName}/IntegratedMode/{Path.GetFileName(artifactPath)}";
    return Results.File(
        artifactPath,
        ContentTypeForArtifactPath(artifactPath),
        Path.GetFileName(artifactPath),
        enableRangeProcessing: true);
});

app.MapGet("/v1/jobs/{id}", [Authorize] async (string id, IJobRepository repository, CancellationToken cancellationToken) =>
{
    JobRecord? job = await repository.GetAsync(id, cancellationToken);
    return job is null
        ? Results.NotFound()
        : Results.Ok(job.ToStatusResponse());
});

app.MapGet("/v1/jobs/{id}/artifacts", [Authorize] async (string id, IJobRepository repository, CancellationToken cancellationToken) =>
{
    JobRecord? job = await repository.GetAsync(id, cancellationToken);
    return job is null ? Results.NotFound() : Results.Ok(job.Artifacts);
});

app.MapGet("/v1/jobs/{id}/review-queue", [Authorize] async (
    string id,
    IJobRepository repository,
    RevitReviewService reviewService,
    CancellationToken cancellationToken) =>
{
    JobRecord? job = await repository.GetAsync(id, cancellationToken);
    if (job is null)
    {
        return Results.NotFound();
    }

    try
    {
        return Results.Ok(reviewService.GetQueue(job));
    }
    catch (Exception ex) when (
        ex is InvalidOperationException ||
        ex is FileNotFoundException ||
        ex is JsonException)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapPost("/v1/jobs/{id}/review/confirm", [Authorize] async (
    string id,
    [FromBody] RevitReviewRequest request,
    IJobRepository repository,
    RevitReviewService reviewService,
    CancellationToken cancellationToken) =>
{
    JobRecord? job = await repository.GetAsync(id, cancellationToken);
    if (job is null)
    {
        return Results.NotFound();
    }

    try
    {
        RevitReviewResponse response = await reviewService.ConfirmAsync(job, request, cancellationToken);
        await repository.UpdateAsync(job, cancellationToken);
        return Results.Ok(response);
    }
    catch (Exception ex) when (
        ex is InvalidOperationException ||
        ex is FileNotFoundException ||
        ex is JsonException)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapPost("/api/jobs/{id}/review/confirm", [Authorize] async (
    string id,
    [FromBody] RevitReviewRequest request,
    IJobRepository repository,
    RevitReviewService reviewService,
    CancellationToken cancellationToken) =>
{
    JobRecord? job = await repository.GetAsync(id, cancellationToken);
    if (job is null)
    {
        return Results.NotFound();
    }

    try
    {
        RevitReviewResponse response = await reviewService.ConfirmAsync(job, request, cancellationToken);
        await repository.UpdateAsync(job, cancellationToken);
        return Results.Ok(response);
    }
    catch (Exception ex) when (
        ex is InvalidOperationException ||
        ex is FileNotFoundException ||
        ex is JsonException)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapGet("/v1/jobs/{id}/artifacts/{kind}/content", [Authorize] async (
    string id,
    string kind,
    IJobRepository repository,
    CancellationToken cancellationToken) =>
{
    JobRecord? job = await repository.GetAsync(id, cancellationToken);
    if (job is null)
    {
        return Results.NotFound();
    }

    ArtifactRecord? artifact = job.Artifacts.FirstOrDefault(entry =>
        string.Equals(entry.Kind, kind, StringComparison.OrdinalIgnoreCase));
    if (artifact is null)
    {
        return Results.NotFound(new { error = $"Artifact is not available: {kind}" });
    }

    string outputDirectory = Path.GetFullPath(job.OutputDirectory);
    string artifactPath = Path.GetFullPath(artifact.Path);
    string relative = Path.GetRelativePath(outputDirectory, artifactPath);
    if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
    {
        return Results.BadRequest(new { error = "Artifact path is outside the job output directory." });
    }

    if (!File.Exists(artifactPath))
    {
        return Results.NotFound(new { error = "Artifact file no longer exists." });
    }

    return Results.File(
        artifactPath,
        ContentTypeForArtifactPath(artifactPath),
        Path.GetFileName(artifactPath),
        enableRangeProcessing: true);
});

app.MapPost("/api/chat/message", async (
    [FromBody] ChatRequest request,
    ClaimsPrincipal user,
    IJobRepository repository,
    IJobQueue queue,
    IOptions<ApiJobOptions> options,
    CancellationToken cancellationToken) =>
{
    string userMessage = request.Message?.Trim() ?? string.Empty;
    string lowerMessage = userMessage.ToLowerInvariant();

    if (string.IsNullOrWhiteSpace(userMessage) ||
        (lowerMessage == "hi" || lowerMessage == "hello" || lowerMessage == "what can you do?" ||
         lowerMessage == "help" || lowerMessage.Contains("summarize") || lowerMessage.Contains("ready") ||
         lowerMessage.Contains("explain") || lowerMessage.Contains("current process")))
    {
        return Results.Ok(new ChatResponse(
            AssistantMessage: "Hi, I'm ready to help process the current point cloud.",
            InScope: true,
            Intent: ChatIntent.ChatOnly,
            RequiresConfirmation: false,
            Command: null,
            ConfirmationAction: null));
    }

    if (lowerMessage.Contains("recipe") || lowerMessage.Contains("cook") ||
        lowerMessage.Contains("politic") || lowerMessage.Contains("medical") ||
        (!lowerMessage.Contains("wall") && !lowerMessage.Contains("floor") && !lowerMessage.Contains("ceiling") &&
         !lowerMessage.Contains("door") && !lowerMessage.Contains("window") && !lowerMessage.Contains("column") &&
         !lowerMessage.Contains("beam") && !lowerMessage.Contains("structural") && !lowerMessage.Contains("hvac") &&
         !lowerMessage.Contains("process") && !lowerMessage.Contains("review")))
    {
        return Results.Ok(new ChatResponse(
            AssistantMessage: "This is outside the Scan-to-BIM workflow. Do you want me to process the current point cloud instead?",
            InScope: false,
            Intent: ChatIntent.OutOfScope,
            RequiresConfirmation: true,
            Command: null,
            ConfirmationAction: new ConfirmationAction(ChatCommandType.ProcessPointCloud)));
    }

    var elementScope = new List<string>();
    var excludeElements = new List<string>();

    if (lowerMessage.Contains("wall")) elementScope.Add(ElementNames.Walls);
    if (lowerMessage.Contains("floor")) elementScope.Add(ElementNames.Floors);
    if (lowerMessage.Contains("ceiling")) elementScope.Add(ElementNames.Ceilings);
    if (lowerMessage.Contains("door")) elementScope.Add(ElementNames.Doors);
    if (lowerMessage.Contains("window")) elementScope.Add(ElementNames.Windows);
    if (lowerMessage.Contains("column")) elementScope.Add(ElementNames.Columns);
    if (lowerMessage.Contains("beam")) elementScope.Add(ElementNames.Beams);
    if (lowerMessage.Contains("structural") &&
        (lowerMessage.Contains("ignore") ||
         lowerMessage.Contains("disregard") ||
         lowerMessage.Contains("exclude") ||
         lowerMessage.Contains("without") ||
         lowerMessage.Contains("don't") ||
         lowerMessage.Contains("dont") ||
         lowerMessage.Contains("do not")))
    {
        excludeElements.Add(ElementNames.Columns);
        excludeElements.Add(ElementNames.Beams);
    }

    if (lowerMessage.Contains("ignore") || lowerMessage.Contains("disregard") || lowerMessage.Contains("exclude") || lowerMessage.Contains("without"))
    {
        foreach (var elem in elementScope.ToList())
        {
            excludeElements.Add(elem);
        }
        elementScope.Clear();
    }

    excludeElements = excludeElements.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    return Results.Ok(new ChatResponse(
            AssistantMessage: "Got it. I'll process the current point cloud with the specified directives.",
            InScope: true,
            Intent: ChatIntent.ProcessPointCloud,
            RequiresConfirmation: false,
            Command: new ChatCommand(
                Type: ChatCommandType.ProcessPointCloud,
                ElementScope: elementScope.ToArray(),
                ExcludeElements: excludeElements.ToArray(),
                ReviewScope: Array.Empty<string>(),
                SummaryRequired: lowerMessage.Contains("summarize"),
                UseAiPlanning: true,
                AllowDeterministicFallback: true,
                AllowLocalPlacementForDemo: true,
                Notes: userMessage),
            ConfirmationAction: null));
});

app.MapPost("/api/chat/message/stream", async (
    [FromBody] ChatRequest request,
    HttpContext http,
    CancellationToken cancellationToken) =>
{
    // Proxy to sidecar streaming endpoint
    using var client = new HttpClient();
    client.Timeout = TimeSpan.FromMinutes(5);
    
    try
    {
        var sidecarRequest = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:8765/ai/chat/stream");
        sidecarRequest.Content = new StringContent(JsonSerializer.Serialize(new
        {
            message = request.Message,
            preferred_model = request.PreferredModel ?? string.Empty
        }));
        sidecarRequest.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        
        var response = await client.SendAsync(sidecarRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        
        if (!response.IsSuccessStatusCode)
        {
            // Sidecar returned error - return error in stream format
            http.Response.StatusCode = 200;
            http.Response.Headers["Content-Type"] = "text/event-stream";
            await http.Response.WriteAsync("data: " + JsonSerializer.Serialize(new { type = "error", message = "AI sidecar error. See plugin console for details." }) + "\n\n", cancellationToken);
            return Results.Empty;
        }
        
        // Stream the response back to client
        http.Response.Headers["Content-Type"] = "text/event-stream";
        http.Response.Headers["Cache-Control"] = "no-cache";
        http.Response.Headers["X-Accel-Buffering"] = "no";
        
        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);
        string? line;
        while ((line = await reader.ReadLineAsync()) != null)
        {
            if (line.StartsWith("data: "))
            {
                await http.Response.WriteAsync(line + "\n\n", cancellationToken);
                await http.Response.Body.FlushAsync(cancellationToken);
            }
        }
    }
    catch (HttpRequestException)
    {
        // Sidecar unavailable - return error in stream format
        http.Response.StatusCode = 200;
        http.Response.Headers["Content-Type"] = "text/event-stream";
        await http.Response.WriteAsync("data: " + JsonSerializer.Serialize(new { type = "error", message = "AI sidecar unavailable. Run start-studio-services.ps1 to start it." }) + "\n\n", cancellationToken);
    }
    
    return Results.Empty;
});

app.Run();

static string ResolveJobsRoot(ApiJobOptions options)
{
    if (!string.IsNullOrWhiteSpace(options.JobsRootDirectory))
    {
        return Path.GetFullPath(options.JobsRootDirectory);
    }

    return Path.Combine(ResolveRepositoryRoot(), ".tmp");
}

static string ResolveRepositoryRoot()
{
    string current = AppContext.BaseDirectory;
    while (!string.IsNullOrWhiteSpace(current))
    {
        if (File.Exists(Path.Combine(current, "PointCloudPipeline.slnx")))
        {
            return current;
        }

        string? parent = Directory.GetParent(current)?.FullName;
        if (string.IsNullOrWhiteSpace(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
        {
            break;
        }

        current = parent;
    }

    return Directory.GetCurrentDirectory();
}

static string SafePathPart(string? value, string fallback)
{
    string candidate = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    foreach (char invalid in Path.GetInvalidFileNameChars())
    {
        candidate = candidate.Replace(invalid, '_');
    }

    candidate = candidate.Replace("..", "_", StringComparison.Ordinal);
    return string.IsNullOrWhiteSpace(candidate) ? fallback : candidate;
}

static string ContentTypeForArtifactPath(string artifactPath)
{
    return Path.GetExtension(artifactPath).ToLowerInvariant() switch
    {
        ".json" => "application/json",
        ".csv" => "text/csv",
        ".xyz" => "text/plain",
        ".txt" => "text/plain",
        ".e57" => "application/octet-stream",
        ".ifc" => "application/x-step",
        _ => "application/octet-stream"
    };
}

static bool TryGetArtifactSuffix(string kind, out string? suffix)
{
    suffix = kind switch
    {
        "filtered_xyz" => "filtered.xyz",
        "normals_xyz" => "normals.xyz",
        "segmented_xyz" => "segmented.xyz",
        "segment_features_csv" => "segment_features.csv",
        "segment_classifications.csv" => "segment_classifications.csv",
        "semantic_candidates.xyz" => "semantic_labels.xyz",
        "model_semantic_labels.xyz" => "model_semantic_labels.xyz",
        "preflight_json" => "preflight.json",
        "bim_handoff.json" => "bim_handoff.json",
        "ai_revit_review.json" => "ai_revit_review.json",
        "ai_revit_action_plan.json" => "ai_revit_action_plan.json",
        "ai_revit_review_reviewed.json" => "ai_revit_review_reviewed.json",
        "ai_revit_action_plan_reviewed.json" => "ai_revit_action_plan_reviewed.json",
        "normalized_room_shell_plan_reviewed.json" => "normalized_room_shell_plan_reviewed.json",
        "revit_execution_preview.json" => "revit_execution_preview.json",
        "revit_execution_preview_reviewed.json" => "revit_execution_preview_reviewed.json",
        "revit_execution_result.json" => "revit_execution_result.json",
        "building.ifc" => "building.ifc",
        _ => null
    };

    return suffix is not null;
}
