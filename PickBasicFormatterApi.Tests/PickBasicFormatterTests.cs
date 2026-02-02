using Xunit;
using System;
using System.IO;

public class PickBasicFormatterTests
{
    [Fact]
    public void ReplacesTabsAndTrimsTrailingWhitespace()
    {
        var input = "\tDONE=1  \r\n\t\tNEXT X\t\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      DONE=1",
            "      NEXT X",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void PreservesBlankLinesAsEmpty()
    {
        var input = "DONE=0\r\n   \r\nNEXT X\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      DONE=0",
            string.Empty,
            "      NEXT X",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void PreservesInputLineEndings()
    {
        var input = "DONE=0\nNEXT X\n";
        var expected = string.Join("\n", new[]
        {
            "      DONE=0",
            "      NEXT X",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IndentsColumnOneCommentsLikeCode()
    {
        var input = "* comment\r\n! note\r\nREM top\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      * comment",
            "      ! note",
            "      REM top",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IndentsNonColumnOneCommentsLikeCode()
    {
        var input = "   * comment\r\n   ! note\r\n   REM note\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      * comment",
            "      ! note",
            "      REM note",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void LeftTrimsIncludeDirectives()
    {
        var input = "   $INSERT ABC\r\n  $INS DEF\r\n $INCLUDE GHI\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "$INSERT ABC",
            "$INS DEF",
            "$INCLUDE GHI",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void LeftTrimsLabelLines()
    {
        var input = "   MY.LABEL:\r\n";
        var expected = "MY.LABEL:\r\n";

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void LeftTrimsLabelLinesWithContent()
    {
        var input = "   100:* SUBROUTINE\r\n";
        var expected = "100:  * SUBROUTINE\r\n";

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void LeftTrimsNumericLabelsWithoutColon()
    {
        var input = "   10 GOSUB 1000\r\n";
        var expected = "10    GOSUB 1000\r\n";

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void HonorsCustomTabSizeAndLeftMargin()
    {
        var input = "DO\r\nX=1\r\nREPEAT\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "    DO",
            "      X=1",
            "    REPEAT",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input, new PickBasicFormatter.FormatOptions
        {
            LeftMargin = 4,
            TabSize = 2
        });

        Assert.Equal(expected, result);
    }

    [Fact]
    public void PreservesTrailingWhitespaceWhenDisabled()
    {
        var input = "X=1   \r\n";
        var expected = "      X=1   \r\n";

        var result = PickBasicFormatter.Format(input, new PickBasicFormatter.FormatOptions
        {
            TrimTrailingWhitespace = false
        });

        Assert.Equal(expected, result);
    }

    [Fact]
    public void PreservesWhitespaceOnlyLinesWhenTrimDisabled()
    {
        var input = "   \r\n";
        var expected = "   \r\n";

        var result = PickBasicFormatter.Format(input, new PickBasicFormatter.FormatOptions
        {
            TrimTrailingWhitespace = false
        });

        Assert.Equal(expected, result);
    }

    [Fact]
    public void MergesHangingThenElseLines()
    {
        var input = "IF X=0\r\n   THEN Y=1\r\n   ELSE Y=0\r\n";
        var expected = "      IF X=0 THEN Y=1 ELSE Y=0\r\n";

        var result = PickBasicFormatter.Format(input, new PickBasicFormatter.FormatOptions
        {
            NoUndoHanging = false
        });

        Assert.Equal(expected, result);
    }

    [Fact]
    public void DoesNotMergeHangingThenElseByDefault()
    {
        var input = "IF X=0\r\n   THEN Y=1\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      IF X=0",
            "      THEN Y=1",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void DoesNotMergeHangingThenElseWhenDisabled()
    {
        var input = "IF X=0\r\n   THEN Y=1\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      IF X=0",
            "      THEN Y=1",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input, new PickBasicFormatter.FormatOptions
        {
            NoUndoHanging = true
        });

        Assert.Equal(expected, result);
    }

    [Fact]
    public void LeftTrimsCommentsWhenNoFormatCommentsEnabled()
    {
        var input = "   * comment\r\n   REM note\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "* comment",
            "REM note",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input, new PickBasicFormatter.FormatOptions
        {
            NoFormatComments = true
        });

        Assert.Equal(expected, result);
    }

    [Fact]
    public void LeftTrimsLinesWithNoFormatChars()
    {
        var input = "   $INCLUDE FILE\r\n   * note\r\nNEXT\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "$INCLUDE FILE",
            "* note",
            "      NEXT",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input, new PickBasicFormatter.FormatOptions
        {
            NoFormatChars = "$*"
        });

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IndentsIfElseBlocks()
    {
        var input = "IF X=0\r\nELSE Y=1\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      IF X=0 ELSE Y=1",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IndentsIfThenElseHeaderWithElseOnly()
    {
        var input = string.Join("\r\n", new[]
        {
            "IF X=1 THEN A=1 ELSE",
            "B=2",
            "END",
            string.Empty
        });

        var expected = string.Join("\r\n", new[]
        {
            "      IF X=1 THEN A=1 ELSE",
            "         B=2",
            "      END",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IndentsDoWhileRepeatBlocks()
    {
        var input = "DO\r\nWHILE X>0\r\nY=1\r\nREPEAT\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      DO",
            "      WHILE X>0",
            "         Y=1",
            "      REPEAT",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void AlignsWhileDoRepeatSingleLine()
    {
        var input = string.Join("\r\n", new[]
        {
            "DO",
            "X=1",
            "WHILE X=1 DO REPEAT",
            "NEXT.LINE",
            string.Empty
        });

        var expected = string.Join("\r\n", new[]
        {
            "      DO",
            "         X=1",
            "      WHILE X=1 DO REPEAT",
            "      NEXT.LINE",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IndentsLoopUntilDoBlocks()
    {
        var input = "LOOP\r\nUNTIL DONE DO\r\nX=1\r\nREPEAT\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      LOOP",
            "      UNTIL DONE DO",
            "         X=1",
            "      REPEAT",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void AlignsUntilDoRepeatSingleLine()
    {
        var input = string.Join("\r\n", new[]
        {
            "LOOP",
            "X=1",
            "UNTIL X=1 DO REPEAT",
            "NEXT.LINE",
            string.Empty
        });

        var expected = string.Join("\r\n", new[]
        {
            "      LOOP",
            "         X=1",
            "      UNTIL X=1 DO REPEAT",
            "      NEXT.LINE",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IndentsBeginCaseBlocks()
    {
        var input = "BEGIN CASE\r\nCASE 1\r\nY=1\r\nCASE 2\r\nY=2\r\nEND CASE\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      BEGIN CASE",
            "         CASE 1",
            "            Y=1",
            "         CASE 2",
            "            Y=2",
            "      END CASE",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IndentsReadThenEndElseBlocks()
    {
        var input = "READ REC THEN\r\nY=1\r\nEND ELSE\r\nY=0\r\nEND\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      READ REC THEN",
            "         Y=1",
            "      END ELSE",
            "         Y=0",
            "      END",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IndentsReadThenElseBlocks()
    {
        var input = "READ REC THEN Y=1 ELSE Y=0";
        var expected = "      READ REC THEN Y=1 ELSE Y=0";

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IndentsReadvuThenElseBlocks()
    {
        var input = string.Join("\r\n", new[]
        {
            "READVU ID.LAST FROM SEQ.FILE,NAME THEN OK=1 ELSE",
            "X=1",
            "END",
            string.Empty
        });

        var expected = string.Join("\r\n", new[]
        {
            "      READVU ID.LAST FROM SEQ.FILE,NAME THEN OK=1 ELSE",
            "         X=1",
            "      END",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IndentsMatreaduThenBlocks()
    {
        var input = string.Join("\r\n", new[]
        {
            "MATREADU CO.ITEM FROM CO.FILE,ITEM.ID THEN",
            "X=1",
            "END",
            string.Empty
        });

        var expected = string.Join("\r\n", new[]
        {
            "      MATREADU CO.ITEM FROM CO.FILE,ITEM.ID THEN",
            "         X=1",
            "      END",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void DoesNotIndentAfterSingleLineReadThenElse()
    {
        var input = "READV COLOR.LIST FROM CONTROL.FILE,'SYSTEM.COLORS',1 ELSE COLOR.LIST=''\r\nNEXT.LINE\r\n";
        var expected = string.Join("\r\n", new[]
        {
            "      READV COLOR.LIST FROM CONTROL.FILE,'SYSTEM.COLORS',1 ELSE COLOR.LIST=''",
            "      NEXT.LINE",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void KeepsEndElseSingleLineAlignedWithCurrentIndent()
    {
        var input = string.Join("\r\n", new[]
        {
            "READ KEY.LST FROM PDATA.FILE,'KEY.LST.':PORT:'P' THEN",
            "READ KEY2.LST FROM PDATA.FILE,'KEY2.LST.':PORT:'P' THEN",
            "READ KEY3.LST FROM PDATA.FILE,'KEY3.LST.':PORT:'P' THEN",
            "READ CMD.LST FROM PDATA.FILE,'CMD.LST.':PORT:'P' ELSE PASS.READ=FALSE",
            "END ELSE PASS.READ=FALSE",
            "END ELSE PASS.READ=FALSE",
            "END ELSE PASS.READ=FALSE",
            string.Empty
        });

        var expected = string.Join("\r\n", new[]
        {
            "      READ KEY.LST FROM PDATA.FILE,'KEY.LST.':PORT:'P' THEN",
            "         READ KEY2.LST FROM PDATA.FILE,'KEY2.LST.':PORT:'P' THEN",
            "            READ KEY3.LST FROM PDATA.FILE,'KEY3.LST.':PORT:'P' THEN",
            "               READ CMD.LST FROM PDATA.FILE,'CMD.LST.':PORT:'P' ELSE PASS.READ=FALSE",
            "            END ELSE PASS.READ=FALSE",
            "         END ELSE PASS.READ=FALSE",
            "      END ELSE PASS.READ=FALSE",
            string.Empty
        });

        var result = PickBasicFormatter.Format(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void FormatsSampleFileToExpectedOutput()
    {
        var repoRoot = FindRepoRoot();
        var inputPath = Path.Combine(repoRoot, "unformatted.bas");
        var expectedPath = Path.Combine(repoRoot, "correct_format.bas");

        var input = File.ReadAllText(inputPath);
        var expected = NormalizeLineEndings(File.ReadAllText(expectedPath));

        var result = PickBasicFormatter.Format(input);

        if (!string.Equals(expected, result, StringComparison.Ordinal))
        {
            var message = BuildFirstDiffMessage(expected, result);
            Assert.Fail(message);
        }
    }

    private static string NormalizeLineEndings(string value)
        => value.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");

    private static string BuildFirstDiffMessage(string expected, string actual)
    {
        var expectedLines = expected.Split(new[] { "\r\n" }, StringSplitOptions.None);
        var actualLines = actual.Split(new[] { "\r\n" }, StringSplitOptions.None);
        var min = Math.Min(expectedLines.Length, actualLines.Length);

        for (int i = 0; i < min; i++)
        {
            if (!string.Equals(expectedLines[i], actualLines[i], StringComparison.Ordinal))
            {
                return "First diff at line " + (i + 1) + ": expected '" + expectedLines[i] + "' but got '" + actualLines[i] + "'.";
            }
        }

        if (expectedLines.Length != actualLines.Length)
        {
            return "Line count differs: expected " + expectedLines.Length + ", actual " + actualLines.Length + ".";
        }

        return "Content differs but no line diff found.";
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 6; i++)
        {
            var candidate = Path.Combine(dir, "unformatted.bas");
            if (File.Exists(candidate))
            {
                return dir;
            }

            var parent = Directory.GetParent(dir);
            if (parent == null)
            {
                break;
            }

            dir = parent.FullName;
        }

        throw new FileNotFoundException("Could not locate repo root containing unformatted.bas");
    }

}
