namespace L04.Linq;

public sealed record Employee(int Id, string Name, string Dept, decimal Salary, DateOnly Hired);

public sealed record DepartmentSummary(
    string Dept, int Headcount, decimal TotalSalary, string TopEarner, double AverageTenureYears);

// Exercise 1: one LINQ pipeline that produces the department report.
public static class DepartmentReport
{
    public static IReadOnlyList<DepartmentSummary> Build(IEnumerable<Employee> employees, DateOnly today) =>
        employees
            .GroupBy(e => e.Dept)
            .Select(g => new DepartmentSummary(
                Dept: g.Key,
                Headcount: g.Count(),
                TotalSalary: g.Sum(e => e.Salary),
                TopEarner: g.MaxBy(e => e.Salary)!.Name,
                AverageTenureYears: Math.Round(g.Average(e => (today.DayNumber - e.Hired.DayNumber) / 365.25), 1)))
            .OrderByDescending(d => d.TotalSalary)
            .ToList();

    public static List<Employee> SampleData() =>
    [
        new(1, "Ann", "Eng", 120_000, new(2019, 3, 1)),
        new(2, "Bo", "Eng", 95_000, new(2022, 7, 15)),
        new(3, "Cy", "Sales", 70_000, new(2021, 1, 10)),
        new(4, "Di", "Sales", 82_000, new(2018, 11, 5)),
        new(5, "Ed", "HR", 65_000, new(2023, 5, 20)),
        new(6, "Flo", "Eng", 135_000, new(2016, 2, 1)),
        new(7, "Gus", "Eng", 101_000, new(2020, 9, 30)),
        new(8, "Hal", "Sales", 64_000, new(2024, 4, 2)),
        new(9, "Ivy", "HR", 72_000, new(2017, 6, 12)),
        new(10, "Jo", "Finance", 99_000, new(2015, 8, 8)),
        new(11, "Kai", "Finance", 88_000, new(2021, 3, 3)),
        new(12, "Lu", "Eng", 89_000, new(2025, 1, 6)),
        new(13, "Mo", "Sales", 91_000, new(2019, 10, 10)),
        new(14, "Ned", "Support", 52_000, new(2022, 2, 2)),
        new(15, "Ola", "Support", 55_000, new(2020, 12, 1)),
        new(16, "Pia", "Eng", 142_000, new(2014, 5, 5)),
        new(17, "Quin", "Finance", 76_000, new(2023, 11, 11)),
        new(18, "Ray", "HR", 61_000, new(2024, 7, 1)),
        new(19, "Sue", "Support", 58_000, new(2018, 3, 15)),
        new(20, "Tom", "Sales", 77_000, new(2016, 9, 9)),
    ];
}
