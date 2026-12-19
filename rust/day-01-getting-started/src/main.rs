// Rust Day 1: Getting started — complete beginner edition
// Rust 1.100.1 (2024 edition), verified 2026-12-19. Run: cargo run

fn main() {
    // println! is a macro (note the !) — like Console.WriteLine / System.out.println.
    println!("Hello, Rust!");

    // Variables are immutable by default. `let` declares, type is inferred.
    let name = "Yash";          // &str: a borrowed string slice (more on Day 3-4)
    let years_java = 15;        // i32 by default
    println!("{name} has {years_java} years of Java/C# behind him");

    // Add `mut` when a variable must change. Without it, reassignment
    // is a compile error — try removing `mut` and read the error.
    let mut counter = 0;
    counter += 1;
    println!("counter = {counter}");

    // Explicit types when you want them. Note: no implicit numeric conversion.
    let price: f64 = 19.99;
    let quantity: i64 = 3;
    let total = price * quantity as f64;   // `as` casts explicitly
    println!("total = {total:.2}");

    let is_beginner: bool = true;
    let initial: char = 'Y';    // char is a Unicode scalar, 4 bytes
    println!("beginner = {is_beginner}, initial = {initial}");

    // Shadowing: re-declare the same name with a new value/type.
    // Common Rust idiom; different from `mut` (new binding, old one gone).
    let spaces = "   ";
    let spaces = spaces.len();
    println!("spaces = {spaces}");
}
