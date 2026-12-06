namespace StokedUp.Models;

public sealed record CategoryFilter(string Name, string? CategoryName)
{
    public override string ToString() => Name;
}
