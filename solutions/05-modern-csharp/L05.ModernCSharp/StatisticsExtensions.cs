namespace L05.ModernCSharp;

// Exercise 4: C# 14 extension block with an extension property and an extension method.
public static class StatisticsExtensions
{
    extension(IEnumerable<decimal> values)
    {
        // Extension property
        public decimal Median
        {
            get
            {
                var sorted = values.Order().ToArray();
                if (sorted.Length == 0) throw new InvalidOperationException("Sequence contains no elements");
                int mid = sorted.Length / 2;
                return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
            }
        }

        // Extension method: population standard deviation.
        public double StandardDeviation()
        {
            var data = values.Select(v => (double)v).ToArray();
            if (data.Length == 0) throw new InvalidOperationException("Sequence contains no elements");
            double mean = data.Average();
            return Math.Sqrt(data.Sum(d => (d - mean) * (d - mean)) / data.Length);
        }
    }
}
