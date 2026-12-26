namespace TravelHub.Api.Features.Forecast;

/// <summary>
/// Basic SSA with recurrent forecasting (Golyandina &amp; Zhigljavsky, "Singular Spectrum Analysis for Time Series"):
/// centre the series, embed it in an L × K trajectory matrix, keep the leading eigen-triples of the lag covariance
/// (enough for <see cref="EnergyShare"/> of the variance), rebuild the series by diagonal averaging, then continue it
/// with the linear recurrence those eigenvectors define. Used where ML.NET's SSA cannot load (no MKL).
/// </summary>
public static class ManagedSsa
{
    public const double EnergyShare = 0.9;
    public const int MaxComponents = 8;
    private const double Tiny = 1e-12;

    public static IReadOnlyList<double> Forecast(IReadOnlyList<double> series, int window, int horizon)
    {
        var mean = series.Average();
        var x = series.Select(v => v - mean).ToArray();
        var (values, vectors) = SymmetricEigen(LagCovariance(x, window));
        var total = values.Where(v => v > 0).Sum();
        if (total <= Tiny) return Enumerable.Repeat(mean, horizon).ToList();
        var rank = Rank(values, total, window);
        var rebuilt = Reconstruct(x, window, vectors, rank).ToList();
        var recurrence = Recurrence(vectors, window, rank);
        if (recurrence is null) return Enumerable.Repeat(mean, horizon).ToList();
        for (var step = 0; step < horizon; step++)
            rebuilt.Add(recurrence.Select((a, k) => a * rebuilt[rebuilt.Count - (window - 1) + k]).Sum());
        return rebuilt.Skip(x.Length).Select(v => v + mean).ToList();
    }

    private static double[,] LagCovariance(double[] x, int window)
    {
        var k = x.Length - window + 1;
        var s = new double[window, window];
        for (var i = 0; i < window; i++)
            for (var j = i; j < window; j++)
            {
                var sum = 0.0;
                for (var c = 0; c < k; c++) sum += x[i + c] * x[j + c];
                s[i, j] = s[j, i] = sum;
            }
        return s;
    }

    private static int Rank(double[] values, double total, int window)
    {
        var (rank, share) = (0, 0.0);
        while (rank < Math.Min(MaxComponents, window - 1) && share < EnergyShare)
            share += Math.Max(0, values[rank++]) / total;
        return Math.Max(1, rank);
    }

    /// <summary>X̃ = Σ UᵢUᵢᵀX over the kept components, then the mean of each anti-diagonal.</summary>
    private static double[] Reconstruct(double[] x, int window, double[,] u, int rank)
    {
        var k = x.Length - window + 1;
        var sums = new double[x.Length];
        var counts = new int[x.Length];
        for (var c = 0; c < k; c++)
        {
            var projections = new double[rank];
            for (var i = 0; i < rank; i++)
                for (var m = 0; m < window; m++) projections[i] += u[m, i] * x[m + c];
            for (var l = 0; l < window; l++)
            {
                var value = 0.0;
                for (var i = 0; i < rank; i++) value += u[l, i] * projections[i];
                sums[l + c] += value;
                counts[l + c]++;
            }
        }
        return sums.Select((s, t) => s / counts[t]).ToArray();
    }

    /// <summary>The LRR coefficients R = Σ πᵢUᵢ∇ / (1 − ν²), oldest lag first; null when ν² ≈ 1 (no recurrence).
    /// </summary>
    private static double[]? Recurrence(double[,] u, int window, int rank)
    {
        var nu2 = Enumerable.Range(0, rank).Sum(i => u[window - 1, i] * u[window - 1, i]);
        if (nu2 >= 1 - 1e-9) return null;
        return Enumerable.Range(0, window - 1)
            .Select(j => Enumerable.Range(0, rank).Sum(i => u[window - 1, i] * u[j, i]) / (1 - nu2)).ToArray();
    }

    /// <summary>Cyclic Jacobi rotations for a symmetric matrix: eigenvalues descending, eigenvectors as columns.</summary>
    public static (double[] Values, double[,] Vectors) SymmetricEigen(double[,] matrix)
    {
        var n = matrix.GetLength(0);
        var a = (double[,])matrix.Clone();
        var v = new double[n, n];
        for (var i = 0; i < n; i++) v[i, i] = 1;
        for (var sweep = 0; sweep < 100 && OffDiagonal(a) > Tiny; sweep++)
            for (var p = 0; p < n - 1; p++)
                for (var q = p + 1; q < n; q++) Rotate(a, v, p, q);
        var order = Enumerable.Range(0, n).OrderByDescending(i => a[i, i]).ToArray();
        var vectors = new double[n, n];
        for (var c = 0; c < n; c++)
            for (var r = 0; r < n; r++) vectors[r, c] = v[r, order[c]];
        return (order.Select(i => a[i, i]).ToArray(), vectors);
    }

    private static double OffDiagonal(double[,] a)
    {
        var sum = 0.0;
        for (var i = 0; i < a.GetLength(0); i++)
            for (var j = 0; j < a.GetLength(0); j++)
                if (i != j) sum += a[i, j] * a[i, j];
        return sum;
    }

    private static void Rotate(double[,] a, double[,] v, int p, int q)
    {
        if (Math.Abs(a[p, q]) < Tiny) return;
        var theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
        var t = Math.Sign(theta == 0 ? 1 : theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
        var c = 1 / Math.Sqrt(t * t + 1);
        var s = t * c;
        var n = a.GetLength(0);
        for (var k = 0; k < n; k++)
        {
            var (akp, akq) = (a[k, p], a[k, q]);
            a[k, p] = c * akp - s * akq;
            a[k, q] = s * akp + c * akq;
        }
        for (var k = 0; k < n; k++)
        {
            var (apk, aqk) = (a[p, k], a[q, k]);
            a[p, k] = c * apk - s * aqk;
            a[q, k] = s * apk + c * aqk;
        }
        for (var k = 0; k < n; k++)
        {
            var (vkp, vkq) = (v[k, p], v[k, q]);
            v[k, p] = c * vkp - s * vkq;
            v[k, q] = s * vkp + c * vkq;
        }
    }
}
