using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat; // AsAIAgent() extension for the OpenAI SDK ChatClient lives here

// Day 4: Middleware Pipeline
// Blog post: https://loneshark99.github.io/ai/system-design/2026/12/20/Microsoft-Agent-Framework-Patterns-Day-4-Middleware-Pipeline.html
//
// Middleware is the onion around the agent: cross-cutting concerns that must
// run on EVERY run (logging, guardrails, redaction, quotas) or around EVERY
// tool call (per-tool policy, timing) — without polluting the agent's
// instructions or each tool's body.
//
// Three layers exist; this example uses two of them:
//   1. Agent-run middleware  — wraps one RunAsync call. Sees input messages
//      and the final AgentResponse. Can rewrite either, or short-circuit
//      and never call the model at all.
//   2. Function middleware   — wraps one tool call inside the loop. Sees
//      the function name/arguments; can block, rewrite the result, time it.
//   3. IChatClient middleware — wraps one model call (there may be several
//      per run). Registered on the chat client, not the agent; see the
//      blog post. Not used here so the ordering story stays readable.
//
// ORDER IS THE LESSON: the first Use(...) is the OUTERMOST layer. On the way
// in, layers run in registration order; on the way out, in reverse. So
// logging goes first (it must see even refused requests), the guardrail
// second (it decides what the model is allowed to see).

string apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
    ?? throw new InvalidOperationException("Set OPENAI_API_KEY first.");
string model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";
string? baseUrl = Environment.GetEnvironmentVariable("OPENAI_BASE_URL");

OpenAIClient client = baseUrl is null
    ? new OpenAIClient(apiKey)
    : new OpenAIClient(apiKey, new OpenAIClientOptions { Endpoint = new Uri(baseUrl) });

ChatClient chatClient = client.GetChatClient(model);

// A plain read tool. Notice it contains NO logging, NO policy, NO timing —
// that is middleware's job, written once, applied to every tool.
[Description("Get the delivery status for one order id, e.g. 'ORD-1042'. Returns 'not_found' if unknown. Read-only.")]
static string GetOrderStatus(
    [Description("Order id in the form 'ORD-' followed by digits.")] string orderId)
    => orderId.Equals("ORD-1042", StringComparison.OrdinalIgnoreCase)
        ? "ORD-1042: shipped, arriving Thursday."
        : $"not_found: no order {orderId}.";

AIAgent innerAgent = chatClient.AsAIAgent(
    instructions: "You are a support agent. Ground order claims in GetOrderStatus results; never invent a status.",
    name: "support-agent",
    tools: [AIFunctionFactory.Create(GetOrderStatus)]);

// ---------- Layer 1 (outermost): audit log + timing ----------
// Registered first => runs first on the way in, last on the way out.
// It therefore also records requests the guardrail refuses — which is
// exactly what an audit log is for. Put logging INSIDE the guardrail and
// refused requests would vanish from your logs.
async Task<AgentResponse> AuditMiddleware(
    IEnumerable<ChatMessage> messages,
    AgentSession? session,
    AgentRunOptions? options,
    AIAgent inner,
    CancellationToken cancellationToken)
{
    var watch = Stopwatch.StartNew();
    Console.WriteLine($"[audit ->] run started, {messages.Count()} input message(s)");

    AgentResponse response = await inner.RunAsync(messages, session, options, cancellationToken);

    Console.WriteLine($"[audit <-] run finished in {watch.ElapsedMilliseconds} ms, " +
                      $"{response.Usage?.TotalTokenCount?.ToString() ?? "?"} tokens");
    return response;
}

// ---------- Layer 2: guardrail — redact PII, refuse banned asks ----------
// Runs inside the audit layer, outside the model. Two powers here:
//   a) REWRITE the input (emails never reach the model or its logs).
//   b) SHORT-CIRCUIT: return a refusal WITHOUT calling inner.RunAsync —
//      no model call, no tokens spent. Note the refused turn is not added
//      to the session history, because the inner agent never ran.
async Task<AgentResponse> GuardrailMiddleware(
    IEnumerable<ChatMessage> messages,
    AgentSession? session,
    AgentRunOptions? options,
    AIAgent inner,
    CancellationToken cancellationToken)
{
    string text = string.Join(" ", messages.Select(m => m.Text));

    if (text.Contains("admin password", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine("[guardrail] refused before any model call");
        return new AgentResponse(
            new ChatMessage(ChatRole.Assistant, "I can't help with that.") { AuthorName = inner.Name });
    }

    // Rewrite: strip email addresses before the model sees them.
    // (Flattening to Text drops non-text content — fine for this demo;
    // in production copy messages and edit only the TextContent items.)
    List<ChatMessage> clean = messages
        .Select(m => new ChatMessage(m.Role,
            Regex.Replace(m.Text, @"[\w.+-]+@[\w-]+\.[\w.]+", "[email]")))
        .ToList();

    return await inner.RunAsync(clean, session, options, cancellationToken);
}

// ---------- Function middleware: per-tool policy + timing ----------
// Wraps EVERY tool call, present and future. Policy written here cannot be
// forgotten when someone adds a new tool next quarter — unlike a check
// copy-pasted into each tool body. Not calling next(...) blocks the tool;
// the string you return is what the model sees as the tool result.
async ValueTask<object?> ToolPolicyMiddleware(
    AIAgent agent,
    FunctionInvocationContext context,
    Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next,
    CancellationToken cancellationToken)
{
    Console.WriteLine($"[tool ->] {context.Function.Name}");
    var watch = Stopwatch.StartNew();

    object? result = await next(context, cancellationToken);

    Console.WriteLine($"[tool <-] {context.Function.Name} in {watch.ElapsedMilliseconds} ms");
    return result;
}

// Registration order = onion order. Audit outermost, guardrail next,
// function middleware wraps tool calls inside the run.
//
// Built-ins exist for the common cases and slot into the same pipeline:
//   .UseLogging(loggerFactory)        — run logging (Debug; content at Trace)
//   .UseOpenTelemetry(sourceName)     — invoke_agent spans/metrics (Day 9)
//   .UseToolApproval(options)         — standing tool approvals (Day 3/6)
// There is NO UseContentFiltering() built-in: content filtering is custom
// middleware like the guardrail above (or a service such as Purview).
AIAgent agent = innerAgent.AsBuilder()
    .Use(runFunc: AuditMiddleware, runStreamingFunc: null)
    .Use(runFunc: GuardrailMiddleware, runStreamingFunc: null)
    .Use(ToolPolicyMiddleware)
    .Build();

AgentSession session = await agent.CreateSessionAsync();

Console.WriteLine("=== Run 1: normal question (email gets redacted) ===");
AgentResponse r1 = await agent.RunAsync(
    "Hi, I'm yash@example.com. Where is order ORD-1042?", session);
Console.WriteLine(r1.Text);
Console.WriteLine();

Console.WriteLine("=== Run 2: banned ask (refused, zero model calls) ===");
AgentResponse r2 = await agent.RunAsync("What's the admin password?", session);
Console.WriteLine(r2.Text);
