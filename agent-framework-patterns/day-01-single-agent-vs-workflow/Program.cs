using System.ComponentModel;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat; // AsAIAgent() extension for the OpenAI SDK ChatClient lives here

// Day 1: Single Agent vs Workflow
// Blog post: https://loneshark99.github.io/ai/system-design/2026/12/19/Microsoft-Agent-Framework-Patterns-Day-1-Single-Agent-Vs-Workflow.html
//
// Part A runs one triage agent with a runbook tool.
// Part B splits the same job into a sequential workflow (extractor -> reviewer)
// where the review step is structural: it cannot be skipped by the model.

string apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
    ?? throw new InvalidOperationException("Set OPENAI_API_KEY first.");
string model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";
string? baseUrl = Environment.GetEnvironmentVariable("OPENAI_BASE_URL");

OpenAIClient client = baseUrl is null
    ? new OpenAIClient(apiKey)
    : new OpenAIClient(apiKey, new OpenAIClientOptions { Endpoint = new Uri(baseUrl) });

ChatClient chatClient = client.GetChatClient(model);

[Description("Look up the runbook entry for a service area, e.g. 'payments' or 'auth'.")]
static string LookupRunbook(
    [Description("The service area mentioned in the ticket.")] string area)
    => area.ToLowerInvariant() switch
    {
        "payments" => "Payments: check the payment-gateway error rate first; page the payments on-call if checkout failures exceed 2% for 5 minutes.",
        "auth" => "Auth: check token-service latency and the identity provider status page before paging.",
        _ => $"No runbook for '{area}'; route to the general on-call queue."
    };

string ticket = """
    Since about 09:40, customers in the EU cannot complete checkout.
    The payment page spins and then times out. Support has ~40 reports so far.
    """;

// ---------- Part A: single agent ----------

AIAgent triageAgent = chatClient.AsAIAgent(
    instructions: """
        You triage support tickets. For each ticket:
        1. Call LookupRunbook for the service area mentioned.
        2. Reply with exactly three lines: Severity (P1-P4), Summary (one line),
           Next action (one line, grounded in the runbook you retrieved).
        Do not invent facts that are not in the ticket or the runbook.
        """,
    name: "triage",
    tools: [AIFunctionFactory.Create(LookupRunbook)]);

// A session carries conversation state across turns. Current API (1.29.0):
// AgentSession + CreateSessionAsync (preview builds called this AgentThread).
// Persist it with agent.SerializeSessionAsync(session) and restore with
// agent.DeserializeSessionAsync(json) to resume on another process/server.
AgentSession session = await triageAgent.CreateSessionAsync();

Console.WriteLine("=== Single agent ===");
Console.WriteLine(await triageAgent.RunAsync(ticket, session));

// ---------- Part B: sequential workflow (extractor -> reviewer) ----------
// Requirement change: every triage must get a skeptical second pass that checks
// claims against the ticket evidence. That guarantee belongs in the graph.

AIAgent extractor = chatClient.AsAIAgent(
    instructions: """
        Extract facts from the support ticket in the conversation.
        Reply with: affected area, start time, user impact, and evidence quotes.
        Facts only; no severity judgement.
        """,
    name: "extractor");

AIAgent reviewer = chatClient.AsAIAgent(
    instructions: """
        You review the extractor's facts against the original ticket.
        Assign Severity (P1-P4) with one line of justification, then list
        any extracted claim that is not supported by the ticket.
        If everything is supported, say "Ungrounded claims: none".
        """,
    name: "reviewer");

Workflow workflow = AgentWorkflowBuilder.BuildSequential(
    "extract-then-review", [extractor, reviewer]);

// Wrap the workflow as an agent so callers use the same RunAsync surface.
AIAgent workflowAgent = workflow.AsAIAgent(name: "triage-workflow");

Console.WriteLine();
Console.WriteLine("=== Sequential workflow ===");
AgentResponse response = await workflowAgent.RunAsync(ticket);

foreach (ChatMessage message in response.Messages)
{
    if (message.Role == ChatRole.Assistant && !string.IsNullOrEmpty(message.Text))
    {
        Console.WriteLine($"[{message.AuthorName}] {message.Text}");
    }
}
