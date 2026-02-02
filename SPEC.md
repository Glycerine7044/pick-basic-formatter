# Pick BASIC Formatter Specification

This document defines the formatting rules implemented by the Pick BASIC formatter and exposed via the Web API service in this repo.

## 1. Gutter and margin

- Replace **tab** characters (`\t`) with **three spaces**.
- The **left margin for code lines** starts at **character 7**, meaning there are at least **6 leading spaces** on each **normal code line**.
- Each **indent level** increases indentation by **three spaces**.

The user should be able to specify the number of characters per tab in the config file. By default the vaule is 3.

### Effective indentation
- Normal code line indentation = `6 spaces + (indentLevel * 3 spaces)`.
- The user should be able to set the margin in config. By default it is 6.
- The indent level is always the number of spaces per tab, by default 3.

## 2. Trim trailing whitespace

- Trim **all** trailing whitespace from the end of every line.
- Blank lines must have all whitespace removed but **the line must not be removed** (blank line remains as an empty line).

The user should be able to disable this in the config by setting it to false. By default the setting is true.

## 3. Comments

A line is a comment line if, after optional leading whitespace, it begins with:

- `*` or `!`, **or**
- `REM` optionally followed by whitespace and comment text, or nothing at all (just the word `REM`).

### Comment indentation rules
- Comment lines are indented to the **same level as the current code indent** (same as normal code lines).
- Lines starting with `*%` are **not** comments and are indented like normal code lines.

## 4. Includes

Lines whose **first non-whitespace** starts with any of the following directives must be **left-trimmed** (no leading spaces):

- `$INSERT`
- `$INCLUDE`

The user should be able to configure a setting in config for lines that begin with a set of characters are always left aligned. By default the set is empty.

## 5. Labels

- A label line is a single word ending with a colon (`:`), with nothing else on the line (besides whitespace), e.g.:
`MY.LABEL:`
- It could also be a number, optionally followed by nothing or a comment initiator or regular code.
  - In this case the label is left justified and the code part of the line is indented as usual.
  - Example
`10 GOSUB 1000`
becomes
`10    GOSUB 1000`

`10:* Comment`
becomes
`10:   * Comment`

Label lines must always be **left-trimmed** (no leading spaces), regardless of the current indent level.

### Labels with content
- If a line starts with a label followed by other content on the same line (e.g., `100:  * COMMENT`), the line must be **left-trimmed** and not indented.
- Normalize spacing so the content begins at column 7 (left margin), with at least one space after the colon.

## 6. Reformat hanging THEN or ELSE clauses

If a line's first non-whitespace word is `THEN` or `ELSE`, it must be appended to the **previous** logical line separated by a single space.

Example (before):

```
      IF X=0
         THEN Y=1
         ELSE Y=0

      IF X=0
         THEN Y=1

      IF X=0
         ELSE Y=0
```

Example (after):

```
      IF X=0 THEN Y=1 ELSE Y=0

      IF X=0 THEN Y=0

      IF X=0 ELSE Y=0
```

Notes:
- Column-1 comments (`*`, `!`, `REM`) and include directives are not merged into prior lines.

The user should be specify whether hanging then/else clauses are merged. By default the value is false.

## 7. Indenting code blocks

For each new level of code blocks, indent increases by **three spaces** per level.

### Block constructs (starter / middle / end keywords)

The formatter recognizes and indents these block constructs:

- `FOR` / `[WHILE]` / `NEXT`
- `IF ... THEN` / `[END ELSE]` / `END`
  - `IF ... THEN` can be single-line or multi-line.
- `DO` / `[WHILE]` / `REPEAT`
- `LOOP` / `UNTIL ... DO` / `REPEAT`
- `READ` / `[END ELSE]` / `END`
  - `READ ... THEN ... ELSE ...` can be single-line or multi-line.
- `READU` / `[END ELSE]` / `END`
- `READVU` / `[END ELSE]` / `END`
- `MATREAD` / `[END ELSE]` / `END`
- `MATREADU` / `[END ELSE]` / `END`
- `WRITE` / `[ON ERROR]` / `[END ELSE]` / `END`
  - `WRITE ... [ON ERROR] ... [THEN] ... [ELSE] ...` can be single-line or multi-line.
- `BEGIN CASE` / `CASE` / `END CASE`
- `OPEN` / `END`
- `LOCATE ... THEN` / `[END ELSE]` / `END`
  - `LOCATE ... [THEN] ... ELSE ...` can be single-line or multi-line.

### Detailed indentation behavior

#### FOR / NEXT
- `FOR` increases indent **after** the line.
- `NEXT` decreases indent **before** the line.

#### IF / THEN / ELSE / END
- **Single-line IF**: `IF ... THEN <code>` (anything after `THEN`) or `IF ... ELSE <code>` (anything after `ELSE`) does **not** change indent.
- **Multi-line IF header**: `IF ... THEN` with nothing after `THEN` OR `IF ... ELSE` with nothing after `ELSE` increases indent **after** the line.
- **IF THEN/ELSE with trailing ELSE**: `IF ... THEN <code> ELSE` (nothing after `ELSE`) increases indent **after** the line (opens the ELSE block).
- `ELSE` decreases indent **before** the line and increases indent **after** the line.
- `END` decreases indent **before** the line.
- `END ELSE` is treated as:
  - decrease indent **before** the line (close THEN-body),
  - then increase indent **after** the line (open ELSE-body).

#### DO / WHILE / REPEAT
- `DO` increases indent **after** the line.
- `WHILE` is optional and is the exception:
  - It does **not** create a new indent level.
  - It is not indented relative to the `DO` line (it aligns with `DO`).
  - The body lines remain indented under the `DO` body level.
- `WHILE ... DO REPEAT` aligns with the `DO` line and does **not** increase indent (single-line loop).
- `REPEAT` decreases indent **before** the line.

#### LOOP / UNTIL / REPEAT
- `LOOP` increases indent **after** the line.
- `UNTIL ... DO` aligns with the `LOOP` line and increases indent **after** the line.
- `UNTIL ... DO REPEAT` aligns with the `LOOP` line and does **not** increase indent (single-line loop).
- `REPEAT` decreases indent **before** the line.

#### READ / READU / MATREAD / WRITE ... THEN/ELSE / LOCATE / OPEN
- A header line containing one of these keywords and ending with `THEN` or `ELSE` increases indent **after** the line.
- `END ELSE` and `END` behave as described above.

#### BEGIN CASE / CASE / END CASE
- `BEGIN CASE` increases indent **after** the line.
- `CASE` aligns to the case base indent and increases indent **after** the line for case body statements.
- `END CASE` returns indent to the level that existed at `BEGIN CASE` (closes the CASE block).

## 8. Example

### Before

```
DONE=0
FOR X=1 TO CNT UNTIL DONE=1
IF X=1 THEN Y=1 ELSE Y=0
IF X=N THEN
DO
WHILE NOT(DONE)
READ REC FROM FFILE,'TEST' THEN
* No action
END ELSE
BEGIN CASE
CASE Y=1
DONE=0
CASE 1
DONE=1
END CASE
END
REPEAT
END ELSE
* No action
END
NEXT X
```

### After

```
      DONE=0
      FOR X=1 TO CNT UNTIL DONE=1
         IF X=1 THEN Y=1 ELSE Y=0
         IF X=N THEN
            DO
            WHILE NOT(DONE)
               READ REC FROM FFILE,'TEST' THEN
                  * No action
               END ELSE
                  BEGIN CASE
                     CASE Y=1
                        DONE=0
                     CASE 1
                        DONE=1
                  END CASE
               END
            REPEAT
         END ELSE IF X=1 THEN
            * No action
         END ELSE
            * No action
         END
      NEXT X
```

## 9. Optional formatting overrides

The API supports optional behaviors when using the options endpoint:

- `NoFormatComments`: comment lines are always left-trimmed and do not affect indentation.
- `NoFormatChars`: if a line (after leading whitespace) starts with any provided character, the line is left-trimmed and does not affect indentation.
- `NoUndoHanging`: disables merging of hanging `THEN`/`ELSE` lines into the prior line.
