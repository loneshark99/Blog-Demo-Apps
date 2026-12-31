# C Day 3: Structs, Arrays, and Strings as char*

Blog post: C, Day 3: Structs, Arrays, and Strings as char* on [Technical Babbling](https://loneshark99.github.io/)

Verified 2026-12-31: **C23 (ISO/IEC 9899:2024)** is the current C standard.
Compile with `-std=c23` (GCC 13 spells the same mode `-std=c2x`; `-std=c23`
arrived in GCC 14). Compile-tested and run 2026-12-31 with clang 23.1.8
(`-std=c23 -Wall -Wextra -pedantic`, no warnings), gcc 13.3.0 (`-std=c2x`),
and gcc AddressSanitizer/UBSan (clean, exit 0).

## Files

- `main.c` — struct layout/padding (`offsetof` traced), struct copy vs
  pointer mutation, array decay and the (pointer, length) convention,
  array-of-structs stride, mutable `char[]` vs `const char *` literal, and
  bounded copy with `snprintf` truncation detection.

## Build and run

```sh
clang -std=c23 -Wall -Wextra -pedantic -g main.c -o main
# or: gcc -std=c2x -Wall -Wextra -pedantic -g main.c -o main
./main
```

Expected output (x86-64 Linux; padding follows the platform ABI):

```text
sizeof BadLayout=24 (tag@0 value@8 count@16)
sizeof GoodLayout=16 (value@0 count@8 tag@12)
copy vs pointer: a=(3,40) b=(99,4)
array: sizeof scores=20 sizeof scores[0]=4 count=5 sum=150
indexing is pointer arithmetic: scores[2]=30 *(scores+2)=30
points[2]=(3,4) stride=8 bytes
string: name=yash sizeof name=5 strlen(name)=4 literal=Yash
snprintf into 6 bytes: "strea" would_write=9 truncated=yes
done: layout, decay, and the '\0' promise
```

Clean under sanitizers too:

```sh
gcc -std=c2x -Wall -Wextra -pedantic -g -fsanitize=address,undefined main.c -o main_asan
./main_asan   # same output, exit 0, no reports
```

## The rules

1. Struct members keep declaration order; alignment inserts padding.
   Order fields largest-first to shrink the struct. Never assume a layout
   across compilers/ABIs — use `sizeof`/`offsetof`, and serialize explicitly
   for files/network (padding bytes are not a wire format).
2. Struct assignment copies every member (shallow: pointer members still
   point at shared data). `p->x` mutates the original through a pointer.
3. Arrays store no length and decay to `&arr[0]` in most expressions.
   `sizeof arr / sizeof arr[0]` works only where the array itself is in
   scope, never on a function parameter. Pass length explicitly.
4. A C string is a `char` array plus a `'\0'` terminator promise.
   `char buf[] = "..."` is mutable storage you own; `const char *p = "..."`
   points at a literal you must not modify.
5. Bounded copies only: `snprintf(dst, sizeof dst, ...)` and check the
   return value (`>= sizeof dst` means truncated). No `strcpy`/`strcat`.

## Practice (~30 min)

1. Run `main.c`. Predict every `sizeof`/`offsetof` before looking, then
   reorder `BadLayout` yourself and confirm you get 16.
2. Add `struct Record { char name[16]; int score; };`, make an array of 3,
   fill names with `snprintf`, print them. Note: the name bytes live inside
   each struct (embedded), unlike a `char *name` member that only points.
3. Write `size_t my_strlen(const char *s)` by walking to `'\0'`, and
   `void reverse(char *s)` in place with two pointers. Test both ASan-clean.
4. Break it on purpose in a scratch copy: write `char *p = "Yash"; p[0]='y';`
   and observe the crash/UB; then remove the `'\0'` from a small array and
   watch `printf("%s", ...)` run past the end under ASan.
5. Interview rep: explain why `sizeof` on an array parameter gives 8, why
   field order changes struct size, and how C# `struct`/`string` and Java
   arrays hide each of these.

References: Beej's Guide to C Programming (structs, arrays, strings),
K&R *The C Programming Language* ch. 5-6, `man 3 snprintf`, `man 3 strlen`.
