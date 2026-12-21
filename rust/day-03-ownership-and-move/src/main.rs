// Rust Day 3: Ownership and move (gentle) — complete beginner edition
// Rust 1.100.1 (2024 edition), verified 2026-12-21. Run: cargo run
//
// The one idea today: every value has exactly ONE owner (the variable
// responsible for it). When the owner goes out of scope, the value is
// dropped (freed) automatically. No garbage collector, no manual free().

// Passing a String to a function MOVES ownership into the function.
// This function gives ownership back by returning the String —
// tomorrow (Day 4, borrowing) is the cleaner way to just look at a value.
fn take_and_give_back(s: String) -> String {
    println!("inside function, I own: {s} ({} bytes)", s.len());
    s // last expression = return value (Day 2). Ownership moves back out.
}

// A function can also take ownership, change the value, and return it.
// `mut` on the parameter means this function may modify what it owns.
fn shout(mut s: String) -> String {
    s.push_str("!"); // push_str appends text to a String (needs mut)
    s
}

fn main() {
    // 1) MOVE: String is heap data (text stored in memory Rust manages
    //    for you; the variable holds a pointer + length + capacity).
    //    Assigning it to another variable MOVES ownership — it does
    //    not copy the text, and the old variable becomes unusable.
    //    In Java/C# both variables would point at the same object and
    //    the GC would sort it out later. Rust allows only one owner.
    let s1 = String::from("hello"); // String::from makes an owned String
    let s2 = s1; // ownership moves s1 -> s2. s1 is now invalid.
    println!("s2 = {s2}");
    // println!("s1 = {s1}"); // <-- uncomment: compile error,
    // "borrow of moved value: `s1`". That error IS today's lesson.

    // 2) CLONE: if you really want two independent copies, say so.
    //    clone() copies the heap text too — explicit, visible cost.
    //    (Java/C# assignment hides this choice; Rust makes you write it.)
    let original = String::from("rust");
    let copied = original.clone();
    println!("original = {original}, copied = {copied}");

    // 3) COPY types: small plain numbers/bools/chars live entirely
    //    "on the stack" (fixed-size, no heap data), so assignment
    //    copies them and BOTH variables stay usable. i32, bool, char,
    //    f64 are Copy. String is not.
    let x = 5;
    let y = x; // copy, not move
    println!("x = {x}, y = {y}"); // both fine

    // 4) MOVE into a function, and back out via the return value.
    let message = String::from("ownership");
    let message = take_and_give_back(message); // moved in, moved back
    println!("back in main: {message}");

    // 5) Take ownership, modify, return the new owner value.
    //    Note we reuse the name `message` — this is shadowing (Day 1):
    //    a new variable with the same name replaces the old one.
    let message = shout(message);
    println!("after shout: {message}");

    // 6) SCOPE = lifetime of the owner. When a variable goes out of
    //    scope (its closing brace), Rust drops (frees) its value
    //    right there — deterministic, like C# `using` / Java
    //    try-with-resources, but automatic for every value.
    {
        let temp = String::from("only inside this block");
        println!("temp = {temp}");
    } // temp is dropped here. Using it after this brace won't compile.

    println!("done: s2 still owned here = {s2}");
} // everything still owned here is dropped as main ends
