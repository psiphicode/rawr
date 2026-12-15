namespace Rawr.Core.ChallengeItems;

public sealed record ItemKey
{
    public ItemKey(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        string normalized = value.Trim();
        if (normalized.Length == 0)
        {
            throw new ArgumentException("An item key cannot be blank.", nameof(value));
        }

        Value = normalized;
    }

    public string Value { get; }

    public override string ToString() => Value;
}
