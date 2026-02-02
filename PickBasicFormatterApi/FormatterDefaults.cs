public sealed class FormatterDefaults
{
    public int TabSize { get; init; } = 3;
    public int LeftMargin { get; init; } = 6;
    public bool TrimTrailingWhitespace { get; init; } = true;
    public bool MergeHangingThenElse { get; init; } = false;
    public bool NoFormatComments { get; init; }
    public string NoFormatChars { get; init; } = string.Empty;

    public PickBasicFormatter.FormatOptions ToFormatOptions()
        => new PickBasicFormatter.FormatOptions
        {
            TabSize = TabSize,
            LeftMargin = LeftMargin,
            TrimTrailingWhitespace = TrimTrailingWhitespace,
            NoFormatComments = NoFormatComments,
            NoFormatChars = NoFormatChars,
            NoUndoHanging = !MergeHangingThenElse
        };
}

public sealed record FormatRequest(string Text);
public sealed record FormatRequestWithOptions(string Text, PickBasicFormatter.FormatOptions? Options);

public sealed class ApiSecurityOptions
{
    public string ApiKey { get; init; } = string.Empty;
    public int RateLimitPerMinute { get; init; } = 0;
}
