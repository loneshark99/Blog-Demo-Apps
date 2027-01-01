# C Day 4: Linked List with Raw Pointers

Blog post: C, Day 4: Linked List with Raw Pointers on [Technical Babbling](https://loneshark99.github.io/)

Verified 2027-01-01: **C23 (ISO/IEC 9899:2024)** is the current C standard.
Compile with `-std=c23` (GCC 13 spells the same mode `-std=c2x`; `-std=c23`
arrived in GCC 14). Compile-tested and run 2027-01-01 with clang 23.1.8
(`-std=c23 -Wall -Wextra -pedantic`, no warnings), gcc 13.3.0 (`-std=c2x`),
and gcc AddressSanitizer/UBSan (clean, exit 0).

## Files

- `main.c` — a singly linked list built from raw pointers only:
  `push_front`/`push_back`/`delete_first`/`reverse`/`free_list`, all using
  the pointer-to-pointer (`Node **`) idiom so head deletion needs no
  special case, with next saved before every `free`.

## Build and run

```sh
clang -std=c23 -Wall -Wextra -pedantic -g main.c -o main
# or: gcc -std=c2x -Wall -Wextra -pedantic -g main.c -o main
./main
```

Expected output (x86-64 Linux):

```text
built:    10 -> 20 -> 30 -> 40 -> NULL
length=4 sizeof Node=16 (int + padding + next*)
delete 20: removed
after:    10 -> 30 -> 40 -> NULL
delete 99: missing
delete head 10: removed
after:    30 -> 40 -> NULL
reversed: 40 -> 30 -> NULL
after free_list: head is NULL, length=0
done: head owns the chain, NULL ends it
```

Clean under sanitizers too:

```sh
gcc -std=c2x -Wall -Wextra -pedantic -g -fsanitize=address,undefined main.c -o main_asan
./main_asan   # same output, exit 0, no reports
```

## The rules

1. The head pointer owns the chain; each node's `next` owns the rest;
   `NULL` ends it. An empty list is just `head == NULL`.
2. Any function that can change the head takes `Node **head`. Passing
   `Node *head` gives it a copy; assigning to the copy changes nothing
   for the caller (the C version of forgetting `ref` in C#).
3. Pointer-to-pointer walk (`slot = &(*slot)->next`) always points at
   the pointer that points at the current node, so insert/delete at the
   head, middle, and tail are one code path, no dummy node needed.
4. Save `next` before `free`, every time. `free(cur); cur = cur->next;`
   reads freed memory. Splice around a victim first, then free it once.
5. After `free_list`, set `head = NULL`. A freed-but-not-nulled head is
   a dangling pointer waiting for the next traversal.
6. `push_front` is O(1), `push_back` is O(n) without a tail pointer,
   and traversal chases scattered heap nodes: pointer chasing is why
   arrays usually beat linked lists in practice despite worse insert
   asymptotics in the middle.

## Practice (~30 min)

1. Run `main.c` and trace `delete_first(&head, 10)` on paper: what does
   `slot` point at on each iteration, and why does head deletion need
   no special case?
2. Add `int contains(const struct Node *head, int value)` and
   `struct Node *find(...)` returning the node or `NULL`. Note `const`
   placement: the function must not mutate nodes through the pointer.
3. Add a tail pointer (`struct List { struct Node *head, *tail; }`) so
   `push_back` is O(1). What must `delete_first` and `reverse` now fix
   up, and what breaks if they do not?
4. Break it on purpose in a scratch copy: rewrite `free_list` as
   `free(cur); cur = cur->next;` and run under ASan. Read the
   heap-use-after-free report and name the exact line it blames.
5. Interview rep: reverse a list in place from memory (prev/cur/next),
   state the loop invariant out loud, then explain why
   `java.util.LinkedList` / C# `LinkedList<T>` rarely beat an array list
   even though middle insert is O(1) once you hold the node.

References: Beej's Guide to C Programming (linked lists), K&R *The C
Programming Language* ch. 6, `man 3 malloc`.
