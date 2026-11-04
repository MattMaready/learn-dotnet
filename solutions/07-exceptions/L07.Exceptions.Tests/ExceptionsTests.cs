using L07.Exceptions;

namespace L07.Exceptions.Tests;

public class CsvImporterTests
{
    [Fact]
    public async Task Import_CollectsRowErrorsAndKeepsGoodRows()
    {
        const string csv = "Sku,Name,Price,Stock\nA,Tent,10.5,1\nB,Bad,x,1\nC,Short,1\n\nD,Ok,2,3";

        var result = await CsvImporter.ImportAsync(new StringReader(csv), TestContext.Current.CancellationToken);

        result.Rows.Select(r => r.Sku).ShouldBe(["A", "D"]);
        result.Errors.Select(e => e.LineNumber).ShouldBe([3, 4]);
    }

    [Fact]
    public async Task Import_MissingFile_Throws() =>
        await Should.ThrowAsync<FileNotFoundException>(() =>
            CsvImporter.ImportAsync(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv"),
                TestContext.Current.CancellationToken));
}

public class InventoryTests
{
    [Fact]
    public void Take_TooMany_ThrowsWithDetails()
    {
        var inventory = new Inventory();
        inventory.Receive("A", 2);

        var ex = Should.Throw<InsufficientStockException>(() => inventory.Take("A", 5));

        ex.Sku.ShouldBe("A");
        ex.Requested.ShouldBe(5);
        ex.Available.ShouldBe(2);
        ex.Code.ShouldBe("stock.insufficient");
    }

    [Fact]
    public void TakeOrPartial_GivesWhatIsLeft()
    {
        var inventory = new Inventory();
        inventory.Receive("A", 2);

        OrderDesk.TakeOrPartial(inventory, "A", 5).ShouldBe(2);
        inventory.OnHand("A").ShouldBe(0);
    }

    [Fact]
    public void TakeOrPartial_NothingLeft_Rethrows()
    {
        var inventory = new Inventory();
        Should.Throw<InsufficientStockException>(() => OrderDesk.TakeOrPartial(inventory, "A", 1));
    }
}

public class SemaphoreExtensionsTests
{
    [Fact]
    public async Task LockAsync_ReleasesOnDispose_AndDoubleDisposeIsSafe()
    {
        using var semaphore = new SemaphoreSlim(1, 1);

        var handle = await semaphore.LockAsync(TestContext.Current.CancellationToken);
        semaphore.CurrentCount.ShouldBe(0);
        handle.Dispose();
        handle.Dispose();

        semaphore.CurrentCount.ShouldBe(1);
    }
}

public class RethrowTests
{
    [Fact]
    public void Throw_KeepsOriginalFrame() => RethrowDemo.StackTraceWithThrow().ShouldContain("Bottom");

    [Fact]
    public void ThrowEx_LosesOriginalFrame() => RethrowDemo.StackTraceWithThrowEx().ShouldNotContain("Bottom");
}
