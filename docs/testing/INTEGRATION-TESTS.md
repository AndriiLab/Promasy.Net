# Scenarios for integration tests

Found while writing unit tests. The unit tests use SQLite and map one module at a time, so they cannot check these.

## PostgreSQL

- CPV search by description: full-text search and its GIN index. Suspected: short texts with a digit or a hyphen, such as "PH-7", are
  searched as codes and find nothing.
- Search of orders and order suggestions by description, also full-text.
- Real SQL of `VW_FinanceSources`, `VW_FinanceSubDepartments` and `FN_GetEmployeeShortName`. The unit tests use replacements.
- Generated columns `Order.Total` and `Employee.ShortName`, also for deleted orders and a missing middle name.
- `ILike` with Ukrainian letters and with `%` and `_` in the text.
- Migrations on an empty database and `PreparePersistence()`: roles, default organization, second start.

## Parallel requests

- Two refreshes with the same token: the advisory lock must let only one of them replace it.
- Two orders which together exceed one budget.

## Whole application

- Sign in, call an endpoint, refresh, revoke, with the real JWT authentication and cookies.
- Employee with several roles (BUG-008): role policies and permission conditions.
- `Accept-Language`: `uk`, `uk-UA` and unknown languages. Localization is added after `MapEndpoints`, so check that validation messages are translated.
- Client address behind a proxy (forwarded headers) in refresh tokens.
- Status codes of unhandled exceptions: no details may leak outside Development.
- `Program.cs` itself: the order of the middleware, Swagger, CORS. The unit tests register the same modules but do not run it.
- Order suggestions use `IgnoreQueryFilters()`: orders of other organizations are not returned on SQLite, repeat it on PostgreSQL.
