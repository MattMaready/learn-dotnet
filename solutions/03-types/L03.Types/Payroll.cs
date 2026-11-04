namespace L03.Types.Payroll;

// Exercise 4: payroll with an interface shared by employees and contractors.
public interface IPayable
{
    string Name { get; }
    decimal MonthlyPay();
}

public abstract class Employee(string name) : IPayable
{
    public string Name { get; } = name;
    public abstract decimal MonthlyPay();
    public virtual string Title => "Employee";
    public override string ToString() => $"{Title} {Name}: {MonthlyPay():C}";
}

public class SalariedEmployee(string name, decimal annual) : Employee(name)
{
    public override decimal MonthlyPay() => Math.Round(annual / 12, 2);
}

public sealed class Manager(string name, decimal annual, decimal bonus) : SalariedEmployee(name, annual)
{
    public override string Title => "Manager";
    public override decimal MonthlyPay() => base.MonthlyPay() + Math.Round(bonus / 12, 2);
}

public sealed class HourlyEmployee(string name, decimal hourlyRate, decimal hoursPerMonth) : Employee(name)
{
    public override string Title => "Hourly";

    // Hours over 160 are paid at 1.5x.
    public override decimal MonthlyPay()
    {
        decimal regular = Math.Min(hoursPerMonth, 160);
        decimal overtime = Math.Max(hoursPerMonth - 160, 0);
        return regular * hourlyRate + overtime * hourlyRate * 1.5m;
    }
}

// Not an Employee: no Title, no inheritance. It only shares the IPayable contract.
public sealed class Contractor(string name, decimal invoiceAmount) : IPayable
{
    public string Name { get; } = name;
    public decimal MonthlyPay() => invoiceAmount;
}

public static class PayrollCalculator
{
    public static decimal Total(IEnumerable<IPayable> payees) => payees.Sum(p => p.MonthlyPay());
}
