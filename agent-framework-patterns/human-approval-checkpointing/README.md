# Human-in-the-Loop Approval + Checkpointing (standalone example)

Working example for [Microsoft Agent Framework Interview Guide, Part 3: Human-in-the-Loop,
Checkpointing, Evaluation, and Hosting](https://loneshark99.github.io/ai/system-design/2026/12/19/Microsoft-Agent-Framework-Interview-Guide-Part-3-Human-In-The-Loop-Evaluation-And-Hosting.html).

**The point: a human wait is not a thread wait.** The workflow wants to delete a record
(destructive). It stops at a `RequestPort`, checkpoints its full state to disk with
`FileSystemJsonCheckpointStore`, and the process **exits**. A later process resumes from
the checkpoint, re-emits the pending approval request, and only then does the human
approve or reject. Restart/redeploy while waiting loses nothing.

This is a standalone example (not Day 6 of the patterns series, which covers the same
pattern in sequence).

## Verified version / compile status

- **Microsoft.Agents.AI.Workflows 1.29.0** — latest stable on NuGet, verified 2026-12-19;
  API names checked against current Microsoft Learn workflow/checkpoint docs.
  Current vocabulary only: `RequestPort.Create<TRequest, TResponse>`,
  `CheckpointManager.CreateJson(new FileSystemJsonCheckpointStore(...))`,
  `InProcessExecution.RunStreamingAsync` / `ResumeStreamingAsync`,
  `checkpoints.GetLatestCheckpointAsync(sessionId)`,
  `run.SendResponseAsync(request.CreateResponse(decision))`.
- **Not compile-tested**: no .NET SDK in the environment where this was authored.
  Docs-checked only — your first `dotnet run` is the real test. Paste any error back
  and it gets fixed.

## Setup

- .NET SDK 8 or later. No API key needed: the workflow steps are plain executors so the
  restart-resume mechanics are deterministic. In production the prepare step is
  typically an agent (`AsAIAgent(...)`, session via `await agent.CreateSessionAsync()`)
  and/or the destructive tool is wrapped in `ApprovalRequiredAIFunction` (approval
  surfaced as `ToolApprovalRequestContent`); the pause/persist/resume shape is identical.

## Run it (two processes — that is the demo)

Run 1 — reaches the approval port, writes a checkpoint, exits:

```powershell
dotnet run -- start
```

Expected output (checkpoint ids will differ):

```text
[start] record file created: ...\demo-record.txt
[checkpoint] saved: <id>
[approval needed] DELETE REC-1042 — Retention policy: record is past its keep-until date.
[start] checkpoint is on disk; process exits now. Nothing is kept in memory.
[start] Next: dotnet run -- resume approve   (or: resume reject)
[checkpoint] saved: <id>
[start] run status: PendingRequests (PendingRequests = paused at approval port)
```

Run 2 — a brand-new process resumes from the checkpoint and approves:

```powershell
dotnet run -- resume approve
```

```text
[resume] resuming from checkpoint <id>
[approval needed] DELETE REC-1042 — Retention policy: record is past its keep-until date.
[checkpoint] saved: <id>
[output] APPROVED by <you>: record REC-1042 deleted.
[resume] done; checkpoints cleaned up.
```

Reject path (run `start` again first, then):

```powershell
dotnet run -- resume reject
```

```text
[output] REJECTED by <you>: record REC-1042 was NOT deleted. Reason: Keep for legal hold; do not retry.
```

`dotnet run -- resume` with no decision prompts interactively (`[y/N]`).

## What to notice

1. **The prepare step does not re-run on resume.** The pending request and workflow
   state come from the checkpoint JSON on disk (look in the `checkpoints` folder next
   to the built executable after `start`).
2. **Same graph or no resume.** Executor/port ids are fixed strings; rename one between
   `start` and `resume` and resume fails — a checkpoint only fits the graph that made it.
3. **Rejection is a normal outcome**, fed to the execute step with a reason, not an
   exception. Never auto-approve on timeout for destructive actions.
4. **Idempotent execute step.** If the process crashes after deleting but before
   checkpointing, resume re-runs the step and gets "already deleted" instead of an error.
5. **Approval shows the exact target** (`REC-1042` + reason), and the decision echoes
   the record id back — what was approved is what executes.

## Practice (~30 min)

1. Run start → approve, then start → reject. Confirm the record file's fate each time.
2. After `start`, open the checkpoint JSON and find the pending `DeleteRequest`.
3. Rename the `execute-delete` executor id, run `resume`, read the failure; revert.
4. Add an approval TTL: stamp `DeleteRequest` with a deadline and make the execute
   step refuse stale approvals (re-validate at execution time, not request time).
5. Say the model answer aloud: pause → checkpoint → emit request → exit → resume →
   inject decision; plus idempotency, expiry, approver authorization, audit trail.
