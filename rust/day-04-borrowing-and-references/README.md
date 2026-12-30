# Rust Day 4 — Borrowing and References (complete beginner)

Blog: Rust, Day 4: Borrowing and References — on
[Technical Babbling](https://loneshark99.github.io/) (see the
[Rust examples index](../README.md) for the direct post link).

Verified 2026-12-30: current stable Rust is **1.101.0** (released
2026-12-24; 2024 edition, pinned in `Cargo.toml`).
**Not compile-tested in the publishing environment** (no rustc/cargo
there) — docs-checked against the Rust Book ch. 4.2; your first
`cargo run` is the test.

## Run this example

```sh
cargo run
```

## Expected output

```text
length = 9, message still mine = borrowing
r1 = borrowing, r2 = borrowing
after shout_in_place: borrowing!
through r: borrowing!?
owner again: borrowing!?
done: borrowing!?
```

## The one idea today

A **reference** (`&message`) **borrows** a value: temporary permission
to use it without owning it. `&String` is a shared, read-only borrow —
many can exist at once. `&mut String` is a mutable borrow — it can
change the value, but while it is active it must be the *only* borrow:
**many readers XOR one writer**. A borrow ends at its last use, and
the owner is fully usable again afterward. Borrowers never free the
value; the owner still drops it at scope end (Day 3).

Java/C# equivalent: passing an object reference is the closest cousin,
but Java/C# let any number of references mutate the same object at any
time. Rust splits that one idea into two checked kinds — shared
(read-only, many) and mutable (exclusive, one) — and the compiler
rejects programs that mix them. C# `ref`/`in` parameters hint at this;
Rust applies it to every reference, not just parameters.

## Practice (small modifications, ~20 min)

1. Uncomment the first error block in `src/main.rs` (two `&mut` at
   once). Read the full error, then comment it back out. Say in one
   sentence which rule it broke.
2. Uncomment the second error block (mutating while a shared borrow
   is still used later). Fix it *without deleting the reader*: move
   the `println!("{reader}")` above the `push_str` line and watch it
   compile — the borrow ended at its last use.
3. Change `length` to take `&mut String` and try calling it with
   `&message`. Read the error, then change it back. Which borrow
   kind does a read-only function actually need?
4. In `shout_in_place`, change `"!"` to `"!!!"` and predict the full
   output before running.
5. Add a second shared borrow `r3` next to `r1`/`r2` and print all
   three. Then try adding `message.push_str("x")` while `r1` is
   still printed afterward — read that error too.
