using Anthropic;
using Anthropic.Models.Messages;

AnthropicClient client = new();

async Task<string> Ask(string system, string user)
{
    var r = await client.Messages.Create(new MessageCreateParams
    {
        Model = "claude-haiku-5-5",
        MaxTokens = 700,
        OutputConfig = new OutputConfig{Effort = Effort.Low},
        System = system,
        Messages = [new UserMessageParam {Content = user}]
    });

    return string.Concat(r.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
}

void Show(string title, string text) => Console.WriteLine($"\n===== {title} =====\n{text}");
const string Generic = "You are a helpful assistant.";

// ---------- 1. Review reply ----------
string review = "Lovely pitch and views but the showers were cold two mornings and nobody at reception seemed to care. Kids loved the lake.";

Show("1A Vague" , await Ask(Generic,$"Reply to this review: {review}"));

Show("1B Good", await Ask(
    """
    You write public replies to Google reviews for Pinewood Valley Campsite, a family-run site in the Lake District.
    Voice: warm, honest, never defensive. Replies are public, so keep them under 80 words.
    Rules: thank the guest; name their specific praise; acknowledge each complaint specifically and say what we are doing about it;
    never promise refunds or discounts; sign off as "The Pinewood team".
    Example of a good reply:
    "Thanks so much, Sarah! We're glad the kids loved the woodland trail. You're right that the bins were overflowing on Saturday; we've added a second collection at weekends. Hope to see you again soon. The Pinewood team"
    """,
    $"<review>{review}</review>\nWrite the reply. The hot water boiler was serviced last week."));

// ---------- 2. Email triage ----------
string[] emails =
[
    "Hi, can we bring our two dogs and a cat? Booking ref PV-2231.",
    "I was charged twice for booking PV-1180, please sort this out ASAP!!",
    "Do you have electric hook-up pitches free on the first weekend of August?",
];

foreach (var e in emails)
{
    Show("2A Vague", await Ask(Generic, $"What is this email about? {e}"));
    Show("2B Good", await Ask(
        """
        You triage customer emails for a campsite booking system.
        Categories: AVAILABILITY, PAYMENT_ISSUE, PET_POLICY, CANCELLATION, OTHER.
        Reply with only the category name, nothing else.
        <example><email>Is the shop open on Sundays?</email><category>OTHER</category></example>
        """,
        $"<email>{e}</email>"));
}

// ---------- 3. Grounded answer from a policy document ----------
string policy = """
    PINEWOOD VALLEY CAMPSITE - BOOKING TERMS
    1. A 20% deposit is due at booking. The balance is due 28 days before arrival.
    2. Cancellations more than 28 days before arrival: full refund less a £10 admin fee.
    3. Cancellations 14 to 28 days before arrival: 50% refund.
    4. Cancellations less than 14 days before arrival: no refund unless the pitch is re-let.
    5. If the site closes due to severe weather, all affected guests receive a full refund.
    6. Maximum 2 dogs per pitch. Check-in 13:00-20:00, check-out by 11:00. Quiet hours 22:00-07:00.
    """;
string question = "A guest booked a £300 stay and has paid only the deposit. They cancel 20 days before arrival. How much do they get back?";

Show("3 Grounded", await Ask(
    "You answer guest questions for Pinewood Valley Campsite using only the booking terms provided. If the terms are unclear or silent, say so instead of guessing.",
    $"""
    <policy>{policy}</policy>
    <question>{question}</question>
    First copy the exact sentences that apply into <quotes> tags.
    Then answer in <answer> tags in 2 to 3 sentences.
    If the terms are ambiguous, explain how in <ambiguity> tags.
    """));