using L06.Functional;

namespace L06.Functional.Tests;

public class ValidatorTests
{
    [Fact]
    public void Validate_ReturnsAllErrors()
    {
        var errors = CustomerRegistrationRules.Validator.Validate(new CustomerRegistration("", "nope", 16, "short"));
        errors.Select(e => e.Code).ShouldBe(["name.required", "email.invalid", "age.too_young", "password.too_short"]);
    }

    [Fact]
    public void Validate_ValidInput_NoErrors() =>
        CustomerRegistrationRules.Validator
            .Validate(new CustomerRegistration("Ada", "ada@example.com", 36, "correct horse battery"))
            .ShouldBeEmpty();
}

public class EventBusTests
{
    [Fact]
    public void DisposingSubscription_StopsDelivery()
    {
        var bus = new EventBus();
        var received = new List<int>();
        var sub = bus.Subscribe<int>(received.Add);

        bus.Publish(1);
        sub.Dispose();
        sub.Dispose();   // safe twice
        bus.Publish(2);

        received.ShouldBe([1]);
    }

    [Fact]
    public void Publish_OnlyReachesMatchingType()
    {
        var bus = new EventBus();
        int ints = 0;
        bus.Subscribe<int>(_ => ints++);

        bus.Publish("hello");

        ints.ShouldBe(0);
    }
}

public class LendingTests
{
    private static readonly DateOnly Today = new(2026, 1, 1);

    [Fact]
    public void Borrow_Success_SetsDueDate()
    {
        var lending = new Lending();
        lending.AddBook("b", 1);
        var m = lending.AddMember();

        var result = lending.Borrow(m, "b", Today);

        result.IsSuccess.ShouldBeTrue();
        result.Value.DueOn.ShouldBe(Today.AddDays(21));
    }

    [Fact]
    public void Borrow_NoCopies_ReturnsError()
    {
        var lending = new Lending();
        lending.AddBook("b", 1);
        var m = lending.AddMember();
        lending.Borrow(m, "b", Today);

        lending.Borrow(m, "b", Today).Error.ShouldBe(LendingErrors.NoCopies);
    }

    [Fact]
    public void Borrow_FourthBook_ReturnsLimitError()
    {
        var lending = new Lending();
        lending.AddBook("b", 10);
        var m = lending.AddMember();
        for (int i = 0; i < 3; i++) lending.Borrow(m, "b", Today);

        lending.Borrow(m, "b", Today).Error.ShouldBe(LendingErrors.LimitReached);
    }

    [Fact]
    public void Borrow_UnknownMember_ReturnsError() =>
        new Lending().Borrow(Guid.NewGuid(), "b", Today).Error!.Value.Code.ShouldBe("member.not_found");
}

public class PropertyPathTests
{
    private sealed record Address(string City);
    private sealed record Customer(Address Address, int Age);

    [Fact]
    public void PropertyName_ReturnsLastMember() =>
        PropertyPath.PropertyName((Customer c) => c.Address.City).ShouldBe("City");

    [Fact]
    public void FullPath_ReturnsDottedPath() =>
        PropertyPath.FullPath((Customer c) => c.Address.City).ShouldBe("Address.City");

    [Fact]
    public void FullPath_HandlesBoxing() =>
        PropertyPath.FullPath<Customer, object>(c => c.Age).ShouldBe("Age");

    [Fact]
    public void NotAProperty_Throws() =>
        Should.Throw<ArgumentException>(() => PropertyPath.FullPath((Customer c) => c.Age + 1));
}

public class ClosureTests
{
    [Fact]
    public void ForLoopCapture_SharesVariable() => ClosureGotcha.Buggy().ShouldBe("333");

    [Fact]
    public void CopyPerIteration_Fixes() => ClosureGotcha.Fixed().ShouldBe("012");
}
