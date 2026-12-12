using System.Diagnostics;
using Anthropic;
using Anthropic.Models.Messages;

AnthropicClient client = new();

var prices = new Dictionary<string, (decimal In, decimal Out)>
{
    ["claude-haiku-5-5"]  = (0.10m, 0.50m),
    ["claude-sonnet-5-5"] = (2m, 10m),
    ["claude-opus-5-5"]   = (4m, 20m),
};
Effort[] efforts = [Effort.Low, Effort.Medium, Effort.High];

// const string puzzle = """
//     What does this C# program print? Put only the number on the first line, then one sentence of explanation.

//     int i = 0;
//     var items = Enumerable.Range(0, 3).Select(_ => i++);
//     Console.WriteLine(items.Sum() + items.Sum() + i);
//     """;

const string puzzle = """
    What is 15 + 27?
    """;

Console.WriteLine($"{"Model",-19}{"Effort",-8}{"Secs",6}{"In",6}{"Out",7}{"Cost $",10}  Answer");
decimal total = 0;

foreach (var (model, price) in prices)
foreach (var effort in efforts)
{
    var sw = Stopwatch.StartNew();
    var r = await client.Messages.Create(new MessageCreateParams
    {
        Model = model,
        MaxTokens = 4000,
        Thinking = new ThinkingConfigAdaptive(),
        OutputConfig = new OutputConfig { Effort = effort },
        Messages = [new UserMessageParam { Content = puzzle }],
    });
    sw.Stop();

    string text = string.Concat(r.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
    decimal cost = r.Usage.InputTokens * price.In / 1_000_000 + r.Usage.OutputTokens * price.Out / 1_000_000;
    total += cost;
    Console.WriteLine($"{model,-19}{effort,-8}{sw.Elapsed.TotalSeconds,6:F1}{r.Usage.InputTokens,6}{r.Usage.OutputTokens,7}{cost,10:F5}  {text.Split('\n')[0]}");
}
Console.WriteLine($"\nTotal: ${total:F4}");