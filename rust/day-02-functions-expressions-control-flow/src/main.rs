// Rust Day 2: Functions, expressions, and control flow — complete beginner edition
// Rust 1.100.1 (2024 edition), verified 2026-12-20. Run: cargo run

// A function: `fn` + name + typed parameters + `->` return type.
// Unlike Java/C#, parameter types are never inferred — you always write them.
fn add(a: i32, b: i32) -> i32 {
    // No `return`, no semicolon: the last expression IS the return value.
    // A semicolon would turn it into a statement that returns nothing ().
    a + b
}

fn is_even(n: i32) -> bool {
    n % 2 == 0
}

// `if` is an expression: it produces a value, like C#'s ternary `? :`
// but for whole blocks. Both arms must produce the same type.
fn grade(score: i32) -> &'static str {
    if score >= 90 {
        "A"
    } else if score >= 75 {
        "B"
    } else {
        "keep practicing"
    }
}

fn main() {
    println!("add(2, 3) = {}", add(2, 3));
    println!("is_even(7) = {}", is_even(7));
    println!("grade(82) = {}", grade(82));

    // A block is also an expression. This is the mental-model shift:
    // in Rust you assign the result of logic, not just of arithmetic.
    let label = if is_even(10) { "even" } else { "odd" };
    println!("10 is {label}");

    // `loop` runs forever until `break` — and `break` can carry a value out.
    let mut attempts = 0;
    let found = loop {
        attempts += 1;
        if attempts == 3 {
            break attempts * 10;
        }
    };
    println!("loop broke with {found} after {attempts} attempts");

    // `while` is the familiar condition-checked loop from Java/C#.
    let mut countdown = 3;
    while countdown > 0 {
        println!("countdown {countdown}");
        countdown -= 1;
    }

    // `for` over a range: 1..=4 includes 4; 1..4 would stop at 3.
    // Like Java's for-each — there is no C-style `for (i = 0; ...)` in Rust.
    let mut sum = 0;
    for n in 1..=4 {
        sum += n;
    }
    println!("sum 1..=4 = {sum}");

    // `for` over an array's values directly.
    let scores = [82, 95, 67];
    for score in scores {
        println!("score {score} -> {}", grade(score));
    }
}
