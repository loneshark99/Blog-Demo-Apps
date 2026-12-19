# Fork / Exec Lab — Why 137 Means OOM-Killed

Standalone lab (not part of the 10-day C series numbering; Day 6 covers
fork/exec/waitpid as a tiny shell). Born 2026-12-19 from a real incident:
Flink SQL Gateway + Apache Paimon on local Kubernetes, 1 GB pod, 4 INSERT
statements, Paimon writer OOM-killed with exit code **137**. Running the
inserts one at a time worked.

Blog post: [Fork, Exec, Wait — Why 137 Means OOM-Killed](https://loneshark99.github.io/c/systems/2026/12/19/Fork-Exec-Wait-Why-137-Means-OOM-Killed.html)

## The one equation

```
137 = 128 + 9        9 = SIGKILL
```

Exit codes above 128 reported by a shell mean "128 + the signal that
killed the process." The app did not exit; it was killed. In Kubernetes
that surfaces as `OOMKilled`, exit 137. Same in Docker.

A process cannot report its own death by SIGKILL — it never runs again.
Its **parent** learns via `waitpid()` and reports. In a terminal the
parent is your shell; in Kubernetes it is the container runtime/kubelet.

## Build and run

```bash
gcc -std=c17 -Wall -Wextra -pedantic -o fork_lab fork_lab.c
MYVAR=hello ./fork_lab ; echo "shell sees $?"
```

Compile-tested and run 2026-12-19 with gcc 13.3.0 (`-std=c17 -Wall
-Wextra -pedantic`), all four programs plus the shell script.

Expected output (PIDs will differ):

```text
parent pid=3183 MYVAR=hello
child  pid=3184 parent=3183 MYVAR=hello
hello from exec'd echo (same pid as child)
parent: child exited normally, code=0
shell sees 0
```

## Files / experiments

| File | What it shows |
|------|---------------|
| `fork_lab.c` | fork returns twice; child new PID; exec replaces image, same PID; parent decodes `WIFEXITED`/`WIFSIGNALED` |
| `kill_child.c` | Parent SIGKILLs a sleeping child; waitpid decodes signal 9 → shell-style 137. Your Paimon pod in miniature |
| `env_child.c` | Tweak window: `setenv` in child between fork and exec; exec'd program sees new value, parent unchanged |
| `redirect_dup2.c` | `echo hi > out.txt` demystified: open + `dup2(fd, 1)` in child, then exec |
| `experiments.sh` | No C: normal exit 3 vs SIGKILL 137 vs SIGTERM 143 from the shell itself |

More to try:

1. In `fork_lab.c`, remove the `fflush(stdout)` before `fork()` and
   redirect output to a file — watch the parent line duplicate. Buffered
   stdio + fork copies the buffer into both processes.
2. `strace -f -e trace=fork,execve,wait4 ls` — watch the shell/kernel do
   fork/exec/wait live (on some systems fork shows as `clone`).
3. Pipelines: `a | b` is fork + `dup2` pipe ends onto stdin/stdout +
   exec, twice. That is Day 7 of the C series.
4. Change `kill_child.c` to `SIGTERM` and predict the number before
   running (128 + 15 = 143).

## Why Linux splits fork and exec (Windows doesn't)

The gap between `fork()` and `exec` is the advantage: the child can set
environment variables, redirect file descriptors, set resource limits,
change directory — before the new program starts. Shell redirection,
pipelines, and container setup all live in that window. Windows
`CreateProcess` creates the process with the program already loaded;
there is no copy-then-replace step and no in-child tweak window.

## Back to Flink/Paimon

Paimon writer buffers + 4 concurrent INSERTs in a 1 GB pod → memory
cgroup limit hit → kernel OOM killer SIGKILLs the JVM → exit 137.
Fixes: raise pod memory, fewer concurrent writers, smaller writer
buffer / shorter commit interval. One insert at a time worked because
peak memory dropped under the limit.
