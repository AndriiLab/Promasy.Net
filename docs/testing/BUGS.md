# Bugs found while writing unit tests

Every bug has a test which describes the correct behaviour. Until the bug is fixed the test is marked with
`[Fact(Explicit = true), Trait("Bug", "BUG-nnn")]`, so it does not run with the others. To run such tests:

```bash
dotnet run --project Tests/<project> -- -explicit only
```

After the fix remove `Explicit = true` and keep the trait. Status: `open`, `fixed` or `intended` (not a bug).

| Id | Status | Severity | Project | Where | Problem | Suggested fix | Test |
|---|---|---|---|---|---|---|---|
| BUG-001 | open | low | Persistence | `OrganizationSeed` | The user name is saved in lower case but looked up as configured, so a name with capital letters creates another administrator on every start. | Look it up in lower case. | `SeedTests.Second_start_adds_nothing_when_the_username_has_capital_letters` |
| BUG-002 | open | low | Application | `PasswordHelper` | BCrypt ignores everything after 72 bytes, but up to 300 characters are allowed. Passwords with the same first 72 bytes are interchangeable. | Limit the length to 72 bytes, or use the enhanced (pre-hashed) mode for new hashes. | `PasswordHelperTests.Every_character_of_a_long_password_matters` |
| BUG-003 | open | medium | Application | `PasswordHelper.Validate` | An empty stored hash throws, so login of an employee without a password returns 500. | Return false for an empty hash. | `PasswordHelperTests.Password_is_not_valid_for_an_employee_without_a_password` |
| BUG-004 | open | medium | Modules.Core | `DateOnlyConverter.Read` | An invalid date in the body, such as 2025-02-30, throws FormatException, which becomes 500. | Throw JsonException when the date cannot be parsed. | `EndpointTests.Wrong_date_in_the_body_is_a_bad_request` |
| BUG-005 | open | medium | Modules.Core | `PaginationExtensions.PaginateAsync` | An OrderBy which is not an entity property throws, which becomes 500. | Check the name against the entity model; answer 400 or use Id. | `PaginationTests.Unknown_order_field_does_not_fail_the_request` |
| BUG-006 | open | low | Modules.Auth | `UserContext` | A missing department or sub-department claim throws, a missing organization claim gives 0. | Use the same default for all three. | `UserContextTests.Missing_department_claims_are_handled_as_the_organization` |
| BUG-007 | open | medium | Modules.Auth | `UserContext.AsUserTime` | An unknown Time-Zone header throws. | Use TryFindSystemTimeZoneById and keep UTC. | `UserContextTests.Unknown_time_zone_is_ignored` |
| BUG-008 | open | high | Modules.Auth | `EmployeesRepository.GetEmployeeClaimsByIdAsync` | Several roles are joined into one claim, which IsInRole never matches, so role policies refuse the user. Only affects employees with several roles. | Add one claim per role; check the readers of the claim, also in the frontend. | `EmployeesRepositoryTests.Every_role_of_the_employee_is_in_the_claims` |
| BUG-009 | open | low | Modules.Auth | `GET /api/auth/permissions` | Answers 200 without a signed-in user. The list is empty then, so nothing leaks. May be intended. | Require authorization. | `AuthModuleTests.Permissions_need_a_user` |
| BUG-010 | open | low | Modules.Auth | `AuthModule, TokenHelper` | Tokens are signed with the ASCII bytes of the secret but checked with another encoding, so a secret with other letters makes every token invalid. | Use UTF-8 in both places. | `AuthModuleTests.Token_is_accepted_when_the_secret_has_other_than_ascii_letters` |
| BUG-011 | open | low | Modules.Files | `GetFileByNameRequest` | The pattern allows only extensions of three letters, so .xlsx is refused although it has a media type. | Allow three or four letters. | `FilesTests.Xlsx_files_can_be_requested` |
| BUG-012 | open | high | Modules.Cpv | `CpvsRepository.TrimCode` | The code is cut at the first zero, so 30, 301 or 30190000-7 find nothing. | Remove the check digit and only the zeros at the end, but keep at least two digits. | `CpvTests.Search_by_code_works_for_codes_with_zeros_inside` |
| BUG-013 | open | medium | Modules.Dashboard | `DashboardRepository.GetFundingLeftAsync` | The spending of the last month is 0 when nothing is left of the budget. | Do not skip the calculation when the rest is 0. | `DashboardTests.Spending_of_the_last_month_is_returned_when_nothing_is_left` |
| BUG-014 | open | medium | Modules.Dashboard | `DashboardRepository.GetFundingLeftAsync` | A budget counts for the year in which it was entered, not for the year of its finance source. May be intended. | Filter by the dates of the finance source. | `DashboardTests.Budget_belongs_to_the_year_of_its_finance_source` |
| BUG-015 | open | low | Units, Manufacturers, Suppliers | `IsNameUniqueAsync` | `%` and `_` in a name act as wildcards, so "B_x" is refused when "Box" exists. The searches have the same effect. | Escape the text before `ILike`, or compare in lower case. | `*ModuleTests.Wildcards_in_the_name_are_plain_text` |
