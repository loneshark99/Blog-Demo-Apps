# C Day 2: malloc/free and Manual Ownership

Blog post: C, Day 2: malloc/free and Manual Ownership on [Technical Babbling](https://loneshark99.github.io/)

Verified 2026-12-30: **C23 (ISO/IEC 9899:2024)** is the current C standard.
Compile with `-std=c23` (GCC 13 spells the same mode `-std=c2x`; `-std=c23`
arrived in GCC 14). Compile-tested and run 2026-12-21, re-verified 2026-12-30 with clang 23.1.8
(`-std=c23`) and gcc 13.3.0 (`-std=c2x`), plus gcc AddressSanitizer/UBSan.

## Files

- `main.c` — the clean ownership discipline: `calloc` zeroes, `realloc` growth
  via a temp pointer, `free` + `NULL`, and ownership transfer from a function
  to its caller.
- `buggy.c` — the three classic bugs on purpose: use-after-free, double-free,
  leak. Run each under AddressSanitizer and read the report.

## Build and run

```sh
clang -std=c23 -Wall -Wextra -pedantic -g main.c -o main
# or: gcc -std=c2x -Wall -Wextra -pedantic -g main.c -o main
./main
```

Expected output:

```text
calloc zeroes: 0 0 0 0
after realloc grow to 8: 10 20 30 40 50 60 70 80
after free + NULL: scores == NULL is true
hello, Yash (len=11, caller owns it now)
done: every malloc freed exactly once, no dangling use
```

Clean under sanitizers too:

```sh
gcc -std=c2x -Wall -Wextra -pedantic -g -fsanitize=address,undefined main.c -o main_asan
./main_asan   # same output, exit 0, no reports
```

## The bugs, caught

```sh
gcc -std=c2x -Wall -Wextra -pedantic -g -fsanitize=address,undefined buggy.c -o buggy
./buggy uaf     # ERROR: AddressSanitizer: heap-use-after-free
./buggy double  # ERROR: AddressSanitizer: attempting double-free
./buggy leak    # ERROR: LeakSanitizer: detected memory leaks (256 bytes)
```

Without ASan all three are undefined behavior: they may crash, print garbage,
or appear to work while corrupting the heap. That "appears to work" is why
use-after-free ships to production.

## The ownership rules

1. Every `malloc`/`calloc`/`realloc` result is checked for `NULL`.
2. Exactly one owner frees each block, exactly once. Document transfers.
3. `free(p); p = NULL;` — `free` does not clear your pointer; you do.
4. `realloc` through a temp pointer; on failure the old block is still yours.
5. `free(NULL)` is a safe no-op.

## Practice (~30 min)

1. Run `main.c`, then build it with ASan and confirm zero reports.
2. Run all three `buggy` modes. For each, say out loud: which line broke
   ownership, and what the pointer held after the bug (address kept, object gone).
3. Write `int *dup_ints(const int *src, size_t n)` that returns a heap copy
   (caller frees). Test: copy `{5,6,7}`, print, free, ASan-clean.
4. Break it on purpose: remove one `free` from your test and read the
   LeakSanitizer report until you can predict it before running.
5. Interview rep: explain why `p = realloc(p, bigger)` is a leak waiting to
   happen, and what C# `IDisposable`/Java try-with-resources automate that
   C leaves to you.

References: Beej's Guide to C Programming (memory allocation chapter),
K&R *The C Programming Language* ch. 5-6, `man 3 malloc`.
