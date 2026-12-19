/* env_child.c - the tweak window: change env in the child only.
 *
 * Build: gcc -std=c17 -Wall -Wextra -pedantic -o env_child env_child.c
 * Run:   MYVAR=original ./env_child
 *
 * Between fork and exec the child calls setenv(). The exec'd program
 * sees the new value; the parent's environment is untouched, because
 * fork gave the child its own copy of memory.
 */
#define _POSIX_C_SOURCE 200809L
#include <stdio.h>
#include <stdlib.h>
#include <sys/types.h>
#include <sys/wait.h>
#include <unistd.h>

int main(void)
{
    printf("parent before fork: MYVAR=%s\n",
           getenv("MYVAR") ? getenv("MYVAR") : "(unset)");
    fflush(stdout);

    pid_t p = fork();
    if (p < 0) {
        perror("fork");
        return 1;
    }
    if (p == 0) {
        setenv("MYVAR", "changed-in-child", 1); /* tweak window */
        execlp("sh", "sh", "-c", "echo \"exec'd sh sees MYVAR=$MYVAR\"",
               (char *)NULL);
        perror("exec failed");
        _exit(127);
    }

    int status;
    waitpid(p, &status, 0);
    printf("parent after wait:  MYVAR=%s (unchanged)\n",
           getenv("MYVAR") ? getenv("MYVAR") : "(unset)");
    return 0;
}
