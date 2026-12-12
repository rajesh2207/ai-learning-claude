using System.Text.Json;
using System.Text.Json.Serialization;
using Anthropic;
using Anthropic.Models.Messages;

AnthropicClient client = new();

var today = DateOnly.FromDateTime(DateTime.Today);

const string schemaJson = """
{
  "type": "object",
  "properties": {
    "category":            { "type": "string", "enum": ["AVAILABILITY", "PAYMENT_ISSUE", "PET_POLICY", "CANCELLATION", "OTHER"] },
    "guest_name":          { "type": ["string", "null"] },
    "booking_ref":         { "type": ["string", "null"], "description": "Normalised to PV-1234 format" },
    "arrival_date":        { "type": ["string", "null"], "format": "date" },
    "nights":              { "type": ["integer", "null"] },
    "dogs":                { "type": "integer" },
    "needs_electric":      { "type": "boolean" },
    "urgency":             { "type": "string", "enum": ["LOW", "NORMAL", "HIGH"] },
    "needs_clarification": { "type": ["string", "null"], "description": "What is ambiguous and must be asked back to the guest, or null" },
    "summary":             { "type": "string", "description": "One sentence for the support agent" }
  },
  "required": ["category", "guest_name", "booking_ref", "arrival_date", "nights", "dogs", "needs_electric", "urgency", "needs_clarification", "summary"],
  "additionalProperties": false
}
""";

var schema = JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(schemaJson);

var json = new JsonSerializerOptions
{
   PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
   Converters = {new JsonStringEnumConverter()},   
};

string[] emails =
[
    "Hi, I'm Priya Shah. Can we bring our two dogs and a cat? Booking ref PV-2231. We arrive 14 Aug for 3 nights.",
    "I was charged twice for booking PV-1180, please sort this out ASAP!! - Tom",
    "Do you have electric hook-up pitches free on the first weekend of August? 2 adults, 1 dog.",
    "Need to cancel our stay (ref pv 3310) arriving 2 January 2027, 5 nights. Family emergency. Anna",
];

foreach (var email in emails)
{
    var r = await client.Messages.Create(new MessageCreateParams
    {
        Model = "claude-haiku-5-5",
        MaxTokens = 1000,
        OutputConfig = new OutputConfig
        {
            Effort = Effort.Low,
            Format = new JsonOutputFormat { Schema = schema },
        },
        System = $"You extract structured data from campsite booking emails. Today is {today:yyyy-MM-dd}. " +
                 "Use null for anything not stated. Never guess. If a date or request is ambiguous, explain it in needs_clarification.",
        Messages = [new UserMessageParam {Content = $"<email>{email}</email>"}]
    });

    if (r.StopReason != "end_turn")
    {
        Console.WriteLine($"Skipped: stop reason {r.StopReason}"); 
        continue;   
    }

    string raw = string.Concat(r.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));

    var e = JsonSerializer.Deserialize<BookingEnquiry>(raw,json);

    Console.WriteLine($"\n{email}");
    Console.WriteLine($"  -> {e}");

    // Business rules live in C#, not in the prompt
    if (e.Dogs > 2) Console.WriteLine("  !! RULE: exceeds 2-dog limit");
    if (e.NeedsClarification is not null) Console.WriteLine($"  ?? ASK GUEST: {e.NeedsClarification}");
    if (e.Category == Category.CANCELLATION && e.ArrivalDate is { } arrival)
    {
        int days = arrival.DayNumber - today.DayNumber;
        string band = days > 28 ? "full refund less £10" : days >= 14 ? "50% refund" : "no refund unless re-let";
        Console.WriteLine($"  $$ REFUND BAND: {days} days before arrival -> {band}");
    }
} 

enum Category { AVAILABILITY, PAYMENT_ISSUE, PET_POLICY, CANCELLATION, OTHER };
enum Urgency { LOW, NORMAL, HIGH }
record BookingEnquiry(Category Category, string? GuestName, string? BookingRef, DateOnly? ArrivalDate, int? Nights, 
int? Dogs, bool NeedsElectric, Urgency Urgency, string? NeedsClarification, string Summary);


