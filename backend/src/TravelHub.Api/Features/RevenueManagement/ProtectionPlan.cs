namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>
/// Nested protection levels for classes ordered dearest first: <see cref="ProtectionLevels"/>[j] seats are kept for
/// classes 0..j. Class 0 may sell every seat; class j may sell <see cref="BookingLimit"/>(j) = capacity − y_{j−1}.
/// </summary>
public sealed record ProtectionPlan(int Capacity, IReadOnlyList<int> ProtectionLevels)
{
    public int ClassCount => ProtectionLevels.Count + 1;

    public int BookingLimit(int classIndex) => Capacity - Protected(classIndex);

    public IReadOnlyList<int> BookingLimits => Enumerable.Range(0, ClassCount).Select(BookingLimit).ToList();

    /// <summary>Standard nesting: a guest of class <paramref name="classIndex"/> gets a seat while more seats are left
    /// than are protected for the dearer classes, whatever order the guests arrive in.</summary>
    public bool Accepts(int classIndex, int seatsLeft) => seatsLeft > 0 && seatsLeft > Protected(classIndex);

    private int Protected(int classIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(classIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(classIndex, ClassCount);
        return classIndex == 0 ? 0 : ProtectionLevels[classIndex - 1];
    }
}
