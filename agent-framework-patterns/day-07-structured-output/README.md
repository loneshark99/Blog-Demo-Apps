# Day 7: Structured Output

Blog post: https://loneshark99.github.io/ai/system-design/2027/01/01/Microsoft-Agent-Framework-Patterns-Day-7-Structured-Output.html

A support-ticket triage agent whose answer is a typed `TicketTriage` object,
not prose — shown three ways: `RunAsync<T>` (typed result), per-call
`AgentRunOptions.ResponseFormat = ChatResponseFormat.ForJsonSchema<T>()`
(manual deserialize), and a raw JSON schema string (result stays
`JsonElement`). Semantic validation after deserialization routes the ticket;
the schema only guarantees shape.

## Setup

```bash
dotnet new console -n Day7StructuredOutput   # if starting from scratch
dotnet add package Microsoft.Agents.AI.OpenAI --version 1.29.0
export OPENAI_API_KEY=...                    # required
export OPENAI_MODEL=gpt-4o-mini              # optional, this is the default
# export OPENAI_BASE_URL=...                 # optional, OpenAI-compatible endpoint
```

Package pinned to `Microsoft.Agents.AI.OpenAI` **1.29.0** (latest stable,
verified on NuGet 2027-01-01). Docs-checked against Microsoft Learn's
structured-outputs page; not compile-tested in the authoring environment
(no .NET SDK there) — your first `dotnet run` is the test.

## Run

```bash
dotnet run
```

Expected output (values from the model, shape fixed):

```text
== RunAsync<TicketTriage> ==
Category : billing
Severity : high
OrderId  : ORD-1042
Summary  : Customer was charged twice for order ORD-1042 and needs the duplicate refunded.
ROUTE: high severity -> human queue (Day 6 approval before any refund).

== ResponseFormat + manual deserialize ==
Raw JSON : {"category":"billing","severity":"high","orderId":"ORD-1042","summary":"..."}
Parsed   : billing/high order=ORD-1042

== Raw JSON schema -> JsonElement ==
category=billing severity=high
```

## Practice (30–45 min)

1. Remove the order id from the ticket text. `OrderId` must come back null
   and routing must ask the customer — if the model invents an id, tighten
   the `[Description]`/instructions until it doesn't.
2. Add a `string[] Tags` field. It works under `RunAsync<T>`; then try
   `ResponseFormat` with a bare `List<string>` type and see why the docs
   demand a wrapper class.
3. Add a semantic rule the schema cannot express (e.g. severity `critical`
   requires the word "outage"/"down" in the ticket) and downgrade + log
   when the model over-claims. Where does this check belong: agent,
   middleware (Day 4), or caller?
