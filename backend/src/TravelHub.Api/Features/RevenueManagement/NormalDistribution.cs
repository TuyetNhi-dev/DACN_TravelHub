namespace TravelHub.Api.Features.RevenueManagement;

public static class NormalDistribution
{
    private static readonly double[] A =
        [-3.969683028665376e+01, 2.209460984245205e+02, -2.759285104469687e+02, 1.383577518672690e+02,
            -3.066479806614716e+01, 2.506628277459239e+00];
    private static readonly double[] B =
        [-5.447609879822406e+01, 1.615858368580409e+02, -1.556989798598866e+02, 6.680131188771972e+01,
            -1.328068155288572e+01];
    private static readonly double[] C =
        [-7.784894109964880e-03, -3.223964580411365e-01, -2.400758277161838e+00, -2.549732539343734e+00,
            4.374664141464968e+00, 2.938163982698783e+00];
    private static readonly double[] D =
        [7.784695709041462e-03, 3.224671290700398e-01, 2.445134137142996e+00, 3.754408661907416e+00];
    private const double TailFrom = 0.02425;

    /// <summary>z with Φ(z) = <paramref name="p"/> for the standard normal: Acklam's rational approximation, relative
    /// error under 1.2e-9, plenty for seat counts and no library needed.</summary>
    public static double InverseCdf(double p)
    {
        if (p is <= 0 or >= 1 || double.IsNaN(p))
            throw new ArgumentOutOfRangeException(nameof(p), p, "The probability must be strictly between 0 and 1.");
        if (p < TailFrom) return Tail(Math.Sqrt(-2 * Math.Log(p)));
        if (p > 1 - TailFrom) return -Tail(Math.Sqrt(-2 * Math.Log(1 - p)));
        var q = p - 0.5;
        var r = q * q;
        return Polynomial(A, r) * q / (Polynomial(B, r) * r + 1);
    }

    private static double Tail(double q) => Polynomial(C, q) / (Polynomial(D, q) * q + 1);

    /// <summary>Horner's rule, highest power first.</summary>
    private static double Polynomial(double[] coefficients, double x) =>
        coefficients.Aggregate(0.0, (sum, k) => sum * x + k);
}
