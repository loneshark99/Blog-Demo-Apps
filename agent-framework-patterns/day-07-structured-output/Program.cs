using System.ComponentModel;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat; // AsAIAgent() extension for the OpenAI SDK ChatClient lives here

// Day 7: Structured Output
// Blog post: https://loneshark99.github.io/ai/system-design/2027/01/01/Microsoft-Agent-Framework-Patterns-Day-7-Structured-Output.html
//
// Free text is for humans. The moment another system consumes the agent's
// answer — a router, a database, a workflow step — parsing prose with regex
// is a bug waiting for a Tuesday. Structured output makes the answer a
// contract: a JSON schema the model must fill, deserialized into a typed
// object your code can branch on.
//
// Three ways, in order of preference:
//   1. RunAsync<T>            — type known at compile time; schema is
//                               generated from T, result comes back typed
//                               in AgentResponse<T>.Result. Supports
//                               primitives, arrays, complex types.
//   2. AgentRunOptions.ResponseFormat = ChatResponseFormat.ForJsonSchema<T>()
//                             — schema chosen per call; you deserialize
//                               response.Text yourself. Objects only: no
//                               primitives/arrays, wrap them.
//   3. ChatResponseFormat.ForJsonSchema(JsonElement.Parse(schema), name, desc)
//                             — raw JSON schema from config/declarative
//                               definitions; result stays JsonElement.
//
// The schema constrains SHAPE, not truth. A well-formed TicketTriage can
// still be wrong (severity "low" on an outage). Validate semantics in code
// after deserialization — that is the part the framework cannot do for you.

string apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
    ?? throw new InvalidOperationException("Set OPENAI_API_KEY first.");
string model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";
string? baseUrl = Environment.GetEnvironmentVariable("OPENAI_BASE_URL");

OpenAIClient client = baseUrl is null
    ? new OpenAIClient(apiKey)
    : new OpenAIClient(apiKey, new OpenAIClientOptions { Endpoint = new Uri(baseUrl) });

ChatClient chatClient = client.GetChatClient(model);

AIAgent triageAgent = chatClient.AsAIAgent(
    name: "TicketTriage",
    instructions:
        "You triage support tickets. Extract only what the ticket states; " +
        "never invent an order id, amount, or deadline. If a field is not " +
        "stated, leave it null.");

// ---------- 1. Typed: RunAsync<T> ----------
string ticket =
    "Hi, order ORD-1042 was charged twice, $59.99 each time. " +
    "I need the duplicate refunded before Friday, this is urgent.";

AgentResponse<TicketTriage> typed = await triageAgent.RunAsync<TicketTriage>(ticket);
TicketTriage result = typed.Result;

Console.WriteLine("== RunAsync<TicketTriage> ==");
Console.WriteLine($"Category : {result.Category}");
Console.WriteLine($"Severity : {result.Severity}");
Console.WriteLine($"OrderId  : {result.OrderId ?? "(none stated)"}");
Console.WriteLine($"Summary  : {result.Summary}");

// Semantic validation the schema cannot express. Shape-valid is not
// business-valid: route on rules, not on the model's say-so alone.
if (result.Category == "billing" && result.OrderId is null)
    Console.WriteLine("ROUTE: billing without an order id -> ask customer, do not guess.");
else if (result.Severity is "high" or "critical")
    Console.WriteLine("ROUTE: high severity -> human queue (Day 6 approval before any refund).");
else
    Console.WriteLine("ROUTE: standard queue.");

// ---------- 2. Per-call schema: ResponseFormat ----------
AgentRunOptions runOptions = new()
{
    ResponseFormat = ChatResponseFormat.ForJsonSchema<TicketTriage>()
};

AgentResponse raw = await triageAgent.RunAsync(ticket, options: runOptions);
TicketTriage parsed = JsonSerializer.Deserialize<TicketTriage>(raw.Text, JsonSerializerOptions.Web)!;

Console.WriteLine();
Console.WriteLine("== ResponseFormat + manual deserialize ==");
Console.WriteLine($"Raw JSON : {raw.Text}");
Console.WriteLine($"Parsed   : {parsed.Category}/{parsed.Severity} order={parsed.OrderId}");

// ---------- 3. Raw JSON schema from config ----------
string jsonSchema = """
{
    "type": "object",
    "properties": {
        "category": { "type": "string" },
        "severity": { "type": "string" },
        "orderId":  { "type": ["string", "null"] },
        "summary":  { "type": "string" }
    },
    "required": ["category", "severity", "summary"]
}
""";

AgentRunOptions schemaOptions = new()
{
    ResponseFormat = ChatResponseFormat.ForJsonSchema(
        JsonElement.Parse(jsonSchema), "TicketTriage", "Support ticket triage")
};

AgentResponse schemaResponse = await triageAgent.RunAsync(ticket, options: schemaOptions);
JsonElement element = JsonSerializer.Deserialize<JsonElement>(schemaResponse.Text);

Console.WriteLine();
Console.WriteLine("== Raw JSON schema -> JsonElement ==");
Console.WriteLine($"category={element.GetProperty("category").GetString()} " +
                  $"severity={element.GetProperty("severity").GetString()}");

// Streaming note: with RunStreamingAsync you cannot deserialize partial
// JSON. Assemble first, then parse:
//   AgentResponse full = await agent.RunStreamingAsync(ticket).ToAgentResponseAsync();
//   TicketTriage t = JsonSerializer.Deserialize<TicketTriage>(full.Text, JsonSerializerOptions.Web)!;

// The contract. [Description] text is written FOR THE MODEL — it lands in
// the generated schema, exactly like tool parameter descriptions (Day 3).
// Nullable fields are how "not stated" is expressed; a non-nullable string
// invites the model to invent a value to fill it.
public class TicketTriage
{
    [Description("One of: billing, technical, account, shipping, other.")]
    public string Category { get; set; } = "";

    [Description("One of: low, medium, high, critical. Critical only for outages or data loss.")]
    public string Severity { get; set; } = "";

    [Description("Order id exactly as stated in the ticket, e.g. 'ORD-1042'. Null if not stated.")]
    public string? OrderId { get; set; }

    [Description("One-sentence summary of what the customer needs.")]
    public string Summary { get; set; } = "";
}
