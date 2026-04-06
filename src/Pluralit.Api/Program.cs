using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Pluralit.Api.Data;
using Pluralit.Api.Endpoints;
using Pluralit.Api.Infrastructure;
using Pluralit.Api.Services;
using Pluralit.Api.Workers;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Serilog
builder.Host.UseSerilog((context, config) =>
{
    config
        .ReadFrom.Configuration(context.Configuration)
        .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
        .WriteTo.File("logs/pluralit-.log", rollingInterval: RollingInterval.Day)
        .Enrich.FromLogContext();
});

// EF Core + SQLite
var defaultDb = Path.Combine(AppContext.BaseDirectory, $"pluralit_{Environment.ProcessId}.db");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")
        ?? $"Data Source={defaultDb}"));

// Repository
builder.Services.AddScoped<IProcessRepository, ProcessRepository>();

// Channel for producer-consumer
var channel = Channel.CreateUnbounded<ProcessWorkItem>(new UnboundedChannelOptions
{
    SingleReader = false
});
builder.Services.AddSingleton(channel.Reader);
builder.Services.AddSingleton(channel.Writer);

// Concurrency state
builder.Services.AddSingleton<ProcessConcurrencyState>();

// Services
builder.Services.AddScoped<IDocumentAnalyzer, DocumentAnalyzer>();
builder.Services.AddScoped<IProcessManager, ProcessManager>();

// Background worker
builder.Services.AddHostedService<DocumentProcessingWorker>();

// Exception handler
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "Pluralit - Document Processing API",
        Version = "v1",
        Description = "REST API for asynchronous document processing and analysis"
    });
});

var app = builder.Build();

// Ensure DB is created with retry for concurrent test scenarios
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    for (var attempt = 0; attempt < 5; attempt++)
    {
        try
        {
            await db.Database.EnsureCreatedAsync();
            break;
        }
        catch (Microsoft.Data.Sqlite.SqliteException) when (attempt < 4)
        {
            await Task.Delay(100 * (attempt + 1));
        }
    }
}

app.UseExceptionHandler();
app.UseSerilogRequestLogging();

app.UseSwagger();
app.UseSwaggerUI();

app.MapProcessEndpoints();

app.Run();

// Required for WebApplicationFactory in integration tests
public partial class Program { }
