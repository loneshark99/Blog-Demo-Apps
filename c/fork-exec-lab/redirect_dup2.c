/* redirect_dup2.c - redirection is dup2() in the tweak window.
 *
 * Build: gcc -std=c17 -Wall -Wextra -pedantic -o redirect_dup2 redirect_dup2.c
 * Run:   ./redirect_dup2 && cat out.txt
 *
 * This is exactly what your shell does for `echo hi > out.txt`:
 * fork, open the file in the child, dup2 it onto stdout (fd 1), exec.
 * echo never knows its stdout is a file instead of a terminal.
 */
#define _POSIX_C_SOURCE 200809L
#include <fcntl.h>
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
        int fd = open("out.txt", O_WRONLY | O_CREAT | O_TRUNC, 0644);
        if (fd < 0) {
            perror("open");
            _exit(1);
        }
        dup2(fd, STDOUT_FILENO); /* fd 1 now points at out.txt */
        close(fd);
        execlp("echo", "echo", "this went to out.txt, not the terminal",
               (char *)NULL);
        perror("exec failed");
        _exit(127);
    }

    int status;
    waitpid(p, &status, 0);
    printf("parent: child done, check out.txt\n");
    return 0;
}
