# Rust Day 5 — Structs and impl Methods (complete beginner)

Blog: Rust, Day 5: Structs and impl Methods — on
[Technical Babbling](https://loneshark99.github.io/) (see the
[Rust examples index](../README.md) for the direct post link).

Verified 2026-12-31: current stable Rust is **1.101.0** (released
2026-12-24; 2024 edition, pinned in `Cargo.toml`).
**Not compile-tested in the publishing environment** (no rustc/cargo
there) — docs-checked against the Rust Book ch. 5; your first
`cargo run` is the test.

## Run this example

```sh
cargo run
```

## Expected output

```text
rect1 is 30 x 50
rect1 area = 1500
rect1 can hold rect2: true
rect3 is 30 x 20, area = 600
rect4 scaled: 6 x 8, area = 48
```

## The one idea today

A **struct** groups named **fields** into one type (`struct Rectangle
{ width: u32, height: u32 }`). An **`impl` block** attaches behavior
to that type, separately from the data. Inside `impl`, a function
whose first parameter is `&self` is a **method** (called with dot
syntax, borrows the value read-only — Day 4); `&mut self` may change
it; a function with no `self` is an **associated function**, called
as `Rectangle::new(..)` — that is Rust's constructor pattern, since
there is no `new` keyword. Every field must be initialized at
creation; there are no null/default fields.

Java/C# equivalent: a class split in two — fields in `struct`,
methods in `impl`. No inheritance, no `null`, no per-field
mutability (the whole variable is `mut` or not), and the method's
borrow kind (`&self` / `&mut self` / `self`) is written out instead
of implied.

## Practice (small modifications, ~20 min)

1. Add a `perimeter(&self) -> u32` method (2 × (width + height))
   and print it for `rect1`. Predict the number first.
2. Add an associated function `square(size: u32) -> Self` that
   builds a square, and make one. Call it with `::`, not `.` —
   then try `.` and read the error.
3. Uncomment the three error lines at the bottom of `src/main.rs`,
   one at a time. For the `println!("{}", rect1)` one, fix it the
   Rust way: put `#[derive(Debug)]` above the struct and print
   with `{:?}`. (Derive = compiler writes the printing code.)
4. Change `can_hold` to use `>=` instead of `>`. Make `rect2` the
   same size as `rect1` and predict the new result before running.
5. Add a `name: String` field to `Rectangle`, fix every creation
   site the compiler points at, then try struct update syntax
   (`..rect1`) again and read what happens to `rect1.name`
   afterward — which Day 3 rule just bit you?
