// C Day 2: malloc/free and manual ownership
// Verified 2026-12-21: C23 (ISO/IEC 9899:2024) is the current standard.
// Build: clang -std=c23 -Wall -Wextra -pedantic -g main.c -o main
//        gcc   -std=c2x -Wall -Wextra -pedantic -g main.c -o main   (GCC 13 spelling)
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

// Ownership rule: whoever mallocs, documents who frees.
// make_greeting TRANSFERS ownership to the caller: caller must free() once.
static char *make_greeting(const char *name) {
    size_t len = strlen("hello, ") + strlen(name) + 1; // +1 for '\0'
    char *buf = malloc(len);                           // uninitialized bytes
    if (buf == NULL) return NULL;                      // malloc can fail: check
    snprintf(buf, len, "hello, %s", name);
    return buf; // ownership moves to caller
}

int main(void) {
    // 1) malloc: uninitialized. calloc: zero-initialized.
    int *scores = calloc(4, sizeof *scores);
    if (scores == NULL) { perror("calloc"); return 1; }
    printf("calloc zeroes: %d %d %d %d\n",
           scores[0], scores[1], scores[2], scores[3]);

    for (int i = 0; i < 4; i++) scores[i] = (i + 1) * 10;

    // 2) realloc may MOVE the block. Always use a temp pointer:
    //    scores = realloc(scores, ...) leaks the old block if it returns NULL.
    int *grown = realloc(scores, 8 * sizeof *grown);
    if (grown == NULL) { perror("realloc"); free(scores); return 1; }
    scores = grown; // old address is now dangling; never touch it again
    for (int i = 4; i < 8; i++) scores[i] = (i + 1) * 10;
    printf("after realloc grow to 8: %d %d %d %d %d %d %d %d\n",
           scores[0], scores[1], scores[2], scores[3],
           scores[4], scores[5], scores[6], scores[7]);

    free(scores);
    scores = NULL; // free() does not clear your pointer; NULL makes reuse visible
    printf("after free + NULL: scores == NULL is %s\n",
           scores == NULL ? "true" : "false");
    free(scores); // free(NULL) is a defined no-op, safe

    // 3) Ownership transfer across a function boundary.
    char *greeting = make_greeting("Yash");
    if (greeting == NULL) { perror("malloc"); return 1; }
    printf("%s (len=%zu, caller owns it now)\n", greeting, strlen(greeting));
    free(greeting);
    greeting = NULL;

    printf("done: every malloc freed exactly once, no dangling use\n");
    return 0;
}
