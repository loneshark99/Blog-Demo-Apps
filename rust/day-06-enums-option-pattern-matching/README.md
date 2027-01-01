# Rust Day 6 — Enums, Option, and Pattern Matching (complete beginner)

Blog: Rust, Day 6: Enums, Option, and Pattern Matching — on
[Technical Babbling](https://loneshark99.github.io/) (see the
[Rust examples index](../README.md) for the direct post link).

Verified 2027-01-01: current stable Rust is **1.101.0** (released
2026-12-24; 2024 edition, pinned in `Cargo.toml`).
**Not compile-tested in the publishing environment** (no rustc/cargo
there) — docs-checked against the Rust Book ch. 6; your first
`cargo run` is the test.

## Run this example

```sh
cargo run
```

## Expected output

```text
quarter = 25 cents
total = 41 cents
quit
move to (10, 20)
write: hello
change color to rgb(255, 0, 128)
plus_one(Some(5)) = Some(6)
plus_one(None) = None
config value = 7
missing with fallback = 0
```

## The one idea today

A struct (Day 5) is AND: all fields together. An **enum** is OR:
exactly one of its **variants** at a time — and unlike Java/C#
enums, each variant can carry different data (`Write(String)`,
`Move { x: i32, y: i32 }`, `Quit` with nothing). **Pattern
matching** with `match` pulls that data back out, and the compiler
checks the match is **exhaustive** — every variant handled, or it
does not compile.

**`Option<T>`** is the standard library enum `None | Some(T)`:
Rust's replacement for `null`. `Option<i32>` is a different type
from `i32`, so a "maybe" value cannot be used until the `None`
case is handled — by `match`, by `if let` (one pattern only), or
by `unwrap_or(fallback)`.

Java/C# equivalent: a sealed class hierarchy / discriminated union
plus `switch` expressions with exhaustiveness checking, and
`Nullable<T>` / `Optional<T>` — except here it is the default way
to model "one of several shapes" and "maybe", not an add-on.

## Practice (small modifications, ~20 min)

1. Add a `HalfDollar` variant to `Coin` (50 cents). Do not touch
   `value_in_cents` first — run `cargo run`, read the
   non-exhaustive error, then fix the one place it points at.
   That error is the feature: new variant, compiler finds every
   match that must learn about it.
2. Add `Coin::HalfDollar` to the `coins` array and predict the
   new total before running.
3. Add a `Message::Resize { width: u32, height: u32 }` variant,
   add one to the `messages` array, and fix `describe` the same
   way. Notice you never wrote an `if` checking a type tag.
4. Change `plus_one` into `plus_ten`. Then call it on `None` and
   predict the output. Then rewrite its body using
   `x.map(|i| i + 10)` — `map` means "if Some, transform the
   inside; if None, stay None" (the `|i|` part is a closure,
   Rust's lambda; full treatment later).
5. Uncomment the two error lines at the bottom of `src/main.rs`,
   one at a time. For the `Option<i32>` one: the fix is not a
   cast, it is handling `None`. Write that fix with `match`,
   then again with `if let`, then again with `unwrap_or`.
