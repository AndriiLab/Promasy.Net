# Bugs found while writing unit tests

Every bug has a test which describes the correct behaviour. Until the bug is fixed the test is marked with
`[Fact(Explicit = true), Trait("Bug", "BUG-nnn")]`, so it does not run with the others. To run such tests:

```bash
dotnet run --project Tests/<project> -- -explicit only
```

After the fix remove `Explicit = true` and keep the trait. Status: `open`, `fixed` or `intended` (not a bug).

| Id | Status | Severity |
|---|---|---|

