// C Day 4: Linked list with raw pointers
// Verified 2027-01-01: C23 (ISO/IEC 9899:2024), -std=c23
// (GCC 13 spells the same mode -std=c2x).
//
// The list is nothing but heap nodes and addresses: the head pointer owns
// the chain, each node's next owns the rest, and NULL ends it. Every
// operation is pointer surgery plus Day 2 ownership discipline.

#include <stdio.h>
#include <stdlib.h>

struct Node {
    int value;
    struct Node *next;  // self-reference: a struct cannot contain itself,
                        // but it can contain a pointer to itself
};

// Push at the front: O(1). Takes Node** because it must change the
// caller's head pointer, not just a copy of it. Returns 0 on OOM.
static int push_front(struct Node **head, int value)
{
    struct Node *node = malloc(sizeof *node);
    if (node == nullptr) {
        return 0;
    }
    node->value = value;
    node->next = *head;  // new node adopts the old chain
    *head = node;        // head now owns the new node
    return 1;
}

// Append at the back: O(n) without a tail pointer. The pointer-to-pointer
// walk lands on the slot that is NULL (head itself when empty, or the
// last node's next), so empty and non-empty take the same path.
static int push_back(struct Node **head, int value)
{
    struct Node **slot = head;
    while (*slot != nullptr) {
        slot = &(*slot)->next;
    }
    struct Node *node = malloc(sizeof *node);
    if (node == nullptr) {
        return 0;
    }
    node->value = value;
    node->next = nullptr;
    *slot = node;
    return 1;
}

static void print_list(const char *label, const struct Node *head)
{
    printf("%s", label);
    for (const struct Node *cur = head; cur != nullptr; cur = cur->next) {
        printf(" %d ->", cur->value);
    }
    printf(" NULL\n");
}

static size_t length(const struct Node *head)
{
    size_t n = 0;
    for (const struct Node *cur = head; cur != nullptr; cur = cur->next) {
        n++;
    }
    return n;
}

// Delete the first node with this value. Pointer-to-pointer again: slot
// always points at the pointer that points at cur, so deleting the head
// needs no special case. Save next BEFORE free; after free, cur is gone.
static int delete_first(struct Node **head, int value)
{
    struct Node **slot = head;
    while (*slot != nullptr && (*slot)->value != value) {
        slot = &(*slot)->next;
    }
    if (*slot == nullptr) {
        return 0;  // not found, list unchanged
    }
    struct Node *victim = *slot;
    *slot = victim->next;  // splice around the victim first
    free(victim);          // then release it, exactly once
    return 1;
}

// Reverse in place: three pointers, no allocation. Invariant at the top
// of each iteration: prev is the reversed prefix, cur is the rest.
static void reverse(struct Node **head)
{
    struct Node *prev = nullptr;
    struct Node *cur = *head;
    while (cur != nullptr) {
        struct Node *next = cur->next;  // save before overwriting
        cur->next = prev;
        prev = cur;
        cur = next;
    }
    *head = prev;
}

// Free every node. The classic bug is free(cur); cur = cur->next, which
// reads freed memory. Save next first, every time.
static void free_list(struct Node **head)
{
    struct Node *cur = *head;
    while (cur != nullptr) {
        struct Node *next = cur->next;
        free(cur);
        cur = next;
    }
    *head = nullptr;  // no dangling head left behind
}

int main(void)
{
    struct Node *head = nullptr;  // empty list: head owns nothing

    // Build 10 -> 20 -> 30: push_front prepends, so insert in reverse,
    // then prove push_back appends.
    if (!push_front(&head, 30) || !push_front(&head, 20) ||
        !push_front(&head, 10) || !push_back(&head, 40)) {
        fprintf(stderr, "out of memory\n");
        free_list(&head);
        return 1;
    }
    print_list("built:   ", head);
    printf("length=%zu sizeof Node=%zu (int + padding + next*)\n",
           length(head), sizeof(struct Node));

    printf("delete 20: %s\n", delete_first(&head, 20) ? "removed" : "missing");
    print_list("after:   ", head);
    printf("delete 99: %s\n", delete_first(&head, 99) ? "removed" : "missing");
    printf("delete head 10: %s\n",
           delete_first(&head, 10) ? "removed" : "missing");
    print_list("after:   ", head);

    reverse(&head);
    print_list("reversed:", head);

    free_list(&head);
    printf("after free_list: head is %s, length=%zu\n",
           head == nullptr ? "NULL" : "dangling", length(head));
    printf("done: head owns the chain, NULL ends it\n");
    return 0;
}
