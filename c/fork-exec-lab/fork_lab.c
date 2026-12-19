/* fork_lab.c - fork / exec / waitpid, and decoding exit status.
 *
 * Build: gcc -std=c17 -Wall -Wextra -pedantic -o fork_lab fork_lab.c
 * Run:   MYVAR=hello ./fork_lab ; echo "shell sees $?"
 *
 * What to watch:
 *  - fork() returns twice: 0 in the child, the child's PID in the parent.
 *  - The child gets a NEW pid, then exec replaces its program image
 *    with `echo` while KEEPING that same pid.
 *  - The parent learns how the child ended only via waitpid().
 */
#define _POSIX_C_SOURCE 200809L
#include <stdio.h>
#include <stdlib.h>
#include <sys/types.h>
#include <sys/wait.h>
#include <unistd.h>

static void decode_status(int status)
{
    if (WIFEXITED(status)) {
        printf("parent: child exited normally, code=%d\n",
               WEXITSTATUS(status));
    } else if (WIFSIGNALED(status)) {
        int sig = WTERMSIG(status);
        printf("parent: child killed by signal=%d, shell-style=%d\n",
               sig, 128 + sig);
    } else {
        printf("parent: child ended, raw status=%d\n", status);
    }
}

int main(void)
{
    printf("parent pid=%d MYVAR=%s\n", (int)getpid(),
           getenv("MYVAR") ? getenv("MYVAR") : "(unset)");
    fflush(stdout); /* flush before fork, or buffered output duplicates */

    pid_t p = fork();
    if (p < 0) {
        perror("fork");
        return 1;
    }
    if (p == 0) {
        /* Child: a copy of the parent, but a new PID. */
        printf("child  pid=%d parent=%d MYVAR=%s\n", (int)getpid(),
               (int)getppid(),
               getenv("MYVAR") ? getenv("MYVAR") : "(unset)");
        fflush(stdout);
        /* Tweak window: env, dup2 redirects, limits would go here,
         * between fork and exec. See env_child.c / redirect_dup2.c. */
        execlp("echo", "echo", "hello from exec'd echo (same pid as child)",
               (char *)NULL);
        perror("exec failed"); /* only reached if exec fails */
        _exit(127);
    }

    /* Parent: fork() returned the child's PID. Wait and decode. */
    int status;
    if (waitpid(p, &status, 0) < 0) {
        perror("waitpid");
        return 1;
    }
    decode_status(status);
    return 0;
}
