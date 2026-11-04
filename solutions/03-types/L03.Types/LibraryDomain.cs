namespace L03.Types.Lending;

// Exercise 1: Library domain.
public sealed record Book(string Isbn, string Title, string Author, int Year);

public sealed class Member
{
    public const int MaxBooks = 3;

    private readonly List<Book> _borrowed = [];

    public Member(Guid id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id;
        Name = name;
    }

    public Guid Id { get; }
    public string Name { get; }
    public IReadOnlyList<Book> Borrowed => _borrowed;

    internal void Borrow(Book book)
    {
        if (_borrowed.Count >= MaxBooks)
            throw new InvalidOperationException($"{Name} already has {MaxBooks} books.");
        if (_borrowed.Contains(book))
            throw new InvalidOperationException($"{Name} already has '{book.Title}'.");
        _borrowed.Add(book);
    }

    internal void Return(Book book)
    {
        if (!_borrowed.Remove(book))
            throw new InvalidOperationException($"{Name} doesn't have '{book.Title}'.");
    }
}

public sealed class Library
{
    private readonly Dictionary<string, (Book Book, int Copies)> _inventory = [];
    private readonly Dictionary<Guid, Member> _members = [];

    public void AddBook(Book book, int copies = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(copies);
        _inventory[book.Isbn] = _inventory.TryGetValue(book.Isbn, out var existing)
            ? (book, existing.Copies + copies)
            : (book, copies);
    }

    public Member AddMember(string name)
    {
        var member = new Member(Guid.NewGuid(), name);
        _members.Add(member.Id, member);
        return member;
    }

    public int Available(string isbn) => _inventory.TryGetValue(isbn, out var e) ? e.Copies : 0;

    public void Borrow(Guid memberId, string isbn)
    {
        var member = _members.GetValueOrDefault(memberId)
            ?? throw new KeyNotFoundException($"No member {memberId}");
        if (!_inventory.TryGetValue(isbn, out var entry))
            throw new KeyNotFoundException($"No book with ISBN {isbn}");
        if (entry.Copies == 0)
            throw new InvalidOperationException($"'{entry.Book.Title}' is not available.");

        member.Borrow(entry.Book);           // throws if the member is at the limit
        _inventory[isbn] = entry with { Copies = entry.Copies - 1 };
    }

    public void Return(Guid memberId, string isbn)
    {
        var member = _members.GetValueOrDefault(memberId)
            ?? throw new KeyNotFoundException($"No member {memberId}");
        var entry = _inventory[isbn];
        member.Return(entry.Book);
        _inventory[isbn] = entry with { Copies = entry.Copies + 1 };
    }
}
