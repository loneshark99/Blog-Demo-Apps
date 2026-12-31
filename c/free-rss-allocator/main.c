// Why free() doesn't lower RSS: allocator caching vs the OS kernel.
//
// Allocates many small blocks (below glibc's mmap threshold, so they come
// from the heap arena), touches every page, then frees 15 of every 16.
// The surviving block on each page pins that page: RSS stays at the
// high-water mark even though ~94% of the memory is freed. Re-allocating
// reuses the cache (plateau = caching, not a leak), and malloc_trim(0)
// finally hands the free pages back.
//
// Build: gcc -std=c2x -Wall -Wextra -pedantic -O2 main.c -o free_rss
//        (GCC 13 spelling; clang/newer GCC: -std=c23)
// Run:   ./free_rss
#define _GNU_SOURCE
#include <malloc.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static long rss_kb(void) {
    FILE *f = fopen("/proc/self/status", "r");
    if (!f) return -1;
    char line[256];
    long kb = -1;
    while (fgets(line, sizeof line, f)) {
        if (sscanf(line, "VmRSS: %ld kB", &kb) == 1) break;
    }
    fclose(f);
    return kb;
}

int main(void) {
    enum { N = 200000, SZ = 256 };  // ~51 MB of small blocks
    char **blocks = malloc((size_t)N * sizeof *blocks);
    if (!blocks) return 1;

    printf("start:                 RSS = %ld kB\n", rss_kb());

    for (int i = 0; i < N; i++) {
        blocks[i] = malloc(SZ);
        if (!blocks[i]) { fprintf(stderr, "malloc failed at %d\n", i); return 1; }
        memset(blocks[i], 1, SZ);  // touch pages so they become resident
    }
    printf("after malloc:          RSS = %ld kB\n", rss_kb());

    // Free 15 of every 16 blocks. Each survivor pins its page, so the
    // allocator cannot return those pages to the OS.
    for (int i = 0; i < N; i++)
        if (i % 16 != 0) free(blocks[i]);
    printf("after freeing 15/16:   RSS = %ld kB  <- stays high: pinned pages\n",
           rss_kb());

    // Reuse: allocating the same pattern again reuses the cached space.
    // RSS plateaus instead of climbing -- caching, not a leak.
    for (int i = 0; i < N; i++) {
        if (i % 16 != 0) {
            blocks[i] = malloc(SZ);
            memset(blocks[i], 2, SZ);
        }
    }
    printf("after re-malloc:       RSS = %ld kB  <- plateau, no growth\n",
           rss_kb());

    for (int i = 0; i < N; i++) free(blocks[i]);
    printf("after freeing all:     RSS = %ld kB  <- allocator cache\n",
           rss_kb());

    int trimmed = malloc_trim(0);
    printf("after malloc_trim(0) (returned %d): RSS = %ld kB\n",
           trimmed, rss_kb());

    free(blocks);
    return 0;
}
