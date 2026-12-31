# Why free() Doesn't Lower RSS

Companion code for the Technical Babbling post
[Why free() Doesn't Lower RAM Usage: Allocators vs. the OS Kernel](https://loneshark99.github.io/c/systems/2026/12/31/Why-Free-Doesnt-Lower-Ram-Usage.html).

`main.c` allocates 200,000 small blocks (~51 MB, below glibc's mmap
threshold so they come from the heap arena), touches every page, frees
15 of every 16 blocks, re-allocates, frees everything, and calls
`malloc_trim(0)`, printing RSS from `/proc/self/status` at each step.

## Build and run

```bash
gcc -std=c2x -Wall -Wextra -pedantic -O2 main.c -o free_rss   # GCC 13 spelling
# clang / newer GCC: -std=c23
./free_rss
```

Verified 2026-12-31: C23 (ISO/IEC 9899:2024) current; compile-tested and
run with gcc 13.3.0 (`-std=c2x`) and clang (`-std=c23`), no warnings;
AddressSanitizer + LeakSanitizer clean (exit 0, no leaks reported) even
though RSS stays high mid-run — that is the point.

## Expected output (numbers vary by machine)

```text
start:                 RSS = 1428 kB
after malloc:          RSS = 56496 kB
after freeing 15/16:   RSS = 56496 kB  <- stays high: pinned pages
after re-malloc:       RSS = 56496 kB  <- plateau, no growth
after freeing all:     RSS = 3504 kB  <- allocator cache
after malloc_trim(0) (returned 1): RSS = 3376 kB
```

Read it as: freeing 94% of the blocks moved RSS by zero, because each
surviving block pins its page. Re-allocating the same pattern did not
grow RSS — the allocator reused its cache. That plateau is healthy
caching; a leak would climb on every cycle. Freeing *everything* let
glibc trim the now-contiguous heap top, and `malloc_trim(0)` handed
back the rest.

## Practice

1. Change the keep pattern from every 16th block to every 2nd, then to
   none. Predict RSS after the partial free before running.
2. Raise `SZ` to 200000 (above the 128 KiB mmap threshold) and lower
   `N` to 500. Watch RSS drop on free — those blocks were `mmap`'d
   individually and `munmap`'d on free.
3. Run under `valgrind --leak-check=full ./free_rss` or the ASan build
   and confirm: 0 bytes lost, despite the high RSS plateau.
