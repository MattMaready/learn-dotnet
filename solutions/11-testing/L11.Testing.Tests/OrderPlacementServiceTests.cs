using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace L11.Testing.Tests;

// Exercise 3: mock the edges (payment gateway, email). Use FakeLogger to assert on logs.
public class OrderPlacementServiceTests
{
    private readonly IPaymentGateway _payments = Substitute.For<IPaymentGateway>();
    private readonly IEmailSender _email = Substitute.For<IEmailSender>();
    private readonly InMemoryOrderRepository _orders = new();
    private readonly FakeLogger<OrderPlacementService> _logger = new();
    private readonly OrderPlacementService _sut;
    private readonly PlacedOrder _order = new(Guid.NewGuid(), "ada@example.com", 42m);

    public OrderPlacementServiceTests() => _sut = new OrderPlacementService(_payments, _email, _orders, _logger);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PaymentDeclined_SendsNoEmail_AndSavesNothing()
    {
        _payments.ChargeAsync(_order.Id, 42m, Arg.Any<CancellationToken>())
                 .Returns(new PaymentResult.Declined("insufficient funds"));

        var outcome = await _sut.PlaceAsync(_order, Ct);

        outcome.ShouldBe(PlaceOrderOutcome.PaymentDeclined);
        await _email.DidNotReceive().SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _orders.All.ShouldBeEmpty();
    }

    [Fact]
    public async Task PaymentApproved_SendsOneEmailWithOrderId()
    {
        _payments.ChargeAsync(_order.Id, 42m, Arg.Any<CancellationToken>())
                 .Returns(new PaymentResult.Approved("tx-1"));

        var outcome = await _sut.PlaceAsync(_order, Ct);

        outcome.ShouldBe(PlaceOrderOutcome.Placed);
        await _email.Received(1).SendAsync(
            "ada@example.com",
            Arg.Any<string>(),
            Arg.Is<string>(body => body.Contains(_order.Id.ToString())),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EmailFailure_StillPlacesOrder_AndLogsWarning()
    {
        _payments.ChargeAsync(Arg.Any<Guid>(), Arg.Any<decimal>(), Arg.Any<CancellationToken>())
                 .Returns(new PaymentResult.Approved("tx-1"));
        _email.SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
              .Returns(Task.FromException(new TimeoutException("SMTP timeout")));

        var outcome = await _sut.PlaceAsync(_order, Ct);

        outcome.ShouldBe(PlaceOrderOutcome.Placed);
        (await _orders.FindAsync(_order.Id, Ct)).ShouldNotBeNull();
        _logger.Collector.LatestRecord.Level.ShouldBe(LogLevel.Warning);
    }
}

// Exercise 4: the same behavior tested with a mock and with a fake.
// Try renaming IOrderRepository.AddAsync: the mock-based test needs editing (it names the
// method), while the fake-based test only checks the outcome and keeps working once the fake compiles.
public class FakesVsMocksTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IPaymentGateway ApprovingGateway()
    {
        var g = Substitute.For<IPaymentGateway>();
        g.ChargeAsync(Arg.Any<Guid>(), Arg.Any<decimal>(), Arg.Any<CancellationToken>()).Returns(new PaymentResult.Approved("tx"));
        return g;
    }

    [Fact]
    public async Task WithMockRepository_VerifiesTheCall()
    {
        var repo = Substitute.For<IOrderRepository>();
        var sut = new OrderPlacementService(ApprovingGateway(), Substitute.For<IEmailSender>(), repo, new FakeLogger<OrderPlacementService>());
        var order = new PlacedOrder(Guid.NewGuid(), "a@b.com", 1m);

        await sut.PlaceAsync(order, Ct);

        await repo.Received(1).AddAsync(order, Arg.Any<CancellationToken>());   // tied to the method name
    }

    [Fact]
    public async Task WithFakeRepository_VerifiesTheOutcome()
    {
        var repo = new InMemoryOrderRepository();
        var sut = new OrderPlacementService(ApprovingGateway(), Substitute.For<IEmailSender>(), repo, new FakeLogger<OrderPlacementService>());
        var order = new PlacedOrder(Guid.NewGuid(), "a@b.com", 1m);

        await sut.PlaceAsync(order, Ct);

        (await repo.FindAsync(order.Id, Ct)).ShouldBe(order);                     // tied to behavior
    }
}
