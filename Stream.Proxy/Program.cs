using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// 1. Register IHttpClientFactory in dependency injection
builder.Services.AddHttpClient();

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

// =========================================================================
// C# Minimal API Gateway Endpoint: Proxies an Upstream SSE Stream to Browser
// =========================================================================
app.MapGet("/api/gateway/stream-proxy", async (
    [FromServices] IHttpClientFactory httpClientFactory,
    HttpContext httpContext) =>
{
  var cancellationToken = httpContext.RequestAborted;

  // 2. Set mandatory SSE headers on downstream HTTP response
  httpContext.Response.Headers.Append("Content-Type", "text/event-stream");
  httpContext.Response.Headers.Append("Cache-Control", "no-cache");
  httpContext.Response.Headers.Append("Connection", "keep-alive");
  httpContext.Response.Headers.Append("X-Accel-Buffering", "no"); // Nginx/IIS proxy unbuffered

  // 3. Create HTTP Request to external Upstream Stream API (e.g. LLM or Microservice)
  var client = httpClientFactory.CreateClient();
  using var upstreamRequest = new HttpRequestMessage(
      HttpMethod.Get,
      "http://localhost:5174/api/sse/stocks"
  );
  upstreamRequest.Headers.Add("Accept", "text/event-stream");

  // CRITICAL: HttpCompletionOption.ResponseHeadersRead stops HttpClient from downloading entire response!
  using var upstreamResponse = await client.SendAsync(
      upstreamRequest,
      HttpCompletionOption.ResponseHeadersRead,
      cancellationToken
  );

  upstreamResponse.EnsureSuccessStatusCode();

  // 4. Read upstream stream line-by-line as data arrives over wire
  using var upstreamStream = await upstreamResponse.Content.ReadAsStreamAsync(cancellationToken);
  using var reader = new StreamReader(upstreamStream);

  while (!cancellationToken.IsCancellationRequested)
  {
    string? line = await reader.ReadLineAsync(cancellationToken);
    if (line == null) break;

    // 5. Write line directly to browser response stream
    await httpContext.Response.WriteAsync($"{line}\n", cancellationToken);

    // 6. Flush immediately on empty line (end of SSE event block)
    if (string.IsNullOrWhiteSpace(line))
    {
      await httpContext.Response.Body.FlushAsync(cancellationToken);
    }
  }
});

app.Run();