// C Day 2 companion: the three classic ownership bugs, on purpose.
// Build WITH AddressSanitizer so each bug is caught deterministically:
//   gcc   -std=c2x -Wall -Wextra -pedantic -g -fsanitize=address,undefined buggy.c -o buggy
//   clang -std=c23 -Wall -Wextra -pedantic -g -fsanitize=address,undefined buggy.c -o buggy
// Run one bug at a time: ./buggy uaf | ./buggy double | ./buggy leak
// Without ASan these are undefined behavior: may crash, may "work", may corrupt.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

int main(int argc, char **argv) {
    const char *mode = argc > 1 ? argv[1] : "uaf";

    if (strcmp(mode, "uaf") == 0) {
        int *p = malloc(sizeof *p);
        *p = 42;
        free(p);              // p now dangles: address kept, object gone
        printf("use-after-free reads: %d\n", *p); // UB; ASan: heap-use-after-free
    } else if (strcmp(mode, "double") == 0) {
        int *p = malloc(sizeof *p);
        free(p);
        free(p);              // UB; ASan: attempting double-free
        printf("double free survived (without ASan, maybe)\n");
    } else if (strcmp(mode, "leak") == 0) {
        int *p = malloc(64 * sizeof *p); // never freed, pointer lost at exit
        p[0] = 7;
        printf("leaked block first value: %d\n", p[0]);
        // ASan LeakSanitizer reports the leak at exit (Linux).
    } else {
        fprintf(stderr, "usage: %s uaf|double|leak\n", argv[0]);
        return 2;
    }
    return 0;
}
