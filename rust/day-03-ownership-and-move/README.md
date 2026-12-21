# Rust Day 3 — Ownership and Move, Gently (complete beginner)

Blog: Rust, Day 3: Ownership and Move, Gently — on
[Technical Babbling](https://loneshark99.github.io/) (see the
[Rust examples index](../README.md) for the direct post link).

Verified 2026-12-21: current stable Rust is **1.100.1** (2024 edition, default since 1.85;
1.101.0 was still pre-release, due 2026-12-24).
**Not compile-tested in the publishing environment** (no rustc/cargo there) — docs-checked
against the Rust Book ch. 4.1; your first `cargo run` is the test.

## Run this example

```sh
cargo run
```

## Expected output

```text
s2 = hello
original = rust, copied = rust
x = 5, y = 5
inside function, I own: ownership (9 bytes)
back in main: ownership
after shout: ownership!
temp = only inside this block
done: s2 still owned here = hello
```

## The one idea today

Every value has exactly **one owner** — the variable responsible for it.
Assigning a `String` to another variable **moves** ownership: the old
variable becomes unusable (using it is a compile error, not a runtime
surprise). When the owner goes out of scope, the value is **dropped**
(freed) automatically, right at the closing brace.

Java/C# equivalent: there is none directly — the garbage collector lets
many references point at one object and frees it whenever. Rust trades
that freedom for determinism: one owner, freed at a known point, no GC
pauses, no manual `free()` like C. Small plain types (`i32`, `bool`,
`char`) are `Copy`: assignment copies them and both variables stay
usable. `clone()` is the explicit, visible-cost way to copy heap data.

## Practice (small modifications, ~20 min)

1. Uncomment `println!("s1 = {s1}");` in `src/main.rs`. Run it, read the
   full error ("borrow of moved value"), then comment it back out.
   That error is the whole lesson — say in one sentence why `s1` is dead.
2. Fix that line *without* deleting it: change `let s2 = s1;` to use
   `clone()` so both `s1` and `s2` print. Notice you had to write the
   copy explicitly.
3. Change `let x = 5;` to a `String` and watch the `x`/`y` print break.
   Then change it back. Which types moved, which copied?
4. In `shout`, change `"!"` to `"!!!"` and predict the output before
   running. Then remove `mut` from `shout`'s parameter, read the error,
   and put it back.
5. Move the `temp` println to *after* its closing brace. Read the error,
   then move it back inside. That brace is where `temp` gets dropped.
