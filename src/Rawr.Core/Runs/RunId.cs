namespace Rawr.Core.Runs;

public sealed record RunId
{
    public RunId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A run ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    public static RunId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString("D");
}
