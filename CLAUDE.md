# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

ProMaSy .NET — procurement management system. ASP.NET Core 10 minimal-API backend (PostgreSQL 17 + EF Core) and a Vue 3 / Vite / PrimeVue frontend. It is a rewrite of the [legacy Java application](https://github.com/AndriiLab/promasy). The backend is covered by unit tests in `UnitTests/`, the frontend has none. CI (`.github/workflows/ci.yml`) runs the tests and the frontend build.

## Commands

Backend (from repo root):

```bash
dotnet build Promasy.slnx                 # Promasy.sln is the legacy file; slnx is current
dotnet run --project Promasy.Web.Api      # https://localhost:5001 (+ /swagger in Development)
```

Unit tests (from repo root):

```bash
dotnet test --solution Promasy.Backend.slnf                              # everything, as in CI
dotnet run --project UnitTests/Promasy.Modules.Orders.UnitTests                  # one project
dotnet run --project UnitTests/Promasy.Modules.Orders.UnitTests -- -explicit only   # only the tests of open bugs, they fail
```

EF Core migrations — `PromasyContextFactory` resolves `appsettings*.json` from `../Promasy.Web.Api`, so it **must be run with the working directory set to `Promasy.Persistence` and `ASPNETCORE_ENVIRONMENT` set**:

```bash
cd Promasy.Persistence
ASPNETCORE_ENVIRONMENT=Development dotnet ef migrations add <Name>
```

Migrations are applied automatically at startup by `PreparePersistence()`, which also seeds roles and the default organization — usually no need to run `database update` manually.

Frontend (from `Promasy.Web.Frontend`):

```bash
npm install
npm run dev      # https://localhost:5173, proxies /api to VITE_PROMASY_API_URL
npm run build    # vue-tsc --noEmit && vite build  — the only type-check available
```

`Promasy.Web.Frontend/.env` must define `VITE_PROMASY_API_URL` or Vite throws at config time. Dev HTTPS reuses the ASP.NET Core dev certificate via `.vite/vite-plugin-netcore-https` — run `dotnet dev-certs https` first if it fails.

Required `Promasy.Web.Api/appsettings.json` sections: `ConnectionStrings:DatabaseConnection`, `AuthToken:Secret`, `DefaultOrganizationSeed`, `CoreModule:QuestPdfLicenseType`.

## Backend architecture

Layering (dependencies flow downward): `Promasy.Core` (primitives, entity base types, shared resources) → `Promasy.Domain` (entities, enums) → `Promasy.Application` (interfaces: `IDatabase`, `IUserContext`, `IRules<T>`, `IRepository`, `IService`) → `Promasy.Persistence` (EF Core context, configurations, triggers, seed) and `Modules/*` → `Promasy.Web.Api` (composition root only).

### Modules

Each feature is a self-contained project under `Modules/` implementing `IModule` (`Tag`, `RoutePrefix`, `RegisterServices`, `MapEndpoints`). Registration in `Program.cs` via `services.RegisterModule<XModule>(configuration)` does three things by convention, so new classes usually need **no explicit DI registration**:

- registers all FluentValidation validators in the module assembly (including internal ones),
- Scrutor-scans the assembly and registers every `IService`, `IRepository`, and `IRules<>` implementation as scoped against its interfaces,
- stores the module so `app.MapEndpoints()` can call it.

Endpoints live inline in `XModule.MapEndpoints`. A nested route group is expressed as a `SubModule` (e.g. `ReasonForSupplierChoiceSubModule` under Orders), registered from the parent module's `RegisterServices`.

Per-module folder convention: `Dtos/` (repository output), `Models/` (request records — each file typically holds the record, its `[Mapper]` Mapperly mapper, and its validator), `Interfaces/`, `Repositories/`. Repository classes commonly implement both `IXRepository` and `IXRules` (the rules interface supplies the permission predicates). Mapping is compile-time via Riok.Mapperly `[Mapper]` partial classes — never hand-write mappers.

### Permissions

The single most important cross-cutting concern; `.junie/guidelines/permissions.md` holds the detailed implementation/verification checklist and should be read before touching permissions.

Backend endpoints declare permissions at map time:

```csharp
.WithAuthorization(app, Tag, summary, PermissionAction.Read, RoleName.Administrator)          // role-gated only
.WithAuthorizationAndValidation<TRequest>(app, Tag, summary, PermissionAction.Update,          // role + per-row condition
    (RoleName.Administrator, PermissionCondition.Allowed), (RoleName.User, PermissionCondition.SameUser))
```

This simultaneously (a) records the `(Tag, Action) → Role → Condition` matrix in the singleton `PermissionsServiceBuilder`, (b) adds an ASP.NET role policy, (c) sets the OpenAPI description, and (d) for the validating overload, adds an endpoint filter that resolves `IValidator<TRequest>`, injects the role/condition set, and runs it. Duplicate `(tag, action, role)` registrations throw at startup.

`TRequest` must be the first argument of the endpoint and implement `IRequestWithPermissionValidation` (`GetId()`; `throw new NotSupportedException()` for Create, `IRequestWithMultiplePermissionValidation` for bulk), and its validator must derive from `AbstractPermissionsValidator<TRequest>`, whose base constructor takes `IPermissionRules` (usually the module's `IXRules`), `IUserContext`, `IStringLocalizer<SharedResource>`. The base rule dispatches on the caller's role to `IsSameOrganization/Department/SubDepartment/UserAsync` and fails with error code `403`. The filter returns the error codes `403` and `409` as the response status, all other errors as 400. Delete endpoints therefore need a `DeleteXRequest` bound with `[AsParameters]` rather than a bare `[FromRoute] int id` — otherwise no permission check runs.

`GET /api/auth/permissions` returns the aggregated matrix for the caller's roles. Aggregation uses `Min()` over `PermissionCondition` (`Forbidden=0, Allowed=1, SameOrganization=2, SameDepartment=3, SameSubDepartment=4, SameUser=5`) so the **least restrictive** role wins; entries resolving to `Forbidden` are omitted. Do not "fix" this to `Max()`.

The frontend mirrors it: `services/permissions-service` `canAccess(tag, action, params)` reads the matrix from the Pinia session store and compares `params.userId / creatorId / departmentId / subDepartmentId / organizationId` against the logged-in user. UI guards must pass the same params the backend validator checks, or the UI and API will disagree.

### Persistence

`IDatabase` (implemented by `PromasyDatabase` over `PromasyContext`) is what modules depend on — repositories never take the `DbContext` directly. EF Core triggers (`EntityFrameworkCore.Triggered`) enforce cross-cutting entity behaviour on save:

- `EntityTrigger` stamps `CreatedDate/CreatorId` and `ModifiedDate/ModifierId` from `IUserContext`,
- `SoftDeletableTrigger` converts deletes of `ISoftDeletable` into `Deleted = true`,
- `OrganizationAssociatedTrigger` sets `OrganizationId` from the current user on insert when it is unset.

So repositories should call `Remove` normally and not implement soft delete or audit fields by hand.

Soft-deleted rows are hidden by a query filter on every `ISoftDeletable` (`PromasyContext.ConfigureSoftDeleteFilter`), and a required reference to a deleted row hides the referencing row too. `Order.Total` and `Employee.ShortName` are generated columns; `Total` is 0 for deleted orders and negative sums.

Data is limited to the organization of the signed-in user (filters in the `PromasyContext` constructor). User names are unique over all organizations because login uses nothing else, so check them through `IDatabase.EmployeesOfAllOrganizations`.

### Migration from the legacy Java app

`Migration/migration.sql` moves data from the legacy `promasy` schema to `PromasyCore`. It is hand-written against the EF schema, so **a change to a migrated table or enum must be mirrored there**. It needs an empty target created with `DefaultOrganizationSeed:EnableSeedDefaults=false`, runs in one transaction and checks the result. Steps are in its header; mapping rules, the legacy/current comparison and open gaps are in `docs/MIGRATION-ANALYSIS.md`.

### Auth & localization

JWT bearer + refresh-token cookie (`Promasy.Modules.Auth`); claims are projected into `IUserContext`, which is the only sanctioned source of the current user's id/org/department/roles. Roles are carried as the numeric `RoleName` values. Legacy ProMaSy password hashes are supported and upgraded on login.

Localization is en-US (default) / uk, selected from the `Accept-Language` header; backend strings come from `IStringLocalizer<SharedResource>` (`Promasy.Core/Resources`) plus per-project `Resources/` designer files, frontend strings from `src/i18n/locales/{en,uk}.json` via vue-i18n.

## Frontend notes

`src/pages/*.vue` are the route targets (one per module, plus `OrderView`/`EmployeeView` detail pages), `src/services/api/*.ts` wrap endpoints through the `Fetch` helper in `utils/fetch-utils.ts` (handles the envelope `Response<T, ErrorApiResponse>` and token refresh), `src/store/session.ts` (Pinia) owns token, user, permissions, locale, dark mode and selected year. Theming is PrimeVue 4 + Tailwind 4, based on the upstream Sakai Vue theme.

## Unit tests

Every backend project has `UnitTests/<Project>.UnitTests` (xunit.v3, NSubstitute); `UnitTests/Promasy.Tests.Common` holds the shared helpers:

- `SqliteDatabase` runs the real `PromasyContext`, triggers and repositories on in-memory SQLite. Full-text search, the real SQL of the views and everything else that needs PostgreSQL is listed in `docs/testing/INTEGRATION-TESTS.md` instead.
- `ModuleTestHost` maps one module with real routing, authorization, validation and the exception middleware. It does not use `RegisterModule`, which keeps modules in a static list.
- `Promasy.Web.Api.UnitTests` registers all modules together: a new endpoint without a role must be added to its list on purpose.

A bug found on the way goes to `docs/testing/BUGS.md` with a test of the correct behaviour marked `[Fact(Explicit = true), Trait("Bug", "BUG-nnn")]`; remove `Explicit` with the fix. A new project needs a line in `Promasy.slnx` and `Promasy.Backend.slnf`.

## Conventions

- New endpoint: add the request record + Mapperly mapper + validator in `Models/`, add repository/rules methods behind the module's interfaces, map it in `XModule.MapEndpoints` with `WithAuthorizationAndValidation<T>` (or `WithValidator<T>` + `RequireAuthorization()` for read-only), then mirror the guard in the Vue page.
- Module-internal classes are `internal`; DI scanning is configured with `publicOnly: false` and validators with `includeInternalTypes: true`, so keep them internal rather than widening visibility.
- Throw `ApiException` for API-level failures — `PromasyExceptionHandlerMiddleware` returns it with its status, any other `PromasyException` as 500 with its message.
- User text in `ILike` goes through `LikePattern.Contains/Exact` with `LikePattern.EscapeCharacter` as the third argument, otherwise `%` and `_` act as wildcards.
- `PaginateAsync` sorts by an entity property and falls back to `Id` for unknown names; pass its `orderBy` argument for a column which is not a property.

## TODO

- **Migrate the frontend away from PrimeVue** to another UI library (not started, target library not chosen). PrimeVue 5, `@primeuix/themes` 3 and `primeicons` 8 moved to a commercial/community license that requires a key. Until then, stay on `primevue` 4.x, `@primeuix/themes` 2.x and `primeicons` 7.x, and do not upgrade them to the new majors. `tailwindcss-primeui` goes away with the migration too.
