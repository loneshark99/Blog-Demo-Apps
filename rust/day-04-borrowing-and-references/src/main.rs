// Rust Day 4: Borrowing and references — complete beginner edition
// Rust 1.101.0 (2024 edition), verified 2026-12-30. Run: cargo run
//
// Day 3: every value has ONE owner; assignment moves ownership.
// Today: BORROWING — lend a value out temporarily with a REFERENCE
// (written &), without giving up ownership. The borrower can look,
// the owner keeps the value, and nothing is freed by the borrower.

// `&String` means "a reference to a String" — a borrowed look, not
// ownership. This function cannot change or free the text; it can
// only read it. Compare C# `in` / a read-only view, except Rust
// checks the rules for every borrow, everywhere.
fn length(s: &String) -> usize {
    s.len() // len() = number of bytes; usize is Rust's size type
}

// `&mut String` is a MUTABLE borrow: permission to change the value
// in place, still without owning it. Note: no return value needed —
// the change happens in the caller's variable. This is the closest
// cousin of C# `ref` parameters, with one big extra rule (below).
fn shout_in_place(s: &mut String) {
    s.push_str("!"); // appends to the caller's String directly
}

fn main() {
    let mut message = String::from("borrowing");

    // 1) SHARED borrow: &message lends a read-only look.
    //    Ownership stays with `message`, so it is still usable
    //    after the call — no move, no give-back dance (Day 3).
    let len = length(&message);
    println!("length = {len}, message still mine = {message}");

    // 2) MANY readers at once is fine. r1 and r2 are both shared
    //    references to the same String — like two Java references
    //    reading one object, except neither can mutate it.
    let r1 = &message;
    let r2 = &message;
    println!("r1 = {r1}, r2 = {r2}");
    // r1/r2 are never used after this line, so their borrows END
    // here (Rust ends a borrow at its last use, not at the brace).

    // 3) MUTABLE borrow: &mut message lets the function change the
    //    value in place. While a &mut borrow is active it must be
    //    the ONLY borrow — one writer, no readers. That exclusivity
    //    is what prevents data races and iterator invalidation.
    shout_in_place(&mut message);
    println!("after shout_in_place: {message}");

    // 4) A mutable reference held in a variable:
    let r = &mut message;
    r.push_str("?"); // method call through the reference, no * needed
    println!("through r: {r}");
    // r is not used again, so the mutable borrow ends here and the
    // owner is fully usable again:
    println!("owner again: {message}");

    // 5) The two errors to meet on purpose (uncomment ONE at a time):
    //
    // let a = &mut message;
    // let b = &mut message; // ERROR: cannot borrow as mutable more
    // println!("{a} {b}");  // than once at a time
    //
    // let reader = &message;
    // message.push_str("x"); // ERROR: cannot borrow as mutable
    // println!("{reader}");  // because it is also borrowed as immutable

    println!("done: {message}");
} // message (the owner) is dropped here — borrowers never free it
