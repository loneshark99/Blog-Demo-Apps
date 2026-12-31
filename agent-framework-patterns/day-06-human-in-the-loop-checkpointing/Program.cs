using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;

// Day 6 — Human-in-the-loop checkpointing.
// Blog: https://loneshark99.github.io/ (Day 6 post, linked from the
// agent-framework-patterns README table once live)
//
// Scenario: an agent/workflow has prepared a vendor payment. Moving money
// needs a human. The core principle: a human wait is NOT a thread wait.
// The workflow stops at a RequestPort, checkpoints its full state to disk
// (FileSystemJsonCheckpointStore), and the process EXITS. Hours or days
// later a new process resumes from the checkpoint, the pending approval
// request is re-emitted, and only then does the human approve or reject.
// A deploy, crash, or restart while waiting is a non-event.
//
// Run 1 (pauses at approval, checkpoint written, process exits):
//   dotnet run -- start
// Run 2 (new process, resumes from checkpoint):
//   dotnet run -- resume approve
//   dotnet run -- resume reject      (after a fresh `start`)
//
// No model/API key needed: the workflow steps are plain executors so the
// pause/persist/resume mechanics are deterministic. In production the
// prepare step is typically an agent, and a sensitive tool inside an agent
// is wrapped in ApprovalRequiredAIFunction (the run then surfaces a
// ToolApprovalRequestContent instead of executing the tool); the
// checkpoint/pause/resume shape is the same.
//
// Verified against Microsoft.Agents.AI.Workflows 1.29.0 (latest stable on
// NuGet, checked 2026-12-31) and current Microsoft Learn workflow docs.
// Docs-checked, not compile-tested in the authoring environment
// (no .NET SDK there).

const string SessionId = "vendor-payment-approval";
string checkpointDir = Path.Combine(AppContext.BaseDirectory, "checkpoints");
string ledgerPath = Path.Combine(AppContext.BaseDirectory, "payment-ledger.txt");

string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "start";
string? decisionArg = args.Length > 1 ? args[1].ToLowerInvariant() : null;

if (mode is not ("start" or "resume"))
{
    Console.Error.WriteLine("Usage: dotnet run -- start | resume [approve|reject]");
    return 1;
}

// ---------- Workflow graph (identical in both processes) ----------
// A checkpoint only fits the same graph: same executor ids, same port id.
// That is why every step below has a fixed, explicit id. Rename an id and
// old checkpoints no longer resume — treat ids as a persisted schema.

ExecutorBinding prepare = ((Func<string, PaymentRequest>)(invoiceId =>
    new PaymentRequest(
        InvoiceId: invoiceId,
        Payee: "Contoso Supplies",
        AmountUsd: 12_450.00m,
        Reason: "Invoice matched PO and goods receipt; amount is above the auto-pay limit.")))
    .BindAsExecutor("prepare-payment");

// The workflow stops here until a human answers. The port sends the
// PaymentRequest out of the workflow and passes the human's
// ApprovalDecision on to the next step. RequestPort.Create<TRequest,
// TResponse> is the current API (older material mentions a
// RequestInfoExecutor type; that is not a current .NET type).
RequestPort approvalPort = RequestPort.Create<PaymentRequest, ApprovalDecision>("payment-approval");

ExecutorBinding execute = ((Func<ApprovalDecision, string>)(decision =>
{
    if (!decision.Approved)
        return $"REJECTED by {decision.Approver}: payment for {decision.InvoiceId} was NOT sent. Reason: {decision.Note}";

    // Idempotent money step: approving twice, or resuming after a crash
    // between execute and the next checkpoint, must not double-pay.
    // The ledger line is keyed by invoice id — check before acting.
    string line = $"{decision.InvoiceId} PAID (approved by {decision.Approver})";
    if (File.Exists(ledgerPath) &&
        File.ReadAllText(ledgerPath).Contains(decision.InvoiceId, StringComparison.Ordinal))
    {
        return $"APPROVED by {decision.Approver}: {decision.InvoiceId} already paid (idempotent no-op).";
    }
    File.AppendAllText(ledgerPath, line + Environment.NewLine);
    return $"APPROVED by {decision.Approver}: payment for {decision.InvoiceId} sent, ledger updated.";
})).BindAsExecutor("execute-payment");

Workflow workflow = new WorkflowBuilder(prepare)
    .AddEdge(prepare, approvalPort)
    .AddEdge(approvalPort, execute)
    .WithOutputFrom(execute)
    .Build();

// ---------- Checkpoint store on disk ----------
if (mode == "start")
{
    // Fresh demo run: clear any previous checkpoint and ledger.
    if (Directory.Exists(checkpointDir))
        Directory.Delete(checkpointDir, recursive: true);
    if (File.Exists(ledgerPath))
        File.Delete(ledgerPath);
    Console.WriteLine("[start] fresh run: previous checkpoint and ledger cleared.");
}

DirectoryInfo dir = Directory.CreateDirectory(checkpointDir);
using FileSystemJsonCheckpointStore store = new(dir);
CheckpointManager checkpoints = CheckpointManager.CreateJson(store);

StreamingRun run;
if (mode == "start")
{
    run = await InProcessExecution.RunStreamingAsync(
        workflow, "INV-2042", checkpoints, SessionId);
}
else
{
    CheckpointInfo? latest = await checkpoints.GetLatestCheckpointAsync(SessionId);
    if (latest is null)
    {
        Console.Error.WriteLine("[resume] No checkpoint found. Run `dotnet run -- start` first.");
        return 1;
    }
    Console.WriteLine($"[resume] resuming from checkpoint {latest.CheckpointId}");
    run = await InProcessExecution.ResumeStreamingAsync(workflow, latest, checkpoints);
}

bool completed = false;
await using (run)
{
    // blockOnPendingRequest: false on start, so the stream ends when the
    // workflow is only waiting for the human — that is what lets this
    // process exit instead of parking a thread on the approval.
    await foreach (WorkflowEvent evt in run.WatchStreamAsync(blockOnPendingRequest: mode == "resume"))
    {
        switch (evt)
        {
            case SuperStepCompletedEvent step when step.CompletionInfo?.Checkpoint is { } cp:
                Console.WriteLine($"[checkpoint] saved: {cp.CheckpointId}");
                break;

            case RequestInfoEvent request when request.Request.TryGetDataAs(out PaymentRequest? payment):
                Console.WriteLine(
                    $"[approval needed] PAY {payment!.Payee} ${payment.AmountUsd:N2} for {payment.InvoiceId} — {payment.Reason}");
                if (mode == "start")
                {
                    Console.WriteLine("[start] checkpoint is on disk; process exits now. Nothing is kept in memory.");
                    Console.WriteLine("[start] Next: dotnet run -- resume approve   (or: resume reject)");
                }
                else
                {
                    bool approved = decisionArg switch
                    {
                        "approve" => true,
                        "reject" => false,
                        _ => AskHuman(payment),
                    };
                    var decision = new ApprovalDecision(
                        payment.InvoiceId,
                        approved,
                        Approver: Environment.UserName,
                        Note: approved ? "PO and receipt verified." : "Amount disputed; do not retry.");
                    await run.SendResponseAsync(request.Request.CreateResponse(decision));
                }
                break;

            case WorkflowOutputEvent output:
                Console.WriteLine($"[output] {output.Data}");
                completed = true;
                break;

            case ExecutorFailedEvent failed:
                Console.Error.WriteLine($"[error] executor {failed.ExecutorId} failed: {failed.Data}");
                break;

            case WorkflowErrorEvent error:
                Console.Error.WriteLine($"[error] workflow error: {error.Exception}");
                break;
        }
    }
}

if (mode == "start")
{
    RunStatus status = await run.GetStatusAsync();
    Console.WriteLine($"[start] run status: {status} (PendingRequests = paused at approval port)");
    return status == RunStatus.PendingRequests ? 0 : 1;
}

if (completed)
{
    // Clean up so the next `start` is a fresh demo. In production you
    // would retain checkpoints per your audit/retention policy instead —
    // the checkpoint + decision together are your approval audit trail.
    store.Dispose();
    Directory.Delete(checkpointDir, recursive: true);
    Console.WriteLine("[resume] done; checkpoints cleaned up.");
}
return completed ? 0 : 1;

static bool AskHuman(PaymentRequest payment)
{
    Console.Write($"Approve paying {payment.Payee} ${payment.AmountUsd:N2} for {payment.InvoiceId}? [y/N] ");
    return Console.ReadLine()?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true;
}

// What the human is asked to approve: exact payee, amount, invoice, and
// reason — never a vague "pay something?". The decision echoes the
// invoice id back, so the execute step acts on what was approved, not on
// new input supplied at resume time.
public sealed record PaymentRequest(string InvoiceId, string Payee, decimal AmountUsd, string Reason);
public sealed record ApprovalDecision(string InvoiceId, bool Approved, string Approver, string Note);
