# ProMaSy: Java desktop → .NET web migration analysis

Reference document comparing the legacy Java application with the current .NET rewrite.
Written for reuse: it records *where things live* in both codebases, *what maps to what*,
and *what is still open*, so a later session can pick up without re-exploring.

| | Legacy | Current |
|---|---|---|
| Repository | https://github.com/AndriiLab/promasy | https://github.com/AndriiLab/Promasy.Net |
| Version / commit | ProMaSy 0.8.4.0, `9acbdc3` | branch `feature/unit-tests`, `03e4df6` |
| Stack | Java 8, Swing, Hibernate/JPA, JasperReports, Gradle | .NET 10 minimal API, EF Core, PostgreSQL 17, Vue 3 + Vite + PrimeVue 4 |
| Size | 182 `.java` files | 12 modules + 5 supporting projects + SPA |
| DB access | Client → PostgreSQL directly over JDBC | Client → HTTPS API → PostgreSQL |
| Tests | 30 unit test classes, 12 integration test classes (Testcontainers) | 737 unit tests in 17 projects, run in CI; no integration tests, none for the frontend |

Analysis date: 2026-12-26 (first version: 2026-08-26). Line numbers refer to the commits above.

---

## 1. Legacy project structure (quick map)

Root package `com.github.andriilab.promasy`, three top-level packages:

```
domain/       JPA entities grouped by aggregate
  bid/entities         Bid, BidStatus, AmountUnit, ReasonForSupplierChoice, CpvAmount (POJO, not an entity)
  bid/enums            BidType, Status, ProcurementProcedure
  cpv/entities         Cpv
  finance/entities     Finance, FinanceDepartment      finance/enums   Fund
  item/entities        Producer, Supplier
  organization/…       Institute, Department, Subdepartment, Employee, Address
                       enums: Role, CityTypes, StreetTypes
  registration/        RegistrationTicket
  versioning/          Version
  AbstractEntity, IEntity, EmptyModel

data/         persistence + services
  repositories/        one per aggregate, JPQL + Criteria API (uses generated metamodel Bid_, Employee_)
  queries/             parameter objects: GetBidsQuery, GetFinance{Left,Spent,Assigned,Unassigned}AmountQuery,
                       GetFinanceDepartment{Left,Spent}AmountQuery, GetEmployeesQuery, CpvRequestQuery
  commands/            ICommand<T>: Create/Update/Delete/RefreshCommand + CommandsHandler
  storage/             DbConnector (enum singleton, ONE shared EntityManager), Storage, LocalStorage,
                       ConnectionSettings  ← serializes JDBC user+password to settings.ser
  authorization/       LoginData (static current user), PasswordUtils (SHA-256 + long salt)
  reports/             ReportsGenerator + models/ (BidReportModel, CpvAmountReportModel, *ReportRequest)

app/          Swing UI
  view/<feature>/      XPanel + XPanelListener + EmptyXPanelListener trio per feature
                       amunits, bids (+bids/status), conset, cpv, employee, finance, login,
                       organization, producer, reports/bids, reports/cpv, supplier
  components/          reusable widgets, dialogs, toolbars, MainFrameMenuBar
  controller/          Controller (~860 lines) — implements every listener, the only place views touch data
  commons/             Labels, Icons, Colors, Fonts, Validator, Formatters
```

Other notable paths: `reports/*.jrxml` (Jasper templates, `.jasper` compiled on demand),
`sql/db_clean.sql` (schema bootstrap), `src/markdown/MANUAL.md` (Ukrainian user manual),
`libs/google-roboto-2.138.jar` (Jasper font extension, required for Cyrillic).

**Key architectural facts**

- `Controller` is a listener hub; views never import `data`.
- Writes go through `ICommand` → `CommandsHandler` → repository resolved by entity class.
  Reads go through repositories on `Storage` (public final fields `storage.BIDS`, `storage.FINANCES`, …).
- `AbstractEntity`: `TABLE_PER_CLASS` inheritance, audit columns
  (`createdEmployee/createdDate/modifiedEmployee/modifiedDate`), `@Version` optimistic locking,
  `equals`/`hashCode` on `modelId` only.
- Deletes are soft (`Repository.delete` flips `active=false`); every query must filter `active = true`.
- New entities must be registered in `META-INF/persistence.xml` (no auto-scan), `Storage`,
  `EmptyModel` and `sql/db_clean.sql`.
- Startup version gate: DB `version` table holds a minimum client version; older clients refuse to run.

---

## 2. Current project structure (quick map)

```
Promasy.Core         primitives, entity base types (Entity, OrganizationEntity, IBaseEntity,
                     ISoftDeletable, IOrganizationAssociated), shared resources
Promasy.Domain       entities + enums, folders: Employees, Finances, Manufacturers, Orders,
                     Organizations, Suppliers, Vocabulary; Resources/ holds localized enum names
Promasy.Application  interfaces (IDatabase, IUserContext, IRules<T>, IRepository, IService),
                     Security/PasswordHelper, Persistence/Views/{FinanceSourceView, FinanceSubDepartmentsView}
Promasy.Persistence  PromasyContext, Configurations/, Triggers/, Seed/, Migrations/
Modules/*            Auth, Core, Cpv, Dashboard, Employees, Files, Finances, Manufacturers,
                     Orders, Organizations, Suppliers, Units
Promasy.Web.Api      composition root only
Promasy.Web.Frontend Vue 3 SPA
Migration/           migration.sql — data migration from the legacy schema
UnitTests/           one xunit.v3 project per backend project + Promasy.Tests.Common (SQLite, module test host)
docs/                this document; testing/BUGS.md, testing/INTEGRATION-TESTS.md
.junie/guidelines/   permissions.md — implementation/verification checklist
```

**Module convention** — each implements `IModule` (`Tag`, `RoutePrefix`, `RegisterServices`,
`MapEndpoints`). `services.RegisterModule<XModule>(configuration)` registers FluentValidation
validators (incl. internal), Scrutor-scans `IService`/`IRepository`/`IRules<>` as scoped, and stores
the module for `app.MapEndpoints()`. Per-module folders: `Dtos/`, `Models/` (request record +
Mapperly `[Mapper]` + validator in one file), `Interfaces/`, `Repositories/`. Nested route groups
are `SubModule`s (`DepartmentsSubModule`, `SubDepartmentsSubModule`,
`FinanceSubDepartmentsSubModule`, `ReasonForSupplierChoiceSubModule`).

**Frontend** — `src/pages/*.vue` route targets, `src/routes.ts`, `src/services/api/*.ts` over the
`Fetch` helper, `src/store/session.ts` (Pinia: token, user, permissions, locale, dark mode,
selected year), `src/components/AppMenu.vue` + nav model in `src/views/Main.vue`.

**Persistence facts**

- `IDatabase` over `PromasyContext`; repositories never take the `DbContext`.
- Triggers (EntityFrameworkCore.Triggered): `EntityTrigger` (audit stamps), `SoftDeletableTrigger`
  (delete → `Deleted = true`), `OrganizationAssociatedTrigger` (stamps `OrganizationId` on insert).
- Global filters via Z.EntityFramework.Plus in the `PromasyContext` constructor: `Organization` by id,
  `IOrganizationAssociated` by `OrganizationId`, `FinanceSubDepartment` and its view through `FinanceSource`.
  Soft-delete query filter for every `ISoftDeletable` is set in `PromasyContext.ConfigureSoftDeleteFilter`. A required
  reference to a deleted record therefore hides the referencing record too.
- Two SQL views back the money math: `VW_FinanceSources`, `VW_FinanceSubDepartments`.
- Custom DB function `FN_GetEmployeeShortName`.
- `Employee.UserName` has a unique index over all organizations, deleted employees excluded.

**Permissions** — declared at map time:

```csharp
.WithAuthorization(app, Tag, summary, PermissionAction.Read, RoleName.Administrator)
.WithAuthorizationAndValidation<TRequest>(app, Tag, summary, PermissionAction.Update,
    (RoleName.Administrator, PermissionCondition.Allowed), (RoleName.User, PermissionCondition.SameUser))
```

`PermissionAction`: None, List, Get, Create, Update, Delete, Merge, Export.
`PermissionCondition`: Forbidden=0, Allowed=1, SameOrganization=2, SameDepartment=3,
SameSubDepartment=4, SameUser=5 — aggregated with `Min()` so the least restrictive role wins.
`GET /api/auth/permissions` returns the matrix; the frontend mirrors it in
`services/permissions-service.canAccess(tag, action, params)`.

---

## 3. Name mapping (legacy → current)

| Java | .NET | Note |
|---|---|---|
| `Bid` | `Order` | |
| `BidStatus` / `Status` | `OrderStatusHistory` / `OrderStatus` | |
| `BidType` | `OrderType` | Material=1, Equipment=2, Service=3 |
| `Finance` | `FinanceSource` | |
| `FinanceDepartment` | `FinanceSubDepartment` | |
| `Fund` | `FinanceFundType` | CommonFund / SpecialFund |
| `Producer` | `Manufacturer` | |
| `AmountUnit` | `Unit` | |
| `Institute` | `Organization` | |
| `Subdepartment` | `SubDepartment` | |
| `Role` (enum, one per employee) | `Role` entity + `RoleName` enum; the schema allows many per employee, the validators require exactly one | `ACCOUNTANT`→`ChiefAccountant`, `ECONOMIST`→`ChiefEconomist` |
| `Cpv` | `Cpv` (Vocabulary) | |
| `RegistrationTicket` | — | not ported |
| `Version` | — | not ported (desktop version gate) |
| `CpvAmount` (report POJO) | — | not ported |
| `ProcurementProcedure` | — | not ported |

Field-level changes worth knowing:

- `Bid.amount` was `int`; `Order.Amount` is `decimal`, and `Order.Total` is persisted.
- `Bid.kekv` was `Integer` with a default derived from `BidType`; `Order.Kekv` is a nullable
  `string` validated only for max length.
- `Finance.kpkvk` was `Integer`; `FinanceSource.Kpkvk` is `string`.
- Dates: `java.sql.Date` → `DateOnly`; timestamps → `DateTime` (UTC).
- `Employee.ShortName` and `Order.Total` are generated columns. `Total` is 0 for deleted orders and for negative sums.
- `Order.ManufacturerId`, `SupplierId`, `ReasonId` are nullable; `UnitId`, `CpvId`,
  `FinanceSubDepartmentId` are required.

---

## 4. Endpoint inventory

| Module | Route prefix | Endpoints |
|---|---|---|
| Auth | `/api/auth` | POST login, GET refresh, POST revoke, GET permissions |
| Cpv | `/api/cpv` | GET list (parentId/id/search), GET `{code}` |
| Dashboard | `/api/dashboard` | GET orders-count?year, GET funding-left?year&type |
| Employees | `/api/employees` | GET list, GET `{id}`, POST, PUT `{id}`, DELETE `{id}`, POST `{id}/change-password` |
| Files | `/api/files` | GET `{fileName}` |
| Finances | `/api/finances` | GET all-fund-types, GET list, GET `{id}`, POST, PUT `{id}`, DELETE `{id}` |
| FinanceSubDepartments | `/api/finances/{financeId}/sub-departments` | GET list, GET `{subDepartmentId}`, POST, PUT, DELETE + `/api/departments/{departmentId}/sub-departments/{subDepartmentId}/finances` |
| Manufacturers | `/api/manufacturers` | GET list, GET `{id}`, POST, PUT, DELETE, POST merge |
| Orders | `/api/orders` | GET list, GET suggestions, GET `{id}`, POST, PUT, DELETE, POST export/pdf |
| ReasonForSupplierChoice | `/api/orders/reasons-for-supplier-choice` | GET list, GET `{id}`, POST, PUT, DELETE, POST merge |
| Organizations | `/api/organizations` | GET all-city-types, GET all-street-types, GET list, GET `{id}`, PUT `{id}` — **POST and DELETE commented out** |
| Departments | `/api/organizations/{organizationId}/departments` | GET list, GET `{id}`, POST, PUT, DELETE |
| SubDepartments | `…/departments/{departmentId}/sub-departments` | GET list, GET `{id}`, POST, PUT, DELETE |
| Suppliers | `/api/suppliers` | GET list, GET `{id}`, POST, PUT, DELETE, POST merge |
| Units | `/api/units` | GET list, GET `{id}`, POST, PUT, DELETE, POST merge |

**Permission coverage audit** (which endpoints go through the permission matrix):

- Full `WithAuthorizationAndValidation` coverage: Orders, Finances, FinanceSubDepartments,
  Employees, Departments, SubDepartments, Manufacturers, Suppliers, Units,
  ReasonForSupplierChoice, Files (role-only), merge endpoints (Administrator only).
- `RequireAuthorization()` only, no matrix entry: **Dashboard** (both endpoints), **Cpv** (both),
  Orders suggestions, the FinanceSubDepartments list by source, and the `GET` list/detail endpoints of Employees,
  Manufacturers, Suppliers, Units, ReasonForSupplierChoice, Departments, SubDepartments, Organizations.
  `GET /api/auth/permissions` needs a signed-in user too.
- No authorization: login, refresh and revoke, and the enum lists `all-fund-types`, `all-city-types`, `all-street-types`.
  `CompositionTests` in `Promasy.Web.Api.UnitTests` holds this list, so a new open endpoint fails the test.
- Organizations has only `UpdateOrganizationRequest` gated; `CreateOrganizationRequest` has a
  validator registered but no live endpoint.

Frontend routes (`src/routes.ts`): Dashboard, Cpv, Units, Manufacturers, Suppliers,
ReasonsForSupplierChoice, Finances, FinanceSubDepartments, **OrdersByCpv → `/reports/cpv-orders`**,
Organization, Departments, SubDepartments, Employees (+ by department / sub-department),
EmployeeView / EmployeeCreate / EmployeeMe, Orders (six filter variants), OrderView / OrderNew,
plus Login, Logout, 404, 403, error.

---

## 5. Feature carryover

Legend: **carried** = works · **partial** = schema/route exists, behaviour incomplete ·
**missing** = not implemented · **obsolete** = desktop-only concern, correctly dropped.

### Procurement core

| Legacy feature | Current home | Status |
|---|---|---|
| Bids: create/edit/list, type, KEKV, catalogue no., unit price × amount, procurement start date | `Modules/Orders`, `Orders.vue`, `OrderView.vue` | carried |
| Bid status workflow (`StatusDialog`) Created → Submitted → Posted in Prozorro → Received / Not received / Declined, with history table | `OrderStatusHistory` table + read-only badge | **partial** |
| Reference data: suppliers, producers, amount units, reasons for supplier choice (`AbstractCEDDialog`) | `Modules/Suppliers`, `Manufacturers`, `Units`, `ReasonForSupplierChoiceSubModule` | carried (+ merge) |
| CPV vocabulary browse and search | `Modules/Cpv`, `Cpv.vue` | carried (read-only) |

### Money

| Legacy feature | Current home | Status |
|---|---|---|
| Finance sources: number, name, fund type, KPKVK, validity window, per-type ceilings | `FinanceSource`, `Finances.vue` | carried |
| Per-subdepartment allocation | `FinanceSubDepartment`, `FinanceSubDepartments.vue` | carried |
| Assigned / spent / unassigned / left amounts (5 JPQL parameter-object queries) | SQL views `VW_FinanceSources`, `VW_FinanceSubDepartments` | carried, improved |
| Budget ceiling check | moved from Swing panel into a server transaction with rollback | carried, fixed |

### Organization and people

| Legacy feature | Current home | Status |
|---|---|---|
| Institute / department / subdepartment / address editors | `Modules/Organizations` + sub-modules | carried (org create/delete disabled) |
| Employees, one role each | `Modules/Employees`, + change-password | carried, improved |
| Self-registration via registration tickets (admin sets a count; login screen creates the account) | — | **missing** |

### Reports and output

| Legacy feature | Current home | Status |
|---|---|---|
| Bids report `Bids_Report.jrxml`, signatories picked per role (director, head of dept., liable employee, accountant, economist, tender secretary) | `OrderExporter` (QuestPDF) + `OrderGroup` + `Modules/Files` | carried |
| CPV amounts report `CPV_Amount_Report.jrxml` | `CpvOrders.vue` is the stock "Empty Page" stub | **missing** |
| Export to Excel / table file | — | **missing** |
| Direct table print | — | missing (browser print is the substitute) |

### Cross-cutting

| Legacy feature | Current home | Status |
|---|---|---|
| Soft delete + audit stamping in `Repository` | EF Core triggers | carried, improved |
| Optimistic locking (`@Version`) | — | **missing (regression)** |
| SHA-256 + long salt passwords | BCrypt, legacy scheme accepted and upgraded on login | carried, improved |
| Ukrainian `LabelsBundle.properties` | en-US + uk (server resources + vue-i18n) | carried, improved |
| Existing production data | `Migration/migration.sql`, see [section 11](#11-data-migration) | carried |
| Connection-settings dialog, version gate, calculator, in-app manual/about | — | obsolete |

### New in .NET (no legacy equivalent)

- **Dashboard** — order count for the selected year with a month-over-month delta, remaining
  funding per order type (4 tiles).
- **Order suggestions** — `GET /api/orders/suggestions` autocompletes from previous orders.
- **Duplicate merge** — administrator-only, for manufacturers, suppliers, units, reasons.
- **Order groups** — a generated document is an entity with its own signatories, status
  (`Created` → `FileGenerated`) and file key.
- **Refresh-token rotation** — revocation with reason (Revoked / Replaced / Compromised) and
  replacement chaining. A password change revokes all active sessions of the employee.
- **Many roles per employee** — in the schema and in the permission aggregation only: `CreateEmployeeRequest` and
  `UpdateEmployeeRequest` still require exactly one role.
- **Multi-tenancy** — `OrganizationEntity` + global query filter + insert trigger.
- **Server-side paging / filtering / sorting** on every list endpoint.
- **English locale**, **OpenAPI/Swagger** (endpoint descriptions carry the permission matrix),
  **year scoping** in session state.

---

## 6. Issues the rewrite fixed

1. **Authorization became enforceable.** In Java, roles only toggled menu items and combo boxes
   (`MainFrameMenuBar`, `BidsListPanel:383`); the client held a live JDBC connection, so any user
   could issue any SQL. Now: role policies + per-row conditions evaluated server-side, with the
   matrix mirrored to the UI.
2. **Database credentials left the client.** `ConnectionSettings` serialized
   `javax.persistence.jdbc.user` / `.password` into `settings.ser` in the working directory of every
   workstation. Now the connection string lives on the server; clients hold a JWT + refresh cookie.
3. **The budget ceiling is enforced, not merely displayed.** `CreateBidPanel:550` read the remaining
   amount and popped `ErrorOptionPane.insufficientFunds` before saving — bypassable and race-prone.
   `OrdersRepository.CreateAsync/UpdateAsync` now save inside a transaction, re-read the spend view,
   and roll back with *"Insufficient funds for the order"* if the budget of the order's type goes negative.
   An order which stays in its budget and does not grow is accepted even when the budget is already exceeded.
   A finance source or budget cannot be lowered below what is assigned or spent.
4. **One `EntityManager` per process is gone.** `DbConnector` was an enum singleton holding a single
   long-lived `EntityManager` shared by every repository. Now: scoped `DbContext` per request.
5. **Password hashing.** SHA-256 with a `long` salt and no iterations → BCrypt, with the old scheme
   still validated and rewritten transparently on first login (`PasswordHelper.Validate`,
   `AuthService.cs:28`, `Salt` nulled after upgrade).
6. **Quantities are decimal.** `int amount` could not express 0.5 kg of a reagent.
7. **Lists are paged at the database** instead of whole result sets held in Swing table models.
8. **Plumbing is generated, not hand-written.** Mapperly compile-time mappers, FluentValidation per
   request record, Scrutor DI scanning — replacing anonymous listener classes, manual field copying
   and ad-hoc static validators.
9. **Multi-tenancy** where the legacy schema assumed one institute per database.
10. **Localization is no longer single-language and no longer requires escaping** (`\uXXXX`
    unicode-escaped property files → resx + JSON).

---

## 7. Open gaps

Ordered by how much real workflow they block.

### 7.1 Order lifecycle never advances — *partial*

The schema is correct: `OrderStatusHistory` exists with the full six-value enum, the list projection
reads the latest entry (`OrdersRepository.cs:129`), and `Orders.vue:91` renders an
`OrderStatusBadge`. But `CreateAsync` writes one `Created` row (`OrdersRepository.cs:249-252`) and
nothing ever writes another — there is no status endpoint and no history view. Every order is
permanently "Created", so the badge column actively misleads. Only migrated orders can have another status, and it
can not be changed any more.

To match the legacy behaviour: a status history list with the next status preselected, and a
soft-delete cascade over statuses (the .NET delete already does this cascade correctly,
`OrdersRepository.cs:330-335`).

Files: `Modules/Promasy.Modules.Orders/Repositories/OrdersRepository.cs:249`,
`Promasy.Domain/Orders/OrderStatus.cs`, legacy `app/view/bids/status/StatusDialog.java`.

### 7.2 CPV amounts report is a placeholder — *missing*

`Promasy.Web.Frontend/src/pages/CpvOrders.vue` still contains the stock Sakai "Empty Page" markup,
yet it is routed at `/reports/cpv-orders` (`routes.ts:70-72`) and linked from the Finances menu
(`views/Main.vue:64`) — a user can reach a dead page today.

What the legacy report did (`app/view/reports/cpv/CpvAmountDialog.java`,
`data/reports/models/CpvAmountReportModel.java`):

- aggregate the year's bids by CPV code **and** bid type into `CpvAmount` rows;
- colour each row against the **50 000 UAH threshold** (hard-coded twice: `CpvAmountDialog:68` and
  `CpvAmountReportModel:37`);
- from that threshold pick the procurement procedure — `OPEN_AUCTION` above, `BELOW_THRESHOLD`
  below — out of the ten-value `ProcurementProcedure` enum;
- collect the distinct KPKVK values behind each row;
- editable notation column, tender-committee resolution number + date, drill-down to the
  contributing bids (`CpvAmountDetailDialog`);
- render via `CPV_Amount_Report.jrxml`.

`ProcurementProcedure` was not ported at all, so the enum this report needs does not exist yet.

### 7.3 No spreadsheet export — *missing*

The legacy File menu offered "export to table file" from every grid
(`MainFrameMenuBar.java:20`). PDF is the only implemented output, though
`Modules/Promasy.Modules.Files/Helpers/MediaTypeNameHelper.cs:23-25` already returns MIME types for
`.csv`, `.xls` and `.xlsx` — the intent is in the code, the writer is not. Still listed under TODO
in `README.md`.

### 7.4 Concurrent edits overwrite silently — *regression*

Every legacy entity carried a JPA `@Version` column, so a stale update failed loudly. No .NET entity
declares a concurrency token — `UpdateAsync` loads the row, overwrites every field, saves. Two
people editing the same finance allocation (exactly the scenario the funds check exists for) get no
warning.

Cheapest fix on PostgreSQL: `builder.Property<uint>("xmin").IsRowVersion()` in
`Promasy.Persistence/Configurations/BaseConfiguration.cs`, then surface
`DbUpdateConcurrencyException` through `PromasyExceptionHandlerMiddleware`.

### 7.5 Dashboard funding totals ignored the organization filter — *fixed*

`FinanceSubDepartment` and `FinanceSubDepartmentsView` have no `OrganizationId`, so the filter on
`IOrganizationAssociated` did not cover them and the dashboard summed the money of all organizations. Since `141835f`
`PromasyContext` filters both through `FinanceSource.OrganizationId`.

### 7.6 Organizations cannot be created or deleted — *partial*

Both endpoints are commented out (`OrganizationsModule.cs:78` and `:113`), while
`CreateOrganizationRequest` and its validator are written and registered (`.WithValidator<>` is
still wired). Only the seeded default organization can exist, so the multi-tenancy the rest of the
model supports cannot be exercised. Plausibly deliberate for a single-institute deployment — worth
an explicit decision instead of commented code.

### 7.7 KEKV lost its default — *behaviour*

In Java, KEKV was derived from bid type and stored only when overridden: `Bid.getKEKV()` fell back
to `type.getKekv()` (from `default.bidType.*KEKV` in the labels bundle) and `setKEKV()` nulled the
column when the value matched the default. In .NET it is a free-form nullable string validated only
for `MaximumLength` (`CreateOrderRequest.cs:49`, `UpdateOrderRequest.cs:54`), so the budget
classification code can be blank or wrong on any order and nothing notices. The UI suggests `2210`
(`src/utils/constants.ts`), the code of materials, for equipment (`3210`) and services (`2240`) as well. If the default codes are
still policy, they belong in configuration with the same fall-back behaviour.

### 7.8 Self-registration dropped

Legacy: `RegistrationTicket` held a decrementing count of allowed registrations that an admin could
top up (`MainFrameMenuBar:76`), and the login screen offered "create account"
(`CreateEmployeeFromLoginListener`). Nothing equivalent exists — only an authorized user can create
an employee. Likely intentional, but it is a behaviour change for end users.

---

## 8. Smaller items worth clearing

| Item | Detail |
|---|---|
| Debug menu ships to users | A nav group literally labelled `(temp)` linking to `/error`, `/404`, `/403` — `Promasy.Web.Frontend/src/views/Main.vue:84-90` |
| No integration tests | The unit tests run on SQLite with one module at a time. Full-text search, the real SQL of the views, parallel requests and `Program.cs` are not covered, see `docs/testing/INTEGRATION-TESTS.md` |
| Stringly-typed error codes | `.WithErrorCode(StatusCodes.Status409Conflict.ToString())` in every delete request (e.g. `Modules/Promasy.Modules.Units/Models/DeleteUnitRequest.cs:25`); the permission validator does the same with `"403"` |
| Short name without a middle name | `FN_GetEmployeeShortName` returns "Surname N.." with two dots when `MiddleName` is empty; the generated column `ShortName` handles it |
| Negative orders count as 0 | The generated `Order.Total` ignores negative sums, which the legacy application used as corrections (section 11) |
| Cpv and Dashboard modules have no permission-matrix entries | Only `RequireAuthorization()`. Harmless for the read-only CPV vocabulary; the dashboard exposes aggregate money figures to every authenticated role |

---

## 9. Suggested order of work

Each step makes the next cheaper: the status endpoint gives the CPV report something to filter on,
and the report gives the export something to write.

1. **Order status transitions** — `POST /api/orders/{id}/status` guarded by
   `PermissionAction.Update`, plus history in `OrderView.vue`. Smallest change that stops the
   existing badge from lying.
2. **Concurrency token** — a contained correctness fix, a few lines, currently an invisible failure.
3. **CPV amounts report** — port `ProcurementProcedure`, add an aggregate endpoint grouping the
   year's orders by CPV code and type, then build the real page behind the route that already
   exists. Make the 50 000 UAH threshold configurable rather than hard-coding it again.
4. **CSV / XLSX export** — one writer behind `IFileStorage`, reused by the order list and the CPV
   report. The MIME plumbing is already there.
5. **Decide on self-registration and organization CRUD** — implement, or delete the dead
   `CreateOrganizationRequest` and record the decision in the README.

---

## 10. Useful pointers for future sessions

**Legacy, when you need to check original behaviour**

- Business rules live in `Controller.java` and in the view panels, not in the entities.
- Report content: `data/reports/models/BidReportModel.java`, `CpvAmountReportModel.java`;
  layout in `reports/*.jrxml`.
- User-facing strings: `src/main/resources/LabelsBundle.properties` (unicode-escaped, Ukrainian) —
  useful for recovering the exact wording of a legacy feature.
- End-user documentation with the original workflow: `src/markdown/MANUAL.md`, `README.md`.
- Anything Gradle touches rewrites tracked files (`PromasyVersion.properties`, `PACKAGES.md`,
  generated HTML) — don't be surprised by a dirty working copy.

**Current, when adding a feature**

- New endpoint: request record + Mapperly mapper + validator in `Models/`, repository/rules methods
  behind the module's interfaces, map in `XModule.MapEndpoints` with
  `WithAuthorizationAndValidation<T>` (or `WithValidator<T>` + `RequireAuthorization()` for
  read-only), then mirror the guard in the Vue page with the *same* params.
- `TRequest` must implement `IRequestWithPermissionValidation` (`GetId()`;
  `throw new NotSupportedException()` for Create, `IRequestWithMultiplePermissionValidation` for
  bulk), and its validator derives from `AbstractPermissionsValidator<TRequest>`.
- Delete endpoints need a `DeleteXRequest` bound with `[AsParameters]`, not a bare
  `[FromRoute] int id` — otherwise no permission check runs.
- Keep module-internal classes `internal` (DI scanning uses `publicOnly: false`, validators
  `includeInternalTypes: true`).
- Throw `ApiException` for API-level failures; `PromasyExceptionHandlerMiddleware` maps types to
  problem details.
- Migrations must run with the working directory set to `Promasy.Persistence` and
  `ASPNETCORE_ENVIRONMENT` set; they apply automatically at startup via `PreparePersistence()`.
- Read `.junie/guidelines/permissions.md` before touching permissions.
- Backend: `dotnet test --solution Promasy.Backend.slnf`. Frontend: no tests, `npm run build`
  (`vue-tsc --noEmit && vite build`) is the only type-check available. CI (`.github/workflows/ci.yml`) runs both.
- Bugs found while writing the tests are listed in `docs/testing/BUGS.md`; all 37 are fixed.

---

## 11. Data migration

`Migration/migration.sql` reads the legacy schema `promasy` and fills `PromasyCore` in the same database. It is one
transaction with checks before and after: any problem stops it and leaves the target unchanged. The steps are in the header
of the script. It requires an empty target, so the API has to create the schema with
`DefaultOrganizationSeed:EnableSeedDefaults` set to `false`; keep it disabled later, otherwise the next start adds an
organization with a default administrator.

### Mapping rules

| Data | Rule |
|---|---|
| Timestamps | The legacy columns have no time zone and hold Kyiv time; they are converted with `AT TIME ZONE 'Europe/Kiev'` |
| `active` | `Deleted` is set unless `active` is true |
| Audit fields | `created_by` / `modified_by` are mapped. Without a creator: employee 1, otherwise the first active `ADMIN` |
| Organization | Reference data and finance sources: the one of the creator. Orders: the one of the sub-department of the budget |
| Enums | Mapped by name, an unknown or empty value stops the migration |
| Manufacturer, supplier, reason | Empty stays empty ("any" in the legacy UI) |
| KEKV | An empty value means the default of the bid type: 2210 materials, 3210 equipment, 2240 services |
| EDRPOU | Padded to 8 digits, the legacy column was a number and lost leading zeros |
| Phones | `+`, `-`, spaces and brackets are removed (`+` is kept for suppliers) |
| User names | Lower case, because the new login ignores case. Of duplicates the last changed active account keeps the name, the others get the suffix `.<legacy id>` |
| Passwords | Hash and salt are copied and replaced with BCrypt at the first login |
| CPV parent | The nearest existing ancestor: 35 codes skip a level |
| Active orders with a deleted unit, manufacturer, supplier, reason or budget | The legacy application showed them, the new one would hide them. They are moved to the active record with the same name (budget: same source and sub-department), otherwise one of the deleted records is restored and gets all of them. A restored budget keeps its full amounts, the script warns about it and about over-assigned sources |
| Several active budgets of one source and sub-department | Merged into the first one, which gets the amounts and the orders: the new application allows only one |
| Active orders or employees under a deleted source, sub-department, department or institute | Stop the migration and list their ids: the new application would hide such orders and reject such logins |
| Budgets without a source or a sub-department | Skipped together with their orders, like orders without a budget. An active order of this kind stops the migration |
| Registration tickets, minimum client version | Not migrated |

### Verified on

A dump of the production database from 2024-02-27 and a smaller test database from the same dump, on PostgreSQL 17. All
migrated orders were compared field by field with the source, the result does not depend on the time zone of the session,
and login with a legacy password hash, order lists, order details and the CPV tree were checked through the API.

The renaming of duplicate user names was moved into the insert of employees afterwards (`8fc2d57`), because of the unique
index. The rule is the same, but no repeated check on the dumps is recorded for this version.

| | Production | Test |
|---|---|---|
| Orders migrated / in the source | 3767 / 3825 | 347 / 352 |
| Skipped (deleted orders on empty budgets) | 58, with 27 budgets | 5, with 4 budgets |
| Active orders moved from deleted units / manufacturers / budgets | 1689 / 0 / 3 | 0 / 5 / 4 |
| Merged pairs of active budgets | 4 | 0 |
| Renamed user names | 1 | 1 |

### Bugs fixed on 2026-12-26

Data migrated with an older version of the script should be migrated again. It

- assigned the first manufacturer, supplier and reason to orders which had none;
- lost the default KEKV, i.e. nearly all of them;
- shifted all timestamps by the offset of the session time zone unless that was UTC;
- left active orders on deleted units and budgets, copied duplicate budgets, and attached empty budgets to the first finance source;
- replaced the authors of addresses, organizations, departments and sub-departments, and left the first administrator
  without a creator;
- turned unknown enum values into the last one of the enum (e.g. status "Declined");
- had no transaction and no checks, and left the column `oldid` in `ReasonForSupplierChoice`.

### Known limits

- The production data has 4 active orders with a negative amount, used as corrections (-74 285 UAH in total). The new
  application counts them as 0 (`Order.Total`) and does not accept negative amounts, so less funds are left in these budgets.
  The script prints a warning.
- 4 budgets are already overspent in the legacy data, 7 after the migration. The API refuses new orders
  in a budget whose rest for this order type is negative; existing orders can be saved as long as their total does not grow.
- An order with a catalogue number but without a manufacturer was allowed in the legacy application, but can not be saved in the
  new one until a manufacturer is selected. There are none in the dump; the script prints a warning.
- Emails and phones are not unique in the legacy data, while the new application requires unique ones for new employees.
- With several institutes in one legacy database the shared reference data belongs only to the organization of its creator.
