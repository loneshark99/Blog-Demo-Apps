/* kill_child.c - reproduce exit 137 in miniature.
 *
 * Build: gcc -std=c17 -Wall -Wextra -pedantic -o kill_child kill_child.c
 * Run:   ./kill_child
 *
 * The child sleeps; the parent SIGKILLs it (signal 9), exactly what the
 * kernel OOM killer did to the JVM in the 1 GB Flink/Paimon pod.
 * waitpid() reports "killed by signal 9"; a shell would print 128+9=137.
 */
#define _POSIX_C_SOURCE 200809L
#include <signal.h>
#include <stdio.h>
#include <sys/types.h>
#include <sys/wait.h>
#include <unistd.h>

int main(void)
{
    pid_t p = fork();
    if (p < 0) {
        perror("fork");
        return 1;
    }
    if (p == 0) {
        printf("child pid=%d sleeping; parent will SIGKILL me\n",
               (int)getpid());
        fflush(stdout);
        sleep(30); /* never finishes */
        _exit(0);
    }

    sleep(1);
    printf("parent pid=%d sending SIGKILL (9) to child %d\n",
           (int)getpid(), (int)p);
    kill(p, SIGKILL);

    int status;
    waitpid(p, &status, 0);
    if (WIFSIGNALED(status)) {
        int sig = WTERMSIG(status);
        printf("parent: child killed by signal=%d, shell-style=%d\n",
               sig, 128 + sig);
        printf("That 137 is what kubectl showed for the OOMKilled pod.\n");
    } else if (WIFEXITED(status)) {
        printf("parent: child exited code=%d (unexpected)\n",
               WEXITSTATUS(status));
    }
    return 0;
}
