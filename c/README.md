# C — Working Examples

Runnable C examples for the 10-day C series on [Technical Babbling](https://loneshark99.github.io/).
Refresher pace (Yash did C as a kid): fast through syntax, deep on the memory model and Linux syscalls.

Verified 2027-01-01: C23 (ISO/IEC 9899:2024) is the current standard; compile with
`-std=c23 -Wall -Wextra -pedantic` (GCC 13 spells it `-std=c2x`).

| Day | Topic | Blog post | Example |
|-----|-------|-----------|---------|
| 1 | Pointers and the memory model | [Day 1 post](https://loneshark99.github.io/c/systems/2026/12/19/C-Day-1-Pointers-And-The-Memory-Model.html) | [`day-01-pointers-memory-model/`](day-01-pointers-memory-model/) |
| 2 | malloc/free and manual ownership | [Day 2 post](https://loneshark99.github.io/c/systems/2026/12/30/C-Day-2-Malloc-Free-And-Manual-Ownership.html) | [`day-02-malloc-free-ownership/`](day-02-malloc-free-ownership/) |
| 3 | Structs, arrays, strings as char* | [Day 3 post](https://loneshark99.github.io/c/systems/2026/12/31/C-Day-3-Structs-Arrays-And-Strings.html) | [`day-03-structs-arrays-strings/`](day-03-structs-arrays-strings/) |
| 4 | Linked list with raw pointers | [Day 4 post](https://loneshark99.github.io/c/systems/2027/01/01/C-Day-4-Linked-List-With-Raw-Pointers.html) | [`day-04-linked-list-raw-pointers/`](day-04-linked-list-raw-pointers/) |
| 5 | File I/O and file descriptors | _coming_ | _coming_ |
| 6 | fork/exec/waitpid: tiny shell | _coming_ | _coming_ |
| 7 | Pipes and dup2 | _coming_ | _coming_ |
| 8 | mmap and a mini malloc | _coming_ | _coming_ |
| 9 | Sockets: TCP echo server | _coming_ | _coming_ |
| 10 | epoll event loop | _coming_ | _coming_ |

Each day's folder has its own README with build/run commands, expected output, and practice.
References: Beej's Guide to C Programming, Beej's Guide to Network Programming, K&R.
