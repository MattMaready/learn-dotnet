# Lesson 11 solutions

| Exercise | Where |
|---|---|
| 1. Cart `Remove` and `ApplyCoupon` | [ShoppingCart.cs](L11.Testing/ShoppingCart.cs), tests in [ShoppingCartTests.cs](L11.Testing.Tests/ShoppingCartTests.cs) (coupon cases use `[MemberData]`) |
| 2. Testable clock | [BusinessHours.cs](L11.Testing/BusinessHours.cs), tests in [BusinessHoursTests.cs](L11.Testing.Tests/BusinessHoursTests.cs) using `FakeTimeProvider` |
| 3. Mock the edges | [OrderPlacement.cs](L11.Testing/OrderPlacement.cs), tests in [OrderPlacementServiceTests.cs](L11.Testing.Tests/OrderPlacementServiceTests.cs). `FakeLogger` checks that the warning was logged. |
| 4. Fakes vs mocks | `FakesVsMocksTests` in the same file, plus `InMemoryOrderRepository` |
| 5. Mutation testing | See below |

## Exercise 5: mutation testing with Stryker.NET

```powershell
dotnet tool install -g dotnet-stryker
cd L11.Testing.Tests
dotnet stryker
```

Stryker changes your code (for example, `>=` to `>`) and reruns the tests. A "surviving mutant" is a change no test noticed. The boundary tests here (Friday 4:59 PM vs 5:00 PM, a coupon larger than the subtotal) exist to kill exactly those mutants.
