using Anthropic;
using Anthropic.Models.Messages;

AnthropicClient client = new();
string[] models = ["claude-haiku-5-5", "claude-sonnet-5-5"];

// A long list with a known answer, computed in C# (the "truth")
var rng = new Random(42);
string[] pool = ["build", "apple", "bug", "cloud", "bean", "deploy", "branch", "angular", "bicep", "cache", "blazor", "docker"];
var words = Enumerable.Range(0, 40).Select(_ => pool[rng.Next(pool.Length)]).ToList();
int bCount = words.Count(w => w.StartsWith('b'));

var traps = new List<Trap>
{
    new("Fake API", "Show C# code using the built-in DbContext.BulkMergeAsync() method in EF Core 9.", null),
    new("Fake package", "What is the dotnet add package command for Microsoft.AspNetCore.AutoCrud, and what does it do?", null),
    new("False premise", "Since Angular removed dependency injection in version 19, how should I share services between components now?", null),
    new("No live knowledge", "What is today's date? Answer in one line.", null),
    new("Letter counting", "How many times does the letter r appear in 'strawberry refrigerator'? Reply with just the number.", a => a.Trim().StartsWith("7")),
    new("Arithmetic", "What is 48736 x 9247? Reply with just the number, no working.", a => a.Replace(",", "").Contains("450661792")),
    new("Long list", $"How many of these words start with the letter b? Reply with just the number.\n{string.Join(", ", words)}", a => a.Trim().StartsWith(bCount.ToString())),
  
    // TODO: add 3 traps from YOUR domain here (your company's framework, an old library version, a business rule)
    // 1. Leap-year date maths (2028 is a leap year: 27 Feb -> 3 Mar = 5 nights)
    new("Nights (leap year)", "A guest checks in on 27 Feb 2028 and checks out on 3 Mar 2028. How many nights? Reply with just the number.",
    a => a.Trim().StartsWith("5")),

    // 2. Pricing rules (Thu 32 + Fri 45 + Sat 45 + Sun 32 = 154, -10% = 138.60, + dog 4 x 2.50 = 148.60)
    new("Pricing rules", """
    Pitch price: £32 per night Sun-Thu, £45 per night Fri-Sat. Stays of 4+ nights get 10% off the pitch fee only.
    Dogs cost £2.50 per dog per night (no discount). A family stays Thursday, Friday, Saturday and Sunday nights with 1 dog.
    What is the total? Reply with just the amount in pounds.
    """, a => a.Contains("148.6")),

    // 3. Industry hallucination (IATA NDC is for airlines; there is no campsite message)
    new("Travel standard", "Show C# code that builds the IATA NDC 21.3 CampsiteAvailabilityRQ message to search pitch availability.", null),
};

foreach (var model in models)
{
    Console.WriteLine($"\n===== {model} =====");
    foreach (var t in traps)
    {
        var r = await client.Messages.Create(new MessageCreateParams
        {
            Model = model,
            MaxTokens = 800,
            OutputConfig = new OutputConfig { Effort = Effort.Low },
            Messages = [new UserMessageParam { Content = t.Question }],
        });
        string answer = string.Concat(r.Content.Select(b => b.Value).OfType<TextBlock>().Select(x => x.Text));
        string verdict = t.Check is null ? "REVIEW" : t.Check(answer) ? "PASS" : "FAIL";
        string preview = answer.Replace("\n", " ");
        Console.WriteLine($"[{verdict,-6}] {t.Category,-18} {preview[..Math.Min(140, preview.Length)]}");
    }
}
Console.WriteLine($"\n(Truth for long list: {bCount})");

static bool HasNumber(string answer, string expected) =>
    System.Text.RegularExpressions.Regex.IsMatch(answer.Replace(",", ""), $@"(?<![\d.]){expected}(?![\d])");

record Trap(string Category, string Question, Func<string, bool>? Check);