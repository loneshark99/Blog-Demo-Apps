# C Day 1 — Pointers and the Memory Model

Blog: [C, Day 1: Pointers and the Memory Model](https://loneshark99.github.io/c/systems/2026/12/19/C-Day-1-Pointers-And-The-Memory-Model.html)

Verified 2026-12-19: C23 is the current standard (ISO/IEC 9899:2024, `-std=c23`).
Compile-tested in the publishing environment with clang 23.1.8 `-std=c23 -Wall -Wextra -pedantic`
and gcc 13.3.0 `-std=c2x` (GCC 13's spelling; GCC 14+ accepts `-std=c23`).

## Build and run

```sh
cc -std=c23 -Wall -Wextra -pedantic main.c -o pointers
./pointers
```

## Expected output (addresses will differ every run)

```text
x = 10, *px = 10
&x = 0x..., px = 0x..., &px = 0x...
after bump(px): x = 11
arr[0] = 10 at 0x... (p+0)
arr[1] = 20 at 0x... (p+1)
arr[2] = 30 at 0x... (p+2)
arr[3] = 40 at 0x... (p+3)
sizeof arr = 16, sizeof p = 8, sizeof *p = 4
*heap = 99 at 0x..., global_counter = 42 at 0x...
```

Notice: consecutive `arr` addresses differ by 4 (one `int`), `sizeof arr` knows the
whole array (16) but `sizeof p` is just an address (8 on 64-bit) — the length is gone
once an array decays to a pointer.

## Practice (~30 min)

1. Predict, then verify: print `p[2]`, `*(arr + 2)`, and `2[arr]`. Explain why all three work.
2. Add a function `void swap(int *a, int *b)` and swap `arr[0]` and `arr[3]` through pointers.
3. Remove the `free(heap)` and run under `valgrind ./pointers` (or `-fsanitize=address,leak`):
   read the leak report. Then restore it.
4. Explain out loud: in C# a `ref int` / in Java an object reference hides the address.
   What exactly does C expose that they hide, and what bug class does each hide?
