using Anthropic;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Options;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOptions<ClaudeOptions>()
    .Bind(builder.Configuration.GetSection("Claude"))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton(sp => 
    new AnthropicClient {ApiKey = sp.GetRequiredService<IOptions<ClaudeOptions>>().Value.ApiKey}
);

builder.Services.AddScoped<IEnquiryClassifier, ClaudeEnquiryClassifier>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health",()=> Results.Ok("Ok"));

app.MapPost("/enquiries/classify",async (ClassifyRequest req,IEnquiryClassifier classifier,CancellationToken ct) =>
{
    if(string.IsNullOrWhiteSpace(req.Email) || req.Email.Length > 5000)
    {
        return Results.BadRequest("Email text is reqiured (max 5000 characters).");
    }

    return Results.Ok(await classifier.ClassifyAsync(req.Email, ct));
});

app.MapPost("/chat/stream", async (ChatRequest req, AnthropicClient client, IOptions<ClaudeOptions> options,
                                   HttpContext http, ILogger<Program> logger, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.Message) || req.Message.Length > 2000)
    {
        http.Response.StatusCode = 400;
        return;
    }

    http.Response.ContentType = "text/event-stream";
    http.Response.Headers.CacheControl = "no-cache";

    async Task Send(string evt, object data)
    {
        await http.Response.WriteAsync($"event: {evt}\ndata: {JsonSerializer.Serialize(data)}\n\n", ct);
        await http.Response.Body.FlushAsync(ct);
    }

    var sw = Stopwatch.StartNew();
    long inTok = 0, outTok = 0, firstTokenMs = 0;
    string stop = "";

    try
    {
        var p = new MessageCreateParams
        {
            Model = options.Value.Model,
            MaxTokens = 2000,
            OutputConfig = new OutputConfig { Effort = Effort.Low },
            System = "You are the friendly assistant for Pinewood Valley Campsite in the Lake District. Answer in under 200 words.",
            Messages = [new UserMessageParam { Content = req.Message }],
        };

        await foreach (var ev in client.Messages.CreateStreaming(p, ct))
        {
            if (ev.TryPickStart(out var start))
                inTok = start.Message.Usage.InputTokens;
            else if (ev.TryPickContentBlockDelta(out var d) && d.Delta.TryPickText(out var t))
            {
                if (firstTokenMs == 0) firstTokenMs = sw.ElapsedMilliseconds;
                await Send("text", new { text = t.Text });
            }
            else if (ev.TryPickDelta(out var md))
            {
                outTok = md.Usage.OutputTokens;
                stop = $"{md.Delta.StopReason}";
            }
        }

        await Send("done", new { firstTokenMs, totalMs = sw.ElapsedMilliseconds, inputTokens = inTok, outputTokens = outTok, stopReason = stop });
        logger.LogInformation("Chat streamed: TTFT {Ttft} ms, total {Total} ms, {In}/{Out} tokens", firstTokenMs, sw.ElapsedMilliseconds, inTok, outTok);
    }
    catch (OperationCanceledException)
    {
        logger.LogWarning("Client disconnected after {Ms} ms; stream cancelled (no more tokens billed)", sw.ElapsedMilliseconds);
    }
});

app.Run();

// ---------- Types ----------
public sealed class ClaudeOptions
{
    [Required] public string ApiKey { get; set; } = "";
    [Required] public string Model { get; set; } = "";
    [Range(100, 16000)] public int MaxTokens { get; set; } = 500;
}
public record ClassifyRequest(string Email);
public record ClassifyResult(string Category, string Urgency, string Model, long InputTokens, long OutputTokens, long Ms);
record Triage(string Category, string Urgency);

record ChatRequest(string Message);

public interface IEnquiryClassifier
{
    Task<ClassifyResult> ClassifyAsync(string email, CancellationToken ct);
}

public sealed class ClaudeEnquiryClassifier(
    AnthropicClient client, IOptions<ClaudeOptions> options, ILogger<ClaudeEnquiryClassifier> logger) : IEnquiryClassifier
{
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static readonly Dictionary<string, JsonElement> Schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>("""
    {
      "type": "object",
      "properties": {
        "category": { "type": "string", "enum": ["AVAILABILITY", "PAYMENT_ISSUE", "PET_POLICY", "CANCELLATION", "OTHER"] },
        "urgency":  { "type": "string", "enum": ["LOW", "NORMAL", "HIGH"] }
      },
      "required": ["category", "urgency"],
      "additionalProperties": false
    }
    """)!;

    public async Task<ClassifyResult> ClassifyAsync(string email, CancellationToken ct)
    {
        var o = options.Value;
        var sw = Stopwatch.StartNew();

        var r = await client.Messages.Create(new MessageCreateParams
        {
            Model = o.Model,
            MaxTokens = o.MaxTokens,
            OutputConfig = new OutputConfig { Effort = Effort.Low, Format = new JsonOutputFormat { Schema = Schema } },
            System = "You triage customer emails for Pinewood Valley Campsite. Classify the category and urgency.",
            Messages = [new UserMessageParam { Content = $"<email>{email}</email>" }],
        }, ct);
        sw.Stop();

        if (r.StopReason != "end_turn")
            throw new InvalidOperationException($"Claude stopped early: {r.StopReason}");

        string raw = string.Concat(r.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        var t = JsonSerializer.Deserialize<Triage>(raw, Json)!;

        logger.LogInformation("Classified {Category}/{Urgency} in {Ms} ms ({In} in, {Out} out tokens)",
            t.Category, t.Urgency, sw.ElapsedMilliseconds, r.Usage.InputTokens, r.Usage.OutputTokens);

        return new ClassifyResult(t.Category, t.Urgency, o.Model, r.Usage.InputTokens, r.Usage.OutputTokens, sw.ElapsedMilliseconds);
    }
}