namespace Storage.Core.Models;

/// <summary>
/// A tag and how many items carry it, counted in the query. <see cref="Tag.Items"/> is
/// left unloaded: a list of tags needs the number, not every item behind it.
/// </summary>
public sealed record TagCount(Tag Tag, int ItemCount);
