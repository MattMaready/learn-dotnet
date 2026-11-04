namespace L06.Functional;

// Exercise 3: the Lesson 03 library, but business-rule failures are returned as Results
// instead of thrown as exceptions.
public sealed record Loan(Guid MemberId, string Isbn, DateOnly DueOn);

public static class LendingErrors
{
    public static Error MemberNotFound(Guid id) => new("member.not_found", $"No member {id}");
    public static Error BookNotFound(string isbn) => new("book.not_found", $"No book {isbn}");
    public static readonly Error NoCopies = new("book.unavailable", "No copies available");
    public static readonly Error LimitReached = new("member.limit", "Members can borrow at most 3 books");
}

public sealed class Lending
{
    private readonly Dictionary<string, int> _copies = [];
    private readonly Dictionary<Guid, List<Loan>> _loans = [];

    public void AddBook(string isbn, int copies) => _copies[isbn] = _copies.GetValueOrDefault(isbn) + copies;

    public Guid AddMember()
    {
        var id = Guid.NewGuid();
        _loans[id] = [];
        return id;
    }

    public Result<Loan> Borrow(Guid memberId, string isbn, DateOnly today) =>
        FindMember(memberId)
            .Bind(loans => loans.Count < 3 ? Result<List<Loan>>.Success(loans) : LendingErrors.LimitReached)
            .Bind(loans => TakeCopy(isbn).Map(_ => loans))
            .Map(loans =>
            {
                var loan = new Loan(memberId, isbn, today.AddDays(21));
                loans.Add(loan);
                return loan;
            });

    private Result<List<Loan>> FindMember(Guid id) =>
        _loans.TryGetValue(id, out var loans) ? loans : LendingErrors.MemberNotFound(id);

    private Result<int> TakeCopy(string isbn)
    {
        if (!_copies.TryGetValue(isbn, out var count)) return LendingErrors.BookNotFound(isbn);
        if (count == 0) return LendingErrors.NoCopies;
        _copies[isbn] = count - 1;
        return count - 1;
    }
}
