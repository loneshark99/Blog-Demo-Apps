// Rust Day 5: Structs and impl methods — complete beginner edition
// Rust 1.101.0 (2024 edition), verified 2026-12-31. Run: cargo run
//
// Days 3-4: one owner per value, borrowing with & / &mut.
// Today: STRUCTS — group related fields into one named type, and
// IMPL blocks — attach methods to that type. This is Rust's answer
// to a C# / Java class, split in two: data in `struct`, behavior
// in `impl`. There is no inheritance and no `null`.

// A struct definition only names the fields and their types.
// It creates nothing yet — like a C# class declaration with only
// auto-properties. Field names are snake_case by convention.
struct Rectangle {
    width: u32,  // u32 = unsigned 32-bit integer (Day 1 types)
    height: u32,
}

// `impl Rectangle` = "here are the methods for Rectangle".
// You can have several impl blocks; one is enough today.
impl Rectangle {
    // An ASSOCIATED FUNCTION: no `self`, called as Rectangle::new(..).
    // This is the constructor pattern — Rust has no `new` keyword,
    // so by convention we write a function named `new` that builds
    // and returns Self. `Self` means "the type this impl is for".
    fn new(width: u32, height: u32) -> Self {
        Self { width, height } // field shorthand: width: width
    }

    // A METHOD: first parameter is `&self` — a shared borrow
    // (Day 4) of the rectangle it was called on. Read-only.
    // Like a C# instance method, except the borrow is explicit:
    // `&self` = read, `&mut self` = change, `self` = consume.
    fn area(&self) -> u32 {
        self.width * self.height
    }

    fn can_hold(&self, other: &Rectangle) -> bool {
        self.width > other.width && self.height > other.height
    }

    // `&mut self`: this method changes the value in place.
    // The caller must have declared the variable `mut`.
    fn scale(&mut self, factor: u32) {
        self.width *= factor;
        self.height *= factor;
    }
}

fn main() {
    // Create an instance with field syntax. Every field must be
    // given a value — no default/null fields like Java/C#.
    let rect1 = Rectangle {
        width: 30,
        height: 50,
    };
    println!("rect1 is {} x {}", rect1.width, rect1.height);

    // Method call with dot syntax — Rust passes &rect1 as &self
    // automatically. Ownership stays with rect1 (Day 4 borrowing).
    println!("rect1 area = {}", rect1.area());

    // Associated function: Rectangle::new(..) — note `::`, not `.`
    // C# equivalent: new Rectangle(10, 40).
    let rect2 = Rectangle::new(10, 40);
    println!("rect1 can hold rect2: {}", rect1.can_hold(&rect2));

    // Struct update syntax: build from another instance, overriding
    // some fields. `..rect1` fills the rest. Careful (Day 3): this
    // MOVES any non-Copy fields out of rect1; u32 is Copy, so
    // rect1 stays usable here. A String field would move.
    let rect3 = Rectangle {
        height: 20,
        ..rect1
    };
    println!("rect3 is {} x {}, area = {}", rect3.width, rect3.height, rect3.area());

    // Mutating a field / calling &mut self needs `mut` on the
    // whole variable — Rust has no per-field mutability.
    let mut rect4 = Rectangle::new(3, 4);
    rect4.scale(2);
    println!("rect4 scaled: {} x {}, area = {}", rect4.width, rect4.height, rect4.area());

    // Try on purpose (uncomment ONE at a time):
    // rect1.width = 99;              // ERROR: cannot assign, rect1 is not mut
    // let bad = Rectangle { width: 5 }; // ERROR: missing field `height`
    // println!("{}", rect1);         // ERROR: Rectangle doesn't implement
    //                                // Display — printing a whole struct
    //                                // needs #[derive(Debug)] + {:?}
} // all rectangles dropped here — each owned by its variable (Day 3)
