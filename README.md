# ProMaSy .NET

Procurement management system: orders, budgets, suppliers and the organization structure behind them. It is a rewrite of
the original [ProMaSy](https://github.com/AndriiLab/promasy) desktop application (Java) as a web application.

- Backend: ASP.NET Core [minimal API](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis) with
  EF Core and PostgreSQL, similar to my [Minimal API Demo](https://github.com/AndriiLab/Minimal_API_Demo)
- Frontend: Vue 3 and TypeScript, built and served by [Vite](https://vite.dev)
- UI: [PrimeVue 4](https://primevue.org) and Tailwind CSS 4, theming is based on the
  [Sakai Vue theme](https://github.com/primefaces/sakai-vue)

### Warning: the current version is still under development and does not have all features of the original [ProMaSy](https://github.com/AndriiLab/promasy)!

## Requirements

- .NET SDK 10 or later
- Node.js 20.19+ or 22.12+
- PostgreSQL 17

## Project structure

| Path                   | Content                                                                    |
|------------------------|----------------------------------------------------------------------------|
| `Promasy.Core`         | Primitives, base entity types, shared resources                            |
| `Promasy.Domain`       | Entities and enums                                                         |
| `Promasy.Application`  | Interfaces shared by the modules and the persistence layer                 |
| `Promasy.Persistence`  | EF Core context, configurations, migrations, triggers, seed                |
| `Modules/*`            | Features, one project for each: endpoints, validation, repositories        |
| `Promasy.Web.Api`      | API host, registers the modules                                            |
| `Promasy.Web.Frontend` | Web application                                                            |
| `Migration`            | SQL script which moves data from the database of the original ProMaSy      |

## Configuration

Settings of the API are in `Promasy.Web.Api/appsettings.json`. For local development they can be overridden in
`Promasy.Web.Api/appsettings.Development.json`, which is ignored by git.

| Setting                                | Description                                                                                              |
|----------------------------------------|----------------------------------------------------------------------------------------------------------|
| `ConnectionStrings:DatabaseConnection` | PostgreSQL connection string, required                                                                   |
| `AuthToken:Secret`                     | Key which signs the tokens, required, at least 32 characters                                             |
| `AuthToken:JwtValidityMinutes`         | Lifetime of the access token                                                                             |
| `AuthToken:RefreshValidityMinutes`     | Lifetime of the refresh token                                                                            |
| `DefaultOrganizationSeed`              | Organization, department, sub-department and administrator created at startup if `EnableSeedDefaults` is `true` |
| `CoreModule:QuestPdfLicenseType`       | [QuestPDF license](https://www.questpdf.com/license): `0` Evaluation (not permitted in production), `1` Community, `2` Professional, `3` Enterprise |
| `ForwardedHeaders`                     | Trusted proxies, see [Reverse proxy](#reverse-proxy)                                                     |

Change `DefaultOrganizationSeed:AdministratorPassword` before the first start: the default one is public.

The web application reads the address of the API from `VITE_PROMASY_API_URL` in `Promasy.Web.Frontend/.env`
(`https://localhost:5001` by default).

## How to run

1. Configure the API as described above.
2. Trust the ASP.NET Core development certificate, the frontend uses it too: `dotnet dev-certs https --trust`
3. Start the API from the root of the repository. Database migrations are applied at startup.

   ```bash
   dotnet run --project Promasy.Web.Api
   ```

4. Start the web application:

   ```bash
   cd Promasy.Web.Frontend
   npm install
   npm run dev
   ```

5. Open `https://localhost:5173` and log in as the administrator from `DefaultOrganizationSeed`.

Swagger is available on `https://localhost:5001/swagger` (only in the Development environment).

To build everything, run `dotnet build Promasy.slnx` in the root and `npm run build` in `Promasy.Web.Frontend`. The
frontend build also checks the types. Run the backend unit tests with `dotnet test --solution Promasy.Backend.slnf`; the
frontend has no tests yet.

## Migration from the original ProMaSy

`Migration/migration.sql` moves the data from the database of the desktop application. It needs a new database without the
seeded organization (`DefaultOrganizationSeed:EnableSeedDefaults` set to `false`) and the original `promasy` schema restored
into it. The steps are at the top of the script.

## Reverse proxy

The API takes the address and the scheme of the client from the `X-Forwarded-For` and `X-Forwarded-Proto` headers, but
only when the request comes from a trusted proxy. By default only a proxy on the same machine (loopback) is trusted. Set
the addresses or networks of other proxies in `Promasy.Web.Api/appsettings.json`:

```json
"ForwardedHeaders": {
  "KnownProxies": [ "10.0.0.5" ],
  "KnownNetworks": [ "172.18.0.0/16" ]
}
```

- The proxy must set both headers. Only the last address in `X-Forwarded-For` is used.
- If the proxy is not trusted, the headers are ignored: the address of the proxy is stored for all users, and requests
  can be redirected to HTTPS again and again.
- The web application must be opened over HTTPS: the refresh token cookie is `Secure`, browsers do not send it over
  plain HTTP.

## Implemented

- Orders for materials, equipment and services, with a check of the remaining budget
- Finance sources and their allocation to sub-departments
- Export of orders to PDF
- CPV vocabulary (read-only)
- Suppliers, manufacturers, units and reasons for supplier choice, including merge of duplicates
- Departments, sub-departments and employees, editing of the organization
- Authentication with JWT and refresh tokens
- Permissions by role and by ownership (organization, department, sub-department, user), checked by the API and mirrored in
  the UI
- Dashboard with the number of orders and the remaining funds
- English and Ukrainian localization
- DB migration from the previous version of ProMaSy (`Migration/migration.sql`)
- Support of the old password scheme from the desktop version of ProMaSy (updated automatically after user login)

## TODO

- Change of the order status: all orders stay in the "Created" status
- Report of orders by CPV (the page is a placeholder)
- Reports generation as CSV/XLSX
- Creation and deletion of organizations: only the seeded organization is available
- Protection from concurrent edits of the same record

## License

[Apache License 2.0](LICENSE)
