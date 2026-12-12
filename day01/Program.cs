using Anthropic;
using Anthropic.Models.Messages;

AnthropicClient client = new();          // reads ANTHROPIC_API_KEY
const string model = "claude-haiku-5-5"; // cheapest model: $0.10 / $0.50 per 1M tokens

string path = args.Length > 0 ? args[0] : "Program.cs";
string code = await File.ReadAllTextAsync(path);

// 1. Count tokens before sending (this call is free)
var count = await client.Messages.CountTokens(new MessageCountTokensParams
{
    Model = model,
    Messages = [new UserMessageParam { Content = code }],
});
Console.WriteLine($"{path}: {code.Length} chars = {count.InputTokens} tokens");

// 2. First real call
var response = await client.Messages.Create(new MessageCreateParams
{
    Model = model,
    MaxTokens = 50,
    System = "You are a senior .NET reviewer. Be concise.",
    Messages = [new UserMessageParam { Content = $"Explain this C# code in 3 bullet points:\n\n{code}" }],
});

foreach (var text in response.Content.Select(b => b.Value).OfType<TextBlock>())
    Console.WriteLine(text.Text);

// 3. What did it cost?
var u = response.Usage;
decimal cost = u.InputTokens * 0.10m / 1_000_000 + u.OutputTokens * 0.50m / 1_000_000;
Console.WriteLine($"\nStop: {response.StopReason} | in: {u.InputTokens} | out: {u.OutputTokens} | cost: ${cost:F5}");