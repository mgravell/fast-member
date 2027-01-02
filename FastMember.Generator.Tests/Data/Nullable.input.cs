#nullable enable
using System.Collections.Generic;
using FastMember;

[GenerateAccessor]
public partial class Model
{
    public required string Name { get; set; }
    public string? Description { get; init; }
    public List<string?>? Items { get; set; }
    public int? Count;
}
