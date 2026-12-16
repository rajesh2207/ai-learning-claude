## Day 01 - Token and First API Call (10th Dec 2026)
- Tokens : Claude reads texts in tokens; my C# file was 1311 chars = 576 tokens (~2.3 chars/token, code is "expensive")
- Input vs output: input 612 tokens, output 423 tokens; output costs 5x more, so short answers save money
- Cost: one run on Haiku 5.5 = $0.00024 (~ 0.02 INR).
- Stop reason "end_turn" = finished normally; "max_tokens" = answer was cut off
- Problem I solved: API key failed because I copied the key ID instead of the secret.

## Day 02 - Models, thinking and efforts (11th Dec 2026)
- All 9 model/effort combos answered the LINQ puzzle correctly(21); Haiku low was cheapest at $0.00016, Opus medium 45x more.
- Hidden thinking is billed: Haiku high used 451 output tokens for a ~30 - token answer.
- Easy quesion (15+27): every model used 12 tokens, no thinking ; efforts only matters on hard problems.
- Sonnet low/medium ignored my format rule; correct is not reliable, fix with structured outputs (day 05).
- Rule of thumb: start with Haiku, move up to Sonnet/Opus or higher only when tests show failure.

## Day 03 - Where LLMs Fail (11th Dec 2026)*
- Built a trap runner with campsite traps: leap-year nights, pricing rules , fake IATA NDC. "CampsiteAvailabilityRQ"
- Haiku and Sonnet got all 3 right and both refused to invent the NDC message (no hallucination).
- Sonnet's "FAIL" was my grader's fault: answer was 5 but it showed working first; bad check , not bad model.
- Lesson: graders need clear output formats (structured outputs, day 05) or they give false fails.
- Design rule : Claude explains , my code calculates (Dates, prices, timezones with DateOnly/Timezone Info).
 
## Day 04 - Prompt Fundamentals (12th Dec 2026)
- Same model (Haiku), better prompt: review reply went from 117 words, unsigned, hinting at compensation to !75 words, on-brand, with the boiler fix.
- Without XML tags, Claude thought my email data was MY message("I can't see an email", fave me card-dispute advice).
- With categories + example + "only the category name: : PET_POLICY / PAYMENT_ISSUE / AVAILABILITY, ready for DB column.
- Quote-then-answer on the policy found a real ambiguity: 50% of £60 paid or of £300 total? Plus unclear admin fee.
- Lesson: Claude can only state facts I give itl and a good prompt can audit business documents, not just answer.

## Day 05 - Structured outputs (12th Dec 2026)*
- JSON Schema + OutputConfig.Format: 4/4 emails parsed straight into a C# records; zero parsing bugs (Day 2/3 grader issue solved)
- Normalized "pv 3310" to PV-3310, Tom's angry email got HIGH urgency, year 2027 inferred and flagged.
- Non-nullable fields force fake defaults: dogs=0, needs_electric = false when the email never said; make them nullable.
- Missing schema fields (Cat) got dumped into free text; the schema IS my data model, design it like a DB table.
- Cluade extracts, C# decides: refund band computed in code (21 days -> 50%), dog limit checked in code.

## Day 06 - Prompting for code + claude-cli (12th Dec 2026)*
- Build claude-cli: prompt templates as .md files with {{placeholders}}, --model/--effors/--out flags, cost per run.
- Sonnet at default (high) effort spent all 8,000 tokens thinking and wrote nothing ($0.08 lost); set effort yourself for big generation.
- "Assumptions first" exposed 6 spec gaps (whitespace names, submit action, date/time zone); answer them in the spec and regenerate.
- Haiku code review of Day5: 6 good findings, 1 wrong (said its own model id may not exist), 1 half right (SDK already retries).
- Generated code (mine too) isn't done intil it compiles: fixed a tuple-name bug and an --out file bug.

## Day 07 - Claude in ASP.NET Core: DI, config, secrets (16th Dec 2026)
- Minimal API POST /enquiries/classify: singletone AnthropocClient,  IEnquiryClassifier interface, options pattern, structured output.
- Result: PAYMENT_ISSUE / HIGH, 384 in / 31 out tokens, ~$0.00005 per email (~$0.50 per 10k); schema adds fixed input overhead.
- Key in user-secrets (never appsettings.json); ValidateOnStart failed fast at startup when the key was removed.
- Empty email -> 400 before any Claude call: validate input first to protect cost and abuse.
- Does it need AI? keyword rules for clear-cut cases, Claude for messy/multilingual/sarcastic emails; hybrid wins.

## Day 08 - Streaming with SSE (16th Dec 2026)
- Added POST '/chat/stream' (Server sent events) + a test page; text appears token by token.
- Haiku: first token in 0.7-1.5 s, full answer in 3.4-3.9s, so users wait ~65% less before seeing something.
- Some 107-token question gave 509-559 output tokens across runs; non-determinism again.
- "Under 200 words" still produced !400-550 out tokens: word limits are soft, and hidden thinking counts as output.
- Cancellation token stops the stream when the user leaves, so no tokens are billed for unread text.




