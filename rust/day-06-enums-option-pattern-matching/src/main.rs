// Rust Day 6: Enums, Option, and pattern matching
// Complete beginner edition. Rust 1.101.0 (2024 edition),
// verified 2027-01-01. Run: cargo run
//
// Day 5: a STRUCT is "all of these fields together" (AND).
// Today: an ENUM is "exactly one of these variants" (OR).
// A variant can carry data, and each variant can carry
// different data. MATCH then forces you to handle every
// variant. That combination replaces a lot of Java/C#
// subclass hierarchies and null checks.

// A simple enum: four VARIANTS, no data attached.
// Like a Java/C# enum so far. Variants are namespaced:
// you write Coin::Penny, not just Penny.
enum Coin {
    Penny,
    Nickel,
    Dime,
    Quarter,
}

impl Coin {
    // Methods attach to enums with impl, just like structs (Day 5).
    fn value_in_cents(&self) -> u32 {
        // MATCH: compare a value against PATTERNS and run the
        // first arm that fits. Each arm is `pattern => expression,`.
        // The compiler checks EXHAUSTIVENESS: every variant must
        // be covered, or the code does not compile. No forgotten
        // case, no default silently swallowing a new variant.
        match self {
            Coin::Penny => 1,
            Coin::Nickel => 5,
            Coin::Dime => 10,
            Coin::Quarter => 25,
        }
    }
}

// The part Java/C# enums cannot do: variants carrying data,
// each with a different shape.
// - Quit carries nothing.
// - Move carries two named fields, like a struct.
// - Write carries one String.
// - ChangeColor carries three numbers (a tuple shape).
// A Message value is exactly ONE of these at a time.
enum Message {
    Quit,
    Move { x: i32, y: i32 },
    Write(String),
    ChangeColor(u8, u8, u8),
}

// Pattern matching pulls the data back out. In each arm the
// names in the pattern (x, y, text, r, g, b) are new variables
// bound to the data inside that variant.
// We match on &Message (a borrow, Day 4) so describing a
// message does not consume it.
fn describe(msg: &Message) -> String {
    match msg {
        Message::Quit => String::from("quit"),
        Message::Move { x, y } => format!("move to ({}, {})", x, y),
        Message::Write(text) => format!("write: {}", text),
        Message::ChangeColor(r, g, b) => {
            format!("change color to rgb({}, {}, {})", r, g, b)
        }
    }
}

// OPTION: Rust has no null. "Maybe a value, maybe not" is its
// own type, Option<T>, which is just an enum from the standard
// library:
//     enum Option<T> { None, Some(T) }
// T is a placeholder for the inner type: Option<i32> means
// "an i32, or nothing". Because Option<i32> is a different type
// from i32, you cannot use the value until you have handled
// the None case. The null-pointer bug class is a compile error.
fn plus_one(x: Option<i32>) -> Option<i32> {
    match x {
        None => None,
        Some(i) => Some(i + 1),
    }
}

fn main() {
    // --- Enum + match ---
    let quarter = Coin::Quarter;
    println!("quarter = {} cents", quarter.value_in_cents());

    let coins = [Coin::Penny, Coin::Nickel, Coin::Dime, Coin::Quarter];
    let mut total = 0;
    for coin in &coins {
        total += coin.value_in_cents();
    }
    println!("total = {} cents", total);

    // --- Variants with data ---
    let messages = [
        Message::Quit,
        Message::Move { x: 10, y: 20 },
        Message::Write(String::from("hello")),
        Message::ChangeColor(255, 0, 128),
    ];
    for msg in &messages {
        println!("{}", describe(msg));
    }

    // --- Option ---
    // Some and None are so common they need no Option:: prefix.
    // {:?} is Debug printing (Day 5 practice): Option knows how
    // to print itself as Some(6) or None.
    println!("plus_one(Some(5)) = {:?}", plus_one(Some(5)));
    println!("plus_one(None) = {:?}", plus_one(None));

    // IF LET: when you only care about ONE pattern, `if let`
    // is match without the boilerplate. Read it as "if this
    // value matches Some(n), bind n and run the block".
    // C# equivalent: if (maybe is int n) { ... }
    let config_value: Option<i32> = Some(7);
    if let Some(n) = config_value {
        println!("config value = {}", n);
    }

    // unwrap_or: give a fallback for the None case instead of
    // matching. Some(7) unwraps to 7; None would give 0.
    let missing: Option<i32> = None;
    println!("missing with fallback = {}", missing.unwrap_or(0));

    // Try on purpose (uncomment ONE at a time):
    // let bad: i32 = config_value; // ERROR: expected i32, found
    //                              // Option<i32> — no null, no
    //                              // using a maybe as a value
    // match quarter {              // ERROR: non-exhaustive —
    //     Coin::Penny => 1,        // Nickel/Dime/Quarter not
    // };                           // covered
}
