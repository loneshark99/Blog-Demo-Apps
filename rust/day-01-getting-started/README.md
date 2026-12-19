# Rust Day 1 — Getting Started (complete beginner)

Blog: [Rust, Day 1: Getting Started](https://loneshark99.github.io/rust/systems/2026/12/19/Rust-Day-1-Getting-Started.html)

Verified 2026-12-19: current stable Rust is **1.100.1** (2024 edition, default since 1.85).
**Not compile-tested in the publishing environment** (no rustc/cargo there) — docs-checked
against the Rust Book ch. 1-3; your first `cargo run` is the test.

## Setup (once)

```sh
# Install rustup from https://rustup.rs, then:
rustup update stable
rustc --version   # expect 1.100.1 or newer
cargo --version
```

## Run this example

```sh
cargo run
```

Or start your own from zero (what `cargo new` generates):

```sh
cargo new hello_rust
cd hello_rust
cargo run        # prints Hello, world!
```

## Expected output

```text
Hello, Rust!
Yash has 15 years of Java/C# behind him
counter = 1
total = 59.97
beginner = true, initial = Y
spaces = 3
```

## Practice (small modifications, ~20 min)

1. Change `name` and `years_java` to your own values; add a line printing both in one `println!`.
2. Remove `mut` from `counter`. Run it, read the compiler error fully, then fix it back.
3. Add `let mut score = 10; score = score * 2;` and print it. Then shadow it: `let score = score + 5;`
4. Try `let total = price * quantity;` without `as f64`. Read the error: Rust never
   silently converts numbers, unlike Java widening.
