// C Day 3: structs, arrays, and strings as char*
// Verified 2026-12-31: C23 (ISO/IEC 9899:2024) is the current standard.
// Build: clang -std=c23 -Wall -Wextra -pedantic -g main.c -o main
//        gcc   -std=c2x -Wall -Wextra -pedantic -g main.c -o main   (GCC 13 spelling)
#include <stddef.h> // offsetof, size_t
#include <stdio.h>
#include <string.h>

// Layout is the lesson: members keep declaration order, each aligned to its
// own alignment, with padding inserted. Reordering fields shrinks the struct.
struct BadLayout {
    char tag;    // offset 0, then 7 bytes of padding
    double value; // offset 8
    int count;   // offset 16, then 4 bytes of tail padding
};               // sizeof = 24

struct GoodLayout {
    double value; // offset 0
    int count;    // offset 8
    char tag;     // offset 12, then 3 bytes of tail padding
};                // sizeof = 16

struct Point {
    int x;
    int y;
};

// An array parameter is really a pointer: it has decayed, and the length is
// gone. That is why C functions take (pointer, length) pairs everywhere.
// Bounded string copy: returns snprintf's would-have-written length, so the
// caller detects truncation with return >= dst_size. Never use strcpy/strcat.
static int copy_bounded(char *dst, size_t dst_size, const char *src) {
    return snprintf(dst, dst_size, "%s", src);
}

static int sum(const int *values, size_t n) {
    int total = 0;
    for (size_t i = 0; i < n; i++) total += values[i]; // == *(values + i)
    return total;
}

int main(void) {
    // 1) Struct layout and padding.
    printf("sizeof BadLayout=%zu (tag@%zu value@%zu count@%zu)\n",
           sizeof(struct BadLayout), offsetof(struct BadLayout, tag),
           offsetof(struct BadLayout, value), offsetof(struct BadLayout, count));
    printf("sizeof GoodLayout=%zu (value@%zu count@%zu tag@%zu)\n",
           sizeof(struct GoodLayout), offsetof(struct GoodLayout, value),
           offsetof(struct GoodLayout, count), offsetof(struct GoodLayout, tag));

    // 2) Struct assignment copies the whole value (like a C# struct, unlike a
    //    Java/C# class reference). Through a pointer, -> reaches the original.
    struct Point a = {.x = 3, .y = 4};
    struct Point b = a; // copy: b is independent storage
    b.x = 99;
    struct Point *p = &a;
    p->y = 40; // same as (*p).y = 40; mutates a itself
    printf("copy vs pointer: a=(%d,%d) b=(%d,%d)\n", a.x, a.y, b.x, b.y);

    // 3) Arrays: contiguous elements, no length stored, decay to &arr[0].
    int scores[5] = {10, 20, 30, 40, 50};
    printf("array: sizeof scores=%zu sizeof scores[0]=%zu count=%zu sum=%d\n",
           sizeof scores, sizeof scores[0],
           sizeof scores / sizeof scores[0], sum(scores, 5));
    printf("indexing is pointer arithmetic: scores[2]=%d *(scores+2)=%d\n",
           scores[2], *(scores + 2));

    // Array of structs: stride is sizeof(struct Point), padding included.
    struct Point points[3] = {{0, 0}, {1, 2}, {3, 4}};
    printf("points[2]=(%d,%d) stride=%zu bytes\n",
           points[2].x, points[2].y, sizeof points[0]);

    // 4) Strings: a char array plus a promise that a '\0' ends it.
    char name[] = "Yash";          // mutable array, owns its 5 bytes
    const char *literal = "Yash";  // pointer to a string literal: do not modify
    name[0] = 'y';                 // fine: name is our array
    printf("string: name=%s sizeof name=%zu strlen(name)=%zu literal=%s\n",
           name, sizeof name, strlen(name), literal);

    // Bounded copy with truncation detection: snprintf returns the length it
    // WOULD have written, so >= buffer size means truncation happened.
    char small[6];
    int would = copy_bounded(small, sizeof small, "streaming");
    printf("snprintf into 6 bytes: \"%s\" would_write=%d truncated=%s\n",
           small, would, would >= (int)sizeof small ? "yes" : "no");

    printf("done: layout, decay, and the '\\0' promise\n");
    return 0;
}
