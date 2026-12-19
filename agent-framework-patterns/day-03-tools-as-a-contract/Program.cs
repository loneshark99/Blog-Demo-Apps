using System.ComponentModel;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat; // AsAIAgent() extension for the OpenAI SDK ChatClient lives here

// Day 3: Tools as a Contract
// Blog post: https://loneshark99.github.io/ai/system-design/2026/12/19/Microsoft-Agent-Framework-Patterns-Day-3-Tools-As-A-Contract.html
//
// The model never sees your C# code. It sees a contract: a name, a
// description, and a JSON schema built from your parameter types and
// [Description] attributes. Everything the model knows about WHEN to call
// a tool, WHAT to pass, and WHAT comes back lives in that contract.
//
// This example makes the contract do the work:
//   1. Narrow, typed parameters (an enum-like reason, a bounded amount) —
//      invalid calls are hard to express, not just discouraged in prose.
//   2. Validation INSIDE the tool returns a structured error string the
//      model can recover from, instead of throwing and killing the run.
//   3. Read tools run freely; the one write tool (issue_refund) is wrapped
//      in ApprovalRequiredAIFunction, so a human sees the exact name +
//      arguments before any money moves.
//   4. The write tool takes an idempotency key, because the model (or a
//      retry) may call it twice — the contract must make that safe.
//   5. Least privilege: there is deliberately NO delete/cancel tool.
//      A tool the agent does not have is a mistake it cannot make.

string apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
    ?? throw new InvalidOperationException("Set OPENAI_API_KEY first.");
string model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";
string? baseUrl = Environment.GetEnvironmentVariable("OPENAI_BASE_URL");

OpenAIClient client = baseUrl is null
    ? new OpenAIClient(apiKey)
    : new OpenAIClient(apiKey, new OpenAIClientOptions { Endpoint = new Uri(baseUrl) });

ChatClient chatClient = client.GetChatClient(model);

// ---------- Fake systems of record ----------
var processedIdempotencyKeys = new HashSet<string>();

// Read tool: safe, idempotent, runs without approval.
// Note the description states the return shape and the not-found behaviour —
// that is part of the contract, so the model does not invent either.
[Description("Get payment state for one order: captures, authorization holds, refunds already issued. Returns 'not_found' if the order id is unknown. Read-only; safe to call repeatedly.")]
static string GetPaymentStatus(
    [Description("Order id in the form 'ORD-' followed by digits, e.g. 'ORD-1042'. Never pass an email or customer name here.")] string orderId)
{
    if (!orderId.StartsWith("ORD-", StringComparison.OrdinalIgnoreCase))
        return $"error: invalid_order_id '{orderId}'. Expected form 'ORD-1234'. Ask the customer for the order id; do not guess one.";

    return orderId.Equals("ORD-1042", StringComparison.OrdinalIgnoreCase)
        ? "ORD-1042: one capture of EUR 89.00. No refund issued yet. Refundable amount: EUR 89.00."
        : $"not_found: no payments for {orderId}. Tell the customer you could not find it; do not invent a status.";
}

// Write tool: moves money, so it is approval-required below.
// The contract carries the guardrails: bounded amount, enumerated reason,
// idempotency key, and a return value that states exactly what happened.
[Description("Issue a refund for a captured payment. Only call after GetPaymentStatus confirms a capture exists. Amount must not exceed the captured amount. Returns a refund id on success, or an 'error:' string explaining why it was refused.")]
string IssueRefund(
    [Description("Order id, e.g. 'ORD-1042'.")] string orderId,
    [Description("Refund amount in EUR. Must be > 0 and <= captured amount (max 89.00 for ORD-1042).")] decimal amountEur,
    [Description("Exactly one of: 'duplicate_capture', 'damaged_item', 'never_arrived', 'goodwill'.")] string reason,
    [Description("Idempotency key: reuse the same key when retrying the same refund so it is not issued twice, e.g. 'refund-ORD-1042-1'.")] string idempotencyKey)
{
    // Validation is code, not prompt. The model gets a recoverable error,
    // not an exception and not a silent wrong refund.
    if (amountEur <= 0 || amountEur > 89.00m)
        return $"error: amount_out_of_range {amountEur}. Refundable range for {orderId} is 0.01-89.00 EUR. Re-check with GetPaymentStatus.";
    if (reason is not ("duplicate_capture" or "damaged_item" or "never_arrived" or "goodwill"))
        return $"error: unknown_reason '{reason}'. Use one of duplicate_capture, damaged_item, never_arrived, goodwill.";
    if (!processedIdempotencyKeys.Add(idempotencyKey))
        return $"already_processed: idempotency key '{idempotencyKey}' was already refunded. Do not retry with a new key; report the original refund.";

    Console.WriteLine($"    [tool] IssueRefund executed: {orderId}, EUR {amountEur}, {reason}, key={idempotencyKey}");
    return $"refund_issued: id=RF-7781, order={orderId}, amount=EUR {amountEur}, reason={reason}. Funds arrive in 5-10 business days.";
}

// ---------- The agent: read free, write gated ----------
AIAgent agent = chatClient.AsAIAgent(
    instructions: """
        You are a support agent. Ground every claim in a tool result:
        call GetPaymentStatus before discussing any charge or refund.
        Only call IssueRefund when the customer explicitly asks for a
        refund and a capture exists. If a tool returns an 'error:' or
        'not_found:' string, follow its guidance instead of guessing.
        """,
    name: "support-agent",
    tools:
    [
        AIFunctionFactory.Create(GetPaymentStatus),
        // Same tool the model sees; the wrapper changes only whether it
        // may run without a human seeing the exact call first.
        new ApprovalRequiredAIFunction(AIFunctionFactory.Create(IssueRefund)),
    ]);

AgentSession session = await agent.CreateSessionAsync();

AgentResponse response = await agent.RunAsync(
    "Hi, order ORD-1042 arrived damaged. Please refund me the full EUR 89.",
    session);

// ---------- Approval loop: check after EVERY run ----------
while (true)
{
    var approvalRequests = response.Messages
        .SelectMany(m => m.Contents)
        .OfType<ToolApprovalRequestContent>()
        .ToList();

    if (approvalRequests.Count == 0)
        break;

    var answers = new List<AIContent>();
    foreach (ToolApprovalRequestContent request in approvalRequests)
    {
        var call = (FunctionCallContent)request.ToolCall;
        Console.WriteLine($"Approval required: {call.Name}");
        if (call.Arguments is not null)
            foreach (var (key, value) in call.Arguments)
                Console.WriteLine($"    {key} = {value}");

        Console.Write("Approve this exact call? [y/N] ");
        bool approved = Console.ReadLine()?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true;
        answers.Add(request.CreateResponse(approved));
    }

    // Same session: the approval only makes sense bound to the pending
    // request recorded in this session.
    response = await agent.RunAsync(new ChatMessage(ChatRole.User, answers), session);
}

Console.WriteLine();
Console.WriteLine(response.Text);
