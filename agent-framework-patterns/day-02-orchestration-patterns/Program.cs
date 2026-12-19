using System.ComponentModel;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat; // AsAIAgent() extension for the OpenAI SDK ChatClient lives here

// Day 2: Orchestration Patterns — ONE end-to-end scenario
// Blog post: https://loneshark99.github.io/ai/system-design/2026/12/19/Microsoft-Agent-Framework-Patterns-Day-2-Orchestration-Patterns.html
//
// Scenario: one customer message that is really three jobs at once —
//   "Checkout timed out, I see two charges, refund me, and is my order coming?"
// A main (orchestrator) agent delegates to three sub-agents:
//   1. billing-agent   — was the customer actually charged twice?
//   2. technical-agent — what broke at checkout, is it still broken?
//   3. policy-agent    — what does refund/goodwill policy allow us to promise?
// Then the main agent combines the three answers into one reply.
//
// Watch the console: every delegation prints the exact task brief the main
// agent constructed. That brief is the ONLY context the sub-agent receives,
// on top of its own developer-written instructions and its own tools.
// Sub-agents never see the main agent's session, each other's briefs or
// results, or the internal notes in the customer record below.
//
// Completion is async/await end to end: the main agent's RunAsync does not
// complete until each delegated tool call returns. Nobody polls anything.

string apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
    ?? throw new InvalidOperationException("Set OPENAI_API_KEY first.");
string model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";
string? baseUrl = Environment.GetEnvironmentVariable("OPENAI_BASE_URL");

OpenAIClient client = baseUrl is null
    ? new OpenAIClient(apiKey)
    : new OpenAIClient(apiKey, new OpenAIClientOptions { Endpoint = new Uri(baseUrl) });

ChatClient chatClient = client.GetChatClient(model);

// ---------- Deterministic "systems of record" (fake, but shaped like real tools) ----------
// Least privilege: each tool is given ONLY to the sub-agent that needs it.

[Description("Get payment state for an order: authorizations, captures, refunds.")]
static string GetPaymentStatus(
    [Description("The order id, e.g. 'ORD-1042'.")] string orderId)
    => orderId == "ORD-1042"
        ? "ORD-1042: one capture of EUR 89.00 (completed). One additional authorization hold of EUR 89.00 from the timed-out attempt — NOT captured, auto-releases in 3-5 business days. No refund issued yet."
        : $"No payments found for {orderId}.";

[Description("Get checkout incident status for a region, e.g. 'EU'.")]
static string GetIncidentStatus(
    [Description("The region, e.g. 'EU'.")] string region)
    => region.Equals("EU", StringComparison.OrdinalIgnoreCase)
        ? "EU checkout: payment-gateway timeouts 09:40-10:15 CET, root cause gateway connection pool exhaustion. Resolved 10:15. Order ORD-1042 was created successfully at 09:52 despite the timeout page."
        : $"No active incidents in {region}.";

[Description("Look up refund and goodwill policy for a situation keyword, e.g. 'duplicate-charge'.")]
static string LookupPolicy(
    [Description("Policy keyword, e.g. 'duplicate-charge'.")] string keyword)
    => keyword.ToLowerInvariant() switch
    {
        "duplicate-charge" => "Policy: authorization holds are not charges; explain the 3-5 business day auto-release, do not promise a refund for a hold. If a duplicate CAPTURE exists, refund it immediately without approval. Goodwill credit up to EUR 10 allowed for checkout incidents over 30 minutes.",
        _ => $"No policy entry for '{keyword}'."
    };

// ---------- The three sub-agents ----------
// Developer-written instructions: role, output contract, grounding rule.
// These are fixed at build time — the main agent cannot rewrite them.

AIAgent billingAgent = chatClient.AsAIAgent(
    instructions: """
        You are the billing specialist. Answer ONLY the billing question in
        the task brief. Call GetPaymentStatus for the order id in the brief.
        Reply in at most 3 bullet points: what was captured, what is only a
        hold, and what money movement (if any) still needs to happen.
        Never promise a refund; that is the policy agent's call.
        """,
    name: "billing-agent",
    tools: [AIFunctionFactory.Create(GetPaymentStatus)]);

AIAgent technicalAgent = chatClient.AsAIAgent(
    instructions: """
        You are the technical specialist. Answer ONLY the technical question
        in the task brief. Call GetIncidentStatus for the region in the brief.
        Reply in at most 3 bullet points: what broke, whether it is resolved,
        and whether the customer's order exists. No billing or refund claims.
        """,
    name: "technical-agent",
    tools: [AIFunctionFactory.Create(GetIncidentStatus)]);

AIAgent policyAgent = chatClient.AsAIAgent(
    instructions: """
        You are the policy specialist. Answer ONLY the policy question in the
        task brief. Call LookupPolicy with the keyword in the brief.
        Reply in at most 3 bullet points: what we may promise the customer,
        what we must NOT promise, and any goodwill we may offer.
        """,
    name: "policy-agent",
    tools: [AIFunctionFactory.Create(LookupPolicy)]);

// ---------- Delegation wrappers: where prompt + context isolation is explicit ----------
// Each wrapper is exposed to the main agent as a tool. The main agent (an LLM)
// writes the taskBrief argument — that is the sub-agent's task prompt.
// The wrapper then runs the sub-agent in a FRESH session with ONLY that brief:
// no main-agent history, no sibling results, no internal notes.
// The framework awaits this Task; the tool result is how completion is signalled.

async Task<string> DelegateAsync(string label, AIAgent subAgent, string taskBrief)
{
    Console.WriteLine($"--- delegating to {label} ---");
    Console.WriteLine($"    task brief (the sub-agent's whole context): {taskBrief}");

    AgentSession isolatedSession = await subAgent.CreateSessionAsync();
    AgentResponse result = await subAgent.RunAsync(taskBrief, isolatedSession);

    Console.WriteLine($"--- {label} done ---");
    Console.WriteLine(result.Text);
    Console.WriteLine();
    return result.Text;
}

[Description("Delegate the billing part: was the customer charged, held, or refunded? Pass a self-contained brief with the order id and the exact billing question. Do not include the customer's email or internal notes.")]
Task<string> AskBillingAgent(
    [Description("Self-contained task brief: order id + the billing question to answer.")] string taskBrief)
    => DelegateAsync("billing-agent", billingAgent, taskBrief);

[Description("Delegate the technical part: what broke and is the order real? Pass a self-contained brief with the region, order id, and the exact technical question. Do not include billing details or internal notes.")]
Task<string> AskTechnicalAgent(
    [Description("Self-contained task brief: region + order id + the technical question to answer.")] string taskBrief)
    => DelegateAsync("technical-agent", technicalAgent, taskBrief);

[Description("Delegate the policy part: what may we promise? Pass a self-contained brief with the policy keyword (e.g. 'duplicate-charge') and the exact policy question.")]
Task<string> AskPolicyAgent(
    [Description("Self-contained task brief: policy keyword + the policy question to answer.")] string taskBrief)
    => DelegateAsync("policy-agent", policyAgent, taskBrief);

// ---------- The main (orchestrator) agent ----------
// Developer-written: WHO the specialists are, WHEN to delegate, WHAT a brief
// must contain, and HOW to combine results. LLM-decided at run time: the exact
// wording of each brief, and the final synthesis.

AIAgent orchestrator = chatClient.AsAIAgent(
    instructions: """
        You are the main support agent. You do not answer billing, technical,
        or policy questions yourself — you delegate each part to a specialist
        and combine their answers.

        For a customer message, you MUST delegate all three parts:
        1. AskBillingAgent   — brief must contain the order id and ask what
           was captured vs only held.
        2. AskTechnicalAgent — brief must contain the region and order id and
           ask what broke, whether it is resolved, and whether the order exists.
        3. AskPolicyAgent    — brief must contain the policy keyword and ask
           what we may and must not promise.

        Brief rules: each brief is self-contained (the specialist sees nothing
        else), contains only the facts that specialist needs, and never
        contains the customer's email address or internal account notes.

        After all three specialists reply, write ONE customer reply:
        - Start with the direct answer: are they charged twice, is the order coming?
        - Then one short paragraph each for money, what happened, and next steps.
        - Promise only what the policy answer allows. If specialists disagree,
          say what is still being verified instead of guessing.
        """,
    name: "orchestrator",
    tools:
    [
        AIFunctionFactory.Create(AskBillingAgent),
        AIFunctionFactory.Create(AskTechnicalAgent),
        AIFunctionFactory.Create(AskPolicyAgent),
    ]);

// ---------- The one customer message (plus internal context only main sees) ----------

string customerMessage = """
    Customer message:
    "Hi, this morning around 09:50 (EU) your checkout page spun and timed out.
     I retried and it went through, order ORD-1042. But my banking app shows
     TWO amounts of EUR 89. I want the duplicate refunded today. Also: is my
     order actually coming, or did the timeout eat it?"

    Internal account notes (never share with customer or specialists):
    email: customer@example.com; VIP since 2021; churn risk flagged by CSM.
    """;

Console.WriteLine("=== Orchestrator run: delegate x3, then combine ===");
Console.WriteLine();

AgentSession session = await orchestrator.CreateSessionAsync();
AgentResponse final = await orchestrator.RunAsync(customerMessage, session);

Console.WriteLine("=== Final combined reply ===");
Console.WriteLine(final.Text);
