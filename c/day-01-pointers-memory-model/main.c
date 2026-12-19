// Day 1: Pointers and the memory model
// C23 (ISO/IEC 9899:2024). Build: cc -std=c23 -Wall -Wextra -pedantic main.c -o pointers
// (GCC 13 spells the flag -std=c2x; GCC 14+/Clang accept -std=c23.)
#include <stdio.h>
#include <stdlib.h>

static int global_counter = 42;          // static storage: lives whole program

static void bump(int *p) {               // p is a copy of an address
    *p += 1;                             // writes through to caller's int
}

int main(void) {
    int x = 10;                          // automatic storage (stack)
    int *px = &x;                        // px holds x's address

    printf("x = %d, *px = %d\n", x, *px);
    printf("&x = %p, px = %p, &px = %p\n", (void *)&x, (void *)px, (void *)&px);

    bump(px);
    printf("after bump(px): x = %d\n", x);

    int arr[4] = {10, 20, 30, 40};       // contiguous block, no length stored
    int *p = arr;                        // decays to &arr[0]
    for (int i = 0; i < 4; i++) {
        printf("arr[%d] = %d at %p (p+%d)\n", i, *(p + i), (void *)(p + i), i);
    }
    printf("sizeof arr = %zu, sizeof p = %zu, sizeof *p = %zu\n",
           sizeof arr, sizeof p, sizeof *p);

    int *heap = malloc(sizeof *heap);    // heap: you own the lifetime
    if (heap == NULL) { perror("malloc"); return 1; }
    *heap = 99;
    printf("*heap = %d at %p, global_counter = %d at %p\n",
           *heap, (void *)heap, global_counter, (void *)&global_counter);
    free(heap);                          // exactly once; heap now dangles
    heap = NULL;                         // make the dangling state visible

    return 0;
}
