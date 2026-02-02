using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

public static class PickBasicFormatter
{
    private const int DefaultLeftMargin = 6;      // code starts at character 7 => 6 spaces
    private const int DefaultIndentSize = 3;      // each indent level is 3 spaces

    private static readonly Regex RemCommentRegex =
        new Regex(@"^\s*REM(\s+.*)?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex IncludeRegex =
        new Regex(@"^\s*\$(INSERT|INS|INCLUDE)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HangingThenElseRegex =
        new Regex(@"^(THEN|ELSE)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Label: single token ending with ":" and nothing else on the line (besides whitespace)
    private static readonly Regex LabelRegex =
        new Regex(@"^\s*[A-Za-z0-9_.]+:\s*$", RegexOptions.Compiled);

    public static string Format(string input, FormatOptions? options = null)
    {
        options ??= new FormatOptions();
        var leftMargin = Math.Max(0, options.LeftMargin);
        var indentSize = Math.Max(1, options.TabSize);
        var tabReplacement = new string(' ', indentSize);
        // Normalize line endings to \n for processing; output using the input's line ending.
        var outputLineEnding = DetectLineEnding(input);
        var raw = input.Replace("\r\n", "\n").Replace("\r", "\n");
        var physicalLines = raw.Split('\n');

        // Step 1: replace tabs, trim trailing whitespace (preserve blank lines as empty)
        var cleaned = physicalLines
            .Select(l => (l ?? string.Empty).Replace("\t", tabReplacement))
            .Select(l => options.TrimTrailingWhitespace ? rtrim(l) : l)
            .ToList();

        // Step 2: merge hanging THEN/ELSE physical lines into logical lines
        var logicalLines = options.NoUndoHanging ? cleaned : MergeHangingThenElse(cleaned);

        // Step 3: indent/format
        var state = new State();
        var output = new List<string>(logicalLines.Count);

        foreach (var original in logicalLines)
        {
            var line = original; // already rtrimmed
            if (line.Length == 0)
            {
                output.Add(string.Empty);
                continue;
            }

            if (!options.TrimTrailingWhitespace && line.Trim().Length == 0)
            {
                output.Add(line);
                continue;
            }

            if (options.TrimTrailingWhitespace && line.Trim().Length == 0)
            {
                output.Add(string.Empty);
                continue;
            }

            var trimmedForOption = line.TrimStart();
            if (ShouldLeftTrimLine(trimmedForOption, options))
            {
                output.Add(trimmedForOption);
                continue;
            }

            // INCLUDE lines: left-trim, no indent changes
            if (IsInclude(line))
            {
                output.Add(line.TrimStart());
                continue;
            }

            // Comment lines
            if (IsComment(line, out bool keepColumn1, out bool isRem))
            {
                if (keepColumn1)
                {
                    output.Add(line.TrimStart()); // column-1 comment remains column-1
                }
                else
                {
                    output.Add(Indent(state.IndentLevel, leftMargin, indentSize) + line.TrimStart());
                }
                continue;
            }

            // Labels: always column 1
            if (LabelRegex.IsMatch(line))
            {
                output.Add(line.TrimStart());
                continue;
            }

            if (TryFormatLabelWithContent(line, leftMargin, out var formattedLabel))
            {
                output.Add(formattedLabel);
                continue;
            }

            if (TryFormatNumericLabel(line, leftMargin, out var formattedNumericLabel))
            {
                output.Add(formattedNumericLabel);
                continue;
            }

            // Code line: apply block-aware indentation rules
            var trimmed = line.TrimStart();
            var head = GetHeadKeywords(trimmed);

            // Pre-decrease rules (closers / mid-block keywords)
            PreAdjustIndent(state, head, trimmed);

            // Emit line with current indent
            output.Add(Indent(state.IndentLevel, leftMargin, indentSize) + trimmed);

            // Post-increase rules (openers / mid-block that opens a sub-block)
            PostAdjustIndent(state, head, trimmed);
        }

        return string.Join(outputLineEnding, output);
    }

    public sealed class FormatOptions
    {
        public bool NoFormatComments { get; init; }
        public string? NoFormatChars { get; init; }
        public bool NoUndoHanging { get; init; } = true;
        public int TabSize { get; init; } = DefaultIndentSize;
        public int LeftMargin { get; init; } = DefaultLeftMargin;
        public bool TrimTrailingWhitespace { get; init; } = true;
    }

    // -----------------------------
    // State + indentation helpers
    // -----------------------------

    private sealed class State
    {
        public int IndentLevel = 0;

        // BEGIN CASE handling:
        // caseBaseIndentLevel is the indent level at which CASE lines should be emitted.
        // We push one value per nested BEGIN CASE.
        public Stack<int> CaseBaseStack = new Stack<int>();
    }

    private static string Indent(int indentLevel, int leftMargin, int indentSize)
        => new string(' ', leftMargin + (indentLevel * indentSize));

    private static string rtrim(string s)
    {
        int i = s.Length - 1;
        while (i >= 0 && char.IsWhiteSpace(s[i])) i--;
        return (i < 0) ? string.Empty : s.Substring(0, i + 1);
    }

    // -----------------------------
    // Detection helpers
    // -----------------------------

    private static bool IsInclude(string line) => IncludeRegex.IsMatch(line);

    private static bool IsComment(string line, out bool keepColumn1, out bool isRem)
    {
        keepColumn1 = false;
        isRem = false;

        if (line.Length == 0) return false;

        var trimmed = line.TrimStart();
        if (trimmed.Length == 0) return false;

        if (trimmed.StartsWith("*%", StringComparison.Ordinal) || trimmed.StartsWith("!%", StringComparison.Ordinal))
            return false;

        if (trimmed[0] == '*' || trimmed[0] == '!')
            return true;

        if (RemCommentRegex.IsMatch(line))
        {
            isRem = true;
            return true;
        }

        return false;
    }

    private static bool TryFormatLabelWithContent(string line, int leftMargin, out string formatted)
    {
        formatted = string.Empty;
        var trimmed = line.TrimStart();
        var match = Regex.Match(trimmed, @"^[A-Za-z0-9_.]+:");
        if (!match.Success) return false;

        if (match.Length == trimmed.Length) return false;

        var label = trimmed.Substring(0, match.Length - 1);
        var rest = trimmed.Substring(match.Length).TrimStart();
        if (rest.Length == 0) return false;

        var labelLength = label.Length + 1;
        var padding = Math.Max(1, leftMargin - labelLength);
        formatted = label + ":" + new string(' ', padding) + rest;
        return true;
    }

    private static bool TryFormatNumericLabel(string line, int leftMargin, out string formatted)
    {
        formatted = string.Empty;
        var trimmed = line.TrimStart();
        if (trimmed.Length == 0) return false;

        var match = Regex.Match(trimmed, @"^\d+");
        if (!match.Success) return false;

        if (trimmed.Length > match.Length && trimmed[match.Length] == ':')
        {
            return false;
        }

        var label = match.Value;
        var rest = trimmed.Substring(match.Length).TrimStart();

        if (rest.Length == 0)
        {
            formatted = label;
            return true;
        }

        var padding = Math.Max(1, leftMargin - label.Length);
        formatted = label + new string(' ', padding) + rest;
        return true;
    }

    private static string DetectLineEnding(string input)
    {
        if (input.Contains("\r\n", StringComparison.Ordinal)) return "\r\n";
        if (input.Contains("\r", StringComparison.Ordinal)) return "\r";
        if (input.Contains("\n", StringComparison.Ordinal)) return "\n";
        return "\r\n";
    }

    private static bool ShouldLeftTrimLine(string trimmed, FormatOptions options)
    {
        if (trimmed.Length == 0) return false;
        if (options.NoFormatComments && IsComment(trimmed, out _, out _))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(options.NoFormatChars))
        {
            var firstChar = trimmed[0];
            if (options.NoFormatChars.IndexOf(firstChar) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    // Extract up to the first 2 keywords (uppercased), e.g.
    // "END ELSE ..." => ["END","ELSE"]
    // "BEGIN CASE"   => ["BEGIN","CASE"]
    private static string[] GetHeadKeywords(string trimmed)
    {
        var parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return Array.Empty<string>();
        if (parts.Length == 1) return new[] { parts[0].ToUpperInvariant() };
        return new[] { parts[0].ToUpperInvariant(), parts[1].ToUpperInvariant() };
    }

    private static bool StartsWithWord(string trimmed, string word)
        => Regex.IsMatch(trimmed, @"^" + Regex.Escape(word) + @"\b", RegexOptions.IgnoreCase);

    private static bool IsSingleLineIf(string trimmed)
    {
        // IF ... THEN <code>  (anything after THEN counts as single-line)
        if (!StartsWithWord(trimmed, "IF")) return false;
        if (EndsWithWord(trimmed, "ELSE")) return false;
        var thenIndex = IndexOfWord(trimmed, "THEN");
        var elseIndex = IndexOfWord(trimmed, "ELSE");
        var keywordIndex = thenIndex >= 0 ? thenIndex : elseIndex;
        if (keywordIndex < 0) return false;
        var keywordLength = thenIndex >= 0 ? 4 : 4; // THEN/ELSE length
        var after = trimmed.Substring(keywordIndex + keywordLength);
        return after.Trim().Length > 0;
    }

    private static bool IsMultiLineIfHeader(string trimmed)
    {
        // IF ... THEN   (and nothing after THEN)
        if (!StartsWithWord(trimmed, "IF")) return false;
        var thenIndex = IndexOfWord(trimmed, "THEN");
        var elseIndex = IndexOfWord(trimmed, "ELSE");
        var keywordIndex = thenIndex >= 0 ? thenIndex : elseIndex;
        if (keywordIndex < 0) return false;
        var keywordLength = thenIndex >= 0 ? 4 : 4; // THEN/ELSE length
        var after = trimmed.Substring(keywordIndex + keywordLength);
        return after.Trim().Length == 0;
    }

    private static bool IsSingleLineEndElse(string trimmed)
    {
        if (!StartsWithWord(trimmed, "END")) return false;
        var elseIndex = IndexOfWord(trimmed, "ELSE");
        if (elseIndex < 0) return false;
        var after = trimmed.Substring(elseIndex + 4);
        return after.Trim().Length > 0;
    }

    private static bool IsIfElseHeader(string trimmed)
    {
        if (!StartsWithWord(trimmed, "IF")) return false;
        return EndsWithWord(trimmed, "ELSE");
    }

    private static int IndexOfWord(string s, string word)
    {
        var m = Regex.Match(s, @"\b" + Regex.Escape(word) + @"\b", RegexOptions.IgnoreCase);
        return m.Success ? m.Index : -1;
    }

    private static int LastIndexOfWord(string s, string word)
    {
        var m = Regex.Match(s, @"\b" + Regex.Escape(word) + @"\b", RegexOptions.IgnoreCase | RegexOptions.RightToLeft);
        return m.Success ? m.Index : -1;
    }

    private static bool EndsWithWord(string trimmed, string word)
    {
        var idx = LastIndexOfWord(trimmed, word);
        if (idx < 0) return false;
        var after = trimmed.Substring(idx + word.Length);
        return after.Trim().Length == 0;
    }

    private static bool IsReadWriteThenHeader(string trimmed)
    {
        if (!(StartsWithWord(trimmed, "READ") ||
              StartsWithWord(trimmed, "READU") ||
              StartsWithWord(trimmed, "READV") ||
              StartsWithWord(trimmed, "READVU") ||
              StartsWithWord(trimmed, "OPEN") ||
              StartsWithWord(trimmed, "LOCATE") ||
              StartsWithWord(trimmed, "MATREAD") ||
              StartsWithWord(trimmed, "MATREADU") ||
              StartsWithWord(trimmed, "WRITE")))
            return false;

        var thenIndex = LastIndexOfWord(trimmed, "THEN");
        var elseIndex = LastIndexOfWord(trimmed, "ELSE");
        var keywordIndex = Math.Max(thenIndex, elseIndex);
        if (keywordIndex < 0) return false;
        var keywordLength = 4;
        var after = trimmed.Substring(keywordIndex + keywordLength);
        return after.Trim().Length == 0;
    }

    private static bool IsUntilDoHeader(string trimmed)
    {
        if (!StartsWithWord(trimmed, "UNTIL")) return false;
        var doIndex = LastIndexOfWord(trimmed, "DO");
        if (doIndex < 0) return false;
        var after = trimmed.Substring(doIndex + 2);
        return after.Trim().Length == 0;
    }

    private static bool IsUntilDoRepeatSingleLine(string trimmed)
    {
        if (!StartsWithWord(trimmed, "UNTIL")) return false;
        var repeatIndex = LastIndexOfWord(trimmed, "REPEAT");
        if (repeatIndex < 0) return false;
        var doIndex = LastIndexOfWord(trimmed, "DO");
        if (doIndex < 0 || doIndex > repeatIndex) return false;
        var after = trimmed.Substring(repeatIndex + 6);
        return after.Trim().Length == 0;
    }

    private static bool IsWhileDoRepeatSingleLine(string trimmed)
    {
        if (!StartsWithWord(trimmed, "WHILE")) return false;
        var repeatIndex = LastIndexOfWord(trimmed, "REPEAT");
        if (repeatIndex < 0) return false;
        var doIndex = LastIndexOfWord(trimmed, "DO");
        if (doIndex < 0 || doIndex > repeatIndex) return false;
        var after = trimmed.Substring(repeatIndex + 6);
        return after.Trim().Length == 0;
    }

    // -----------------------------
    // Indent adjustments
    // -----------------------------

    private static void PreAdjustIndent(State st, string[] head, string trimmed)
    {
        if (head.Length == 0) return;

        // WHILE is an exception line: it should align with DO (not indented)
        if (head[0] == "WHILE")
        {
            st.IndentLevel = Math.Max(0, st.IndentLevel - 1);
            return;
        }

        if (head[0] == "UNTIL" && (IsUntilDoHeader(trimmed) || IsUntilDoRepeatSingleLine(trimmed)))
        {
            st.IndentLevel = Math.Max(0, st.IndentLevel - 1);
            return;
        }

        // Closers first
        if (head[0] == "NEXT")
        {
            st.IndentLevel = Math.Max(0, st.IndentLevel - 1);
            return;
        }

        if (head[0] == "REPEAT")
        {
            st.IndentLevel = Math.Max(0, st.IndentLevel - 1);
            return;
        }

        if (head[0] == "END" && head.Length >= 2 && head[1] == "CASE")
        {
            if (st.CaseBaseStack.Count > 0)
            {
                int caseBase = st.CaseBaseStack.Pop();
                st.IndentLevel = Math.Max(0, caseBase - 1);
            }
            else
            {
                st.IndentLevel = Math.Max(0, st.IndentLevel - 1);
            }
            return;
        }

        if (head[0] == "END" && head.Length >= 2 && head[1] == "ELSE")
        {
            st.IndentLevel = Math.Max(0, st.IndentLevel - 1);
            return;
        }

        if (head[0] == "END")
        {
            st.IndentLevel = Math.Max(0, st.IndentLevel - 1);
            return;
        }

        if (head[0] == "ELSE")
        {
            st.IndentLevel = Math.Max(0, st.IndentLevel - 1);
            return;
        }

        if (head[0] == "CASE")
        {
            if (st.CaseBaseStack.Count > 0)
            {
                int caseBase = st.CaseBaseStack.Peek();
                st.IndentLevel = Math.Max(0, caseBase);
            }
            return;
        }
    }

    private static void PostAdjustIndent(State st, string[] head, string trimmed)
    {
        if (head.Length == 0) return;

        // Restore indent after WHILE line (so body stays in DO-body indent)
        if (head[0] == "WHILE")
        {
            if (!IsWhileDoRepeatSingleLine(trimmed))
            {
                st.IndentLevel++;
            }
            return;
        }

        if (head[0] == "UNTIL" && IsUntilDoHeader(trimmed))
        {
            st.IndentLevel++;
            return;
        }

        // Openers
        if (head[0] == "FOR")
        {
            st.IndentLevel++;
            return;
        }

        if (head[0] == "LOOP")
        {
            st.IndentLevel++;
            return;
        }

        // DO triggers indent; WHILE does not create a new level
        if (head[0] == "DO")
        {
            st.IndentLevel++;
            return;
        }

        if (head[0] == "BEGIN" && head.Length >= 2 && head[1] == "CASE")
        {
            st.IndentLevel++;
            st.CaseBaseStack.Push(st.IndentLevel);
            return;
        }

        if (head[0] == "CASE")
        {
            st.IndentLevel++;
            return;
        }

        if (head[0] == "END" && head.Length >= 2 && head[1] == "ELSE")
        {
            if (!IsSingleLineEndElse(trimmed))
            {
                st.IndentLevel++;
            }
            return;
        }

        if (head[0] == "ELSE")
        {
            st.IndentLevel++;
            return;
        }

        // Multiline IF header
        if (IsMultiLineIfHeader(trimmed))
        {
            st.IndentLevel++;
            return;
        }

        if (IsIfElseHeader(trimmed))
        {
            st.IndentLevel++;
            return;
        }

        // READ/WRITE THEN header
        if (IsReadWriteThenHeader(trimmed))
        {
            st.IndentLevel++;
            return;
        }

        // Single-line IF: no indent change
        if (IsSingleLineIf(trimmed))
            return;

        // DO handled above; WHILE handled above
    }

    // -----------------------------
    // Hanging THEN/ELSE merge
    // -----------------------------

    private static List<string> MergeHangingThenElse(List<string> lines)
    {
        var result = new List<string>(lines.Count);

        foreach (var line in lines)
        {
            if (line.Length == 0)
            {
                result.Add(string.Empty);
                continue;
            }

            // Do NOT merge include lines or column-1 comments into previous line
            if (IsInclude(line) || (line.Length > 0 && (line[0] == '*' || line[0] == '!' || line.StartsWith("REM", StringComparison.OrdinalIgnoreCase))))
            {
                result.Add(line);
                continue;
            }

            var trimmed = line.TrimStart();
            if (HangingThenElseRegex.IsMatch(trimmed) && result.Count > 0)
            {
                int prevIdx = result.Count - 1;
                if (result[prevIdx].Length > 0)
                {
                    result[prevIdx] = rtrim(result[prevIdx]) + " " + trimmed;
                }
                else
                {
                    result.Add(line);
                }
            }
            else
            {
                result.Add(line);
            }
        }

        return result;
    }
}
