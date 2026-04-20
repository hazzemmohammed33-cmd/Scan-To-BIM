using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PointCloudPipeline.Api.Auth;
using PointCloudPipeline.Api.Jobs;

var builder = WebApplication.CreateBuilder(args);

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
        string partitionKey = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
    });
});

builder.Services.Configure<ApiJobOptions>(builder.Configuration.GetSection(ApiJobOptions.SectionName));
builder.Services.AddSingleton<IJobRepository, InMemoryJobRepository>();
builder.Services.AddSingleton<IJobQueue, InMemoryJobQueue>();
builder.Services.AddHostedService<PipelineJobProcessor>();

var app = builder.Build();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
app.MapGet("/health/ready", () => Results.Ok(new { status = "ready" }));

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

    string jobsRoot = string.IsNullOrWhiteSpace(options.Value.JobsRootDirectory)
        ? Path.Combine(Path.GetTempPath(), "pointcloudpipeline-jobs")
        : Path.GetFullPath(options.Value.JobsRootDirectory);

    string jobId = Guid.NewGuid().ToString("N");
    string workDirectory = Path.Combine(jobsRoot, jobId);

    var config = request.ToPipelineConfig(normalizedInput, workDirectory);

    var job = JobRecord.CreateQueued(
        id: jobId,
        createdBy: subject,
        inputFilePath: normalizedInput,
        outputDirectory: workDirectory,
        pipelineConfig: config);

    await repository.CreateAsync(job, cancellationToken);
    await queue.EnqueueAsync(jobId, cancellationToken);

    return Results.Accepted($"/v1/jobs/{jobId}", new
    {
        id = jobId,
        status = job.Status.ToString().ToLowerInvariant(),
        outputDirectory = workDirectory
    });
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

app.Run();
