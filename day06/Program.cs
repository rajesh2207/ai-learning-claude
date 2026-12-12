using System.Text.RegularExpressions;
using Anthropic;
using Anthropic.Models.Messages;

if (args.Length == 0)
{
    Console.WriteLine("Usage: dotnet run -- <template> [--model id] [--out file] [--name value-or-file]...");
    Console.WriteLine("Templates: " + string.Join(", ", Directory.GetFiles("prompts", "*.md").Select(Path.GetFileNameWithoutExtension)));
    return;
}

var prices = new Dictionary<string, (decimal In, decimal Out)>
{
    ["claude-haiku-5-5"] = (0.10m, 0.50m), ["claude-sonnet-5-5"] = (2m, 10m), ["claude-opus-5-5"] = (4m, 20m),
};

// Parse --key value pairs; a value that is a file path is replaced by the file's content
var vars = new Dictionary<string, string>();
for (int i = 1; i + 1 < args.Length; i += 2)
{
    string key = args[i].TrimStart('-'), val = args[i + 1];
    vars[key] = key is "out" or "model" or "effort" || !File.Exists(val) ? val : File.ReadAllText(val);
}

string model = vars.Remove("model", out var m) ? m : "claude-haiku-5-5";
vars.Remove("out", out var outFile);
Effort effort = outFile switch { "medium" => Effort.Medium, "high" => Effort.High, _ => Effort.Low };

// Template format: system prompt, a line with ---, then the user prompt
string[] parts = File.ReadAllText(Path.Combine("prompts", args[0] + ".md")).Replace("\r\n", "\n").Split("\n---\n", 2);
string Fill(string s) => Regex.Replace(s, @"\{\{(\w+)\}\}", x =>
    vars.TryGetValue(x.Groups[1].Value, out var v) ? v : throw new ArgumentException($"Missing --{x.Groups[1].Value}"));

var client = new AnthropicClient();
var r = await client.Messages.Create(new MessageCreateParams
{
    Model = model,
    MaxTokens = 16000,
    OutputConfig = new OutputConfig { Effort = effort },
    System = Fill(parts[0]),
    Messages = [new UserMessageParam { Content = Fill(parts[1]) }],
});

string text = string.Concat(r.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
Console.WriteLine(text);
if (text.Length == 0 && r.StopReason == "max_tokens")
    Console.WriteLine("All output tokens were spent thinking. Lower --effort or raise MaxTokens.");

if (outFile is not null) { File.WriteAllText(outFile, text); Console.WriteLine($"\nSaved to {outFile}"); }

var p = prices.GetValueOrDefault(model, (In: 0m, Out: 0m));
decimal cost = r.Usage.InputTokens * p.In / 1_000_000 + r.Usage.OutputTokens * p.Out / 1_000_000;
Console.WriteLine($"\n[{model}] stop: {r.StopReason} | in: {r.Usage.InputTokens} | out: {r.Usage.OutputTokens} | ${cost:F4}");
if (r.StopReason == "max_tokens") Console.WriteLine("WARNING: output was cut off");