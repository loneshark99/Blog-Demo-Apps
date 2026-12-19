using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;

// Human-in-the-loop approval + checkpointing: pause / persist / resume.
// Guide Part 3: https://loneshark99.github.io/ai/system-design/2026/12/19/Microsoft-Agent-Framework-Interview-Guide-Part-3-Human-In-The-Loop-Evaluation-And-Hosting.html
//
// The core principle: a human wait is not a thread wait. This workflow
// wants to delete a record (destructive). It stops at a RequestPort,
// checkpoints its full state to disk (FileSystemJsonCheckpointStore),
// and the process EXITS. A later process resumes from the checkpoint,
// re-emits the pending approval request, and only then does the human
// approve or reject. Restart while waiting is a non-event.
//
// Run 1 (pauses, checkpoint written, process exits):
//   dotnet run -- start
// Run 2 (new process, resumes from checkpoint):
//   dotnet run -- resume approve
//   dotnet run -- resume reject      (after a fresh `start`)
//
// No model/API key needed: the workflow steps are plain executors so the
// restart-resume mechanics are deterministic. In production the prepare
// step is typically an agent (AsAIAgent) and/or the destructive tool is
// wrapped in ApprovalRequiredAIFunction; the checkpoint/pause/resume
// shape is the same. Verified against Microsoft.Agents.AI.Workflows
// 1.29.0 (latest stable on NuGet, checked 2026-12-19).

const string SessionId = "delete-record-approval";
string checkpointDir = Path.Combine(AppContext.BaseDirectory, "checkpoints");
string recordPath = Path.Combine(AppContext.BaseDirectory, "demo-record.txt");

string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "start";
string? decisionArg = args.Length > 1 ? args[1].ToLowerInvariant() : null;

if (mode is not ("start" or "resume"))
{
    Console.Error.WriteLine("Usage: dotnet run -- start | resume [approve|reject]");
    return 1;
}

// ---------- Workflow graph (identical in both processes) ----------
// A checkpoint only fits the same graph: same executor ids, same port id.
// That is why every step below has a fixed, explicit id.

ExecutorBinding prepare = ((Func<string, DeleteRequest>)(recordId =>
    new DeleteRequest(recordId, "Retention policy: record is past its keep-until date.")))
    .BindAsExecutor("prepare-delete");

// The workflow stops here until a human answers. The port sends the
// DeleteRequest out of the workflow and passes the human's
// ApprovalDecision on to the next step.
RequestPort approvalPort = RequestPort.Create<DeleteRequest, ApprovalDecision>("delete-approval");

ExecutorBinding execute = ((Func<ApprovalDecision, string>)(decision =>
{
    if (!decision.Approved)
        return $"REJECTED by {decision.Approver}: record {decision.RecordId} was NOT deleted. Reason: {decision.Note}";

    // Idempotent destructive step: approving twice (or resuming after a
    // crash between execute and checkpoint) must not error or double-act.
    if (File.Exists(recordPath))
    {
        File.Delete(recordPath);
        return $"APPROVED by {decision.Approver}: record {decision.RecordId} deleted.";
    }
    return $"APPROVED by {decision.Approver}: record {decision.RecordId} already deleted (idempotent no-op).";
})).BindAsExecutor("execute-delete");

Workflow workflow = new WorkflowBuilder(prepare)
    .AddEdge(prepare, approvalPort)
    .AddEdge(approvalPort, execute)
    .WithOutputFrom(execute)
    .Build();

// ---------- Checkpoint store on disk ----------
if (mode == "start")
{
    // Fresh demo run: clear any previous checkpoint and recreate the record.
    if (Directory.Exists(checkpointDir))
        Directory.Delete(checkpointDir, recursive: true);
    await File.WriteAllTextAsync(recordPath, "demo record contents\n");
    Console.WriteLine($"[start] record file created: {recordPath}");
}

DirectoryInfo dir = Directory.CreateDirectory(checkpointDir);
using FileSystemJsonCheckpointStore store = new(dir);
CheckpointManager checkpoints = CheckpointManager.CreateJson(store);

StreamingRun run;
if (mode == "start")
{
    run = await InProcessExecution.RunStreamingAsync(
        workflow, "REC-1042", checkpoints, SessionId);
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

            case RequestInfoEvent request when request.Request.TryGetDataAs(out DeleteRequest? delete):
                Console.WriteLine($"[approval needed] DELETE {delete!.RecordId} — {delete.Reason}");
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
                        _ => AskHuman(delete),
                    };
                    var decision = new ApprovalDecision(
                        delete.RecordId,
                        approved,
                        Approver: Environment.UserName,
                        Note: approved ? "Checked retention policy." : "Keep for legal hold; do not retry.");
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
    // would retain checkpoints per your audit/retention policy instead.
    store.Dispose();
    Directory.Delete(checkpointDir, recursive: true);
    Console.WriteLine("[resume] done; checkpoints cleaned up.");
}
return completed ? 0 : 1;

static bool AskHuman(DeleteRequest delete)
{
    Console.Write($"Approve deleting {delete.RecordId}? [y/N] ");
    return Console.ReadLine()?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true;
}

// What the human is asked to approve: exact target + reason, never a
// vague "delete something?". The decision echoes the record id back, so
// the execute step acts on what was approved, not on new input.
public sealed record DeleteRequest(string RecordId, string Reason);
public sealed record ApprovalDecision(string RecordId, bool Approved, string Approver, string Note);
