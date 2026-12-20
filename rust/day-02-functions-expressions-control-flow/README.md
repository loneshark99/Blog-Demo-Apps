# Rust Day 2 — Functions, Expressions, and Control Flow (complete beginner)

Blog: [Rust, Day 2: Functions, Expressions, and Control Flow](https://loneshark99.github.io/rust/systems/2026/12/20/Rust-Day-2-Functions-Expressions-And-Control-Flow.html)

Verified 2026-12-20: current stable Rust is **1.100.1** (2024 edition, default since 1.85).
**Not compile-tested in the publishing environment** (no rustc/cargo there) — docs-checked
against the Rust Book ch. 3; your first `cargo run` is the test.

## Run this example

```sh
cargo run
```

## Expected output

```text
add(2, 3) = 5
is_even(7) = false
grade(82) = B
10 is even
loop broke with 30 after 3 attempts
countdown 3
countdown 2
countdown 1
sum 1..=4 = 10
score 82 -> B
score 95 -> A
score 67 -> keep practicing
```

## The one idea today

Almost everything in Rust is an **expression** (produces a value), not a
**statement** (just does something). The last expression in a function is its
return value — no `return` keyword, and critically **no semicolon**. `if`,
blocks, and even `loop` (via `break value`) produce values you can assign.
Java/C# equivalent: the ternary operator, generalized to whole blocks.

## Practice (small modifications, ~20 min)

1. Add a semicolon after `a + b` in `add`. Run it, read the full error
   ("mismatched types: expected i32, found ()"), then remove it. That `()`
   is Rust's "nothing" type, like `void` but a real value.
2. Change `1..=4` to `1..4` and predict the new sum before running.
3. Add a `fn square(n: i32) -> i32` and print `square(9)`. Then use it inside
   the `for` loop over `scores`: print `square(score)` for each score.
4. Change `grade`'s thresholds, then make the `else` arm return a number
   instead of a string. Read the error: both arms of an `if` expression must
   agree on type.
5. Make `loop` break with a different value (e.g. `attempts * 100`) and
   confirm `found` changes without touching the `println!`.
