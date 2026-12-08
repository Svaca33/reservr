namespace Reservr.Domain;

/// <summary>A bowling lane in the venue.</summary>
public sealed class Lane : Entity
{
    /// <summary>The lowest lane number.</summary>
    public const int MinNumber = 1;

    /// <summary>The highest lane number. It catches typos, since no venue has close to 999 lanes.</summary>
    public const int MaxNumber = 999;

    public Lane(int number)
    {
        if (!IsValidNumber(number))
        {
            throw new ArgumentOutOfRangeException(nameof(number), number,
                $"A lane number must be from {MinNumber} to {MaxNumber}.");
        }

        Id = Guid.CreateVersion7();
        Number = number;
        Record(new LaneCreated(Id));
    }

    public Guid Id { get; private set; }

    /// <summary>The lane number shown to customers. Always from <see cref="MinNumber"/> to <see cref="MaxNumber"/>.</summary>
    public int Number { get; private set; }

    /// <summary>Changes the lane number under the rules of creation. The lane keeps its id.</summary>
    public void Renumber(int number)
    {
        if (!IsValidNumber(number))
        {
            throw new ArgumentOutOfRangeException(nameof(number), number,
                $"A lane number must be from {MinNumber} to {MaxNumber}.");
        }

        if (number == Number)
        {
            return;
        }

        Number = number;
        Record(new LaneRenumbered(Id));
    }

    /// <summary>Whether <paramref name="number"/> is a lane number Reservr accepts.</summary>
    public static bool IsValidNumber(int number) => number is >= MinNumber and <= MaxNumber;
}
