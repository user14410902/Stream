using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http.HttpResults;

var builder = WebApplication.CreateBuilder(args);

// Add CORS if your frontend client lives on a different origin/port
builder.Services.AddCors(options =>
{
  options.AddDefaultPolicy(policy =>
      policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

builder.Logging.AddSimpleConsole(options =>
{
  options.IncludeScopes = true;
  options.SingleLine = true; // Keeps each log entry on a single line
  options.TimestampFormat = "[yyyy-MM-dd HH:mm:ss.fff] "; // e.g., [2026-07-28 11:45:00.123]
});

var app = builder.Build();
app.UseCors();

// C# Minimal API SSE Endpoint using IAsyncEnumerable
app.MapGet("/api/sse/stocks", (ILogger<Program> logger, CancellationToken cancellationToken) =>
{

  logger.LogInformation("START endpoint called");

  async IAsyncEnumerable<string> InnerFunction([EnumeratorCancellation] CancellationToken cancellationToken)
  {
    var symbols = new[] { "Stock1", "Stock2", "Stock3", "Stock4", "Stock5" };
    var random = new Random();
    int eventId = 1;

    while (!cancellationToken.IsCancellationRequested)
    {
      logger.LogInformation("returning");

      var symbol = symbols[random.Next(symbols.Length)];
      var price = Math.Round(150 + random.NextDouble() * 100, 2);

      var jsonPayload = System.Text.Json.JsonSerializer.Serialize(new
      {
        Id = eventId,
        Symbol = symbol,
        Price = price,
        Timestamp = DateTime.UtcNow.ToString("o")
      });

      // Formatted SSE Wire Output: event, id, data, double line break
      yield return $"id: {eventId}\n" +
                   $"event: stockTick\n" +
                   $"data: {jsonPayload}\n\n";

      eventId++;

      // Delay between updates (simulating real-time updates)
      await Task.Delay(1000, cancellationToken);

    }

    logger.LogInformation("CANCELED ********************"); //never called?

  }
  return InnerFunction(cancellationToken);
});

app.Run();