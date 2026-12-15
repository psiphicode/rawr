namespace Rawr.Core.ChallengeItems;

public sealed record CatalogVersion
{
    public CatalogVersion(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        string normalized = value.Trim();
        if (normalized.Length == 0)
        {
            throw new ArgumentException("A catalog version cannot be blank.", nameof(value));
        }

        Value = normalized;
    }

    public string Value { get; }

    public override string ToString() => Value;
}
