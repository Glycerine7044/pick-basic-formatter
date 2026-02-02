# Pick BASIC Formatter API

A small ASP.NET Core Web API that accepts Pick BASIC source text and returns the formatted text according to `SPEC.md`.

## Quick start

### Prereqs
- .NET 8 SDK

### Installation
```bash
dotnet restore
dotnet build
dotnet test
```

### Run
```bash
dotnet run --project PickBasicFormatterApi
```

The service listens on the default ASP.NET Core ports.

### CLI
Format a file in place:
```bash
dotnet run --project PickBasicFormatterApi -- "input.bas"
```

Format to a separate output file:
```bash
dotnet run --project PickBasicFormatterApi -- "input.bas" "output.bas"
```

## API

### POST /format

Accepts either:
- `text/plain` body containing the source text, **or**
- `application/json` with `{ "text": "..." }`

Returns:
- `text/plain` formatted output.

Example (plain text):
```bash
curl -s -X POST http://localhost:5000/format \
  -H "Content-Type: text/plain" \
  --data-binary @input.bas
```

Example (JSON):
```bash
curl -s -X POST http://localhost:5000/format \
  -H "Content-Type: application/json" \
  -d '{ "text": "DONE=0\nFOR X=1 TO 10\nNEXT X\n" }'
```

## Default formatter config

The API and CLI read formatter defaults from `PickBasicFormatterApi/appsettings.json`:

```json
{
  "FormatterDefaults": {
    "tabSize": 3,
    "leftMargin": 6,
    "trimTrailingWhitespace": true,
    "mergeHangingThenElse": false,
    "noFormatComments": false,
    "noFormatChars": ""
  }
}
```

Notes:
- `tabSize` and `leftMargin` are clamped to minimums (1 and 0 respectively) if invalid values are provided.
- `mergeHangingThenElse` controls whether hanging `THEN/ELSE` lines are merged by default.

## Optional API security

You can enable API key authentication and/or a simple rate limit via `PickBasicFormatterApi/appsettings.json`:

```json
{
  "ApiSecurity": {
    "apiKey": "change-me",
    "rateLimitPerMinute": 0
  }
}
```

Notes:
- `apiKey` is checked against the `X-API-Key` header for `/format` and `/format/options`. Leave it empty to disable auth.
- `rateLimitPerMinute` is a fixed-window limit per client IP. Set to `0` to disable rate limiting.

## Customizing for other Pick flavors (guide)

This section is a guide only; the steps below are not implemented in this repo.

1. Pull the repo.
2. Create a formatted version of the output file (for example, `correct_format.bas`).
3. Create an unformatted version of your input file (for example, `unformatted.bas`).
4. Open the project in Codex or Claude and ask it to generate a config file that will produce `correct_format.bas`, adding any needed options for your Pick flavor.

### POST /format/options

Accepts `application/json` with formatting options:

```json
{
  "text": "IF X=0\n   THEN Y=1\n",
  "options": {
    "noFormatComments": true,
    "noFormatChars": "$*",
    "noUndoHanging": true
  }
}
```

Returns:
- `text/plain` formatted output.

Example:
```bash
curl -s -X POST http://localhost:5000/format/options \
  -H "Content-Type: application/json" \
  -d '{ "text": "IF X=0\n   THEN Y=1\n", "options": { "noUndoHanging": true } }'
```

## Large inputs

The service is configured with a 10 MB request body limit in Kestrel and IIS in-process hosting.
