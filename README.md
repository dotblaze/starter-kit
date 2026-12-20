# DotBlaze Blade Starter Kit

A ready-to-customize [DotBlaze](https://dotblaze.github.io) **1.5.0** application with **Blade views, Tailwind CSS, and Alpine.js**, running on ASP.NET Core and .NET 10.

## Included

- Laravel-inspired welcome page, centered authentication forms, and a responsive sidebar with DotBlaze branding.
- Neutral light/dark themes with a persistent Light, Dark, or System appearance preference.
- Registration, login, remember me, and POST-only logout.
- Password reset by email, signed email verification links, and password confirmation.
- A dashboard protected by the `auth` and `verified` middleware.
- Profile and email updates, password changes, and password-confirmed account deletion under `/settings/profile`.
- CSRF protection, server-side validation, and login/verification throttling.
- SQLite migrations, HTTP integration tests, and GitHub Actions CI.

The authentication code is based on DotBlaze's `make:auth` scaffold. Pages that only render a Blade view use `Route.View` in `routes/auth.cs` and `routes/web.cs`. Controllers handle form submissions and pages that need request-specific data or redirects.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 22+](https://nodejs.org) and npm

DotBlaze is restored from NuGet. The framework repository and the global `dotblaze` CLI are not required.

### Optional: install DotBlaze CLI

Install the global CLI for shorter application commands:

```shell
dotnet tool install --global DotBlaze.Cli
```

If already installed, update it with:

```shell
dotnet tool update --global DotBlaze.Cli
```

From your application's directory, you can then use:

```shell
dotblaze migrate
dotblaze db:check
dotblaze serve
```

The CLI is optional: the `dotnet run -- <command>` examples below continue to work without it. Frontend dependencies and assets still require `npm ci` and `npm run build`.

### VS Code extension

Install [DotBlaze from the Visual Studio Marketplace](https://marketplace.visualstudio.com/items?itemName=dotblaze.dotblaze-vscode), or run:

```shell
code --install-extension dotblaze.dotblaze-vscode
```

The starter kit recommends this extension and maps `.blade.html` to **DotBlaze Blade** (`dotblaze-blade`), with HTML mappings for Emmet and Tailwind CSS IntelliSense. Existing applications should replace their previous PHP Blade extension recommendation and `blade` language mappings with these settings. Formatting on save remains disabled until a safe mixed HTML/C#/Blade formatter is available.

## Create your application

Clone the starter kit and install it as a local .NET template:

```shell
git clone https://github.com/dotblaze/starter-kit.git
dotnet new install ./starter-kit
dotnet new dotblaze-blade -n MyApp
cd MyApp
```

This renames the project, namespaces, solution, and tests to `MyApp`. It excludes local secrets, database files, build output, and Git history.

Alternatively, use GitHub's **Use this template** button or work directly in the clone. Its project name is `StarterKit`.

## How to upgrade

Run the following commands from your application's directory to install the latest stable releases. First check the release notes for compatibility requirements and breaking changes.

### 1. Stop the application

Press **Ctrl+C** in the terminal running `dotblaze serve` or `dotnet run`. Stop any separate queue workers too, so build output is not locked. Back up your database before any schema changes required by the release.

### 2. Upgrade the application and testing packages

```shell
dotnet add StarterKit.csproj package DotBlaze
dotnet add StarterKit.csproj package DotBlaze.Icon
dotnet add StarterKit.csproj package DotBlaze.Panel
dotnet add StarterKit.csproj package DotBlaze.UI
dotnet add tests/StarterKit.Tests/StarterKit.Tests.csproj package DotBlaze.Testing
```

These commands update the package references and restore dependencies. For a generated application, replace `StarterKit` with your project name. If you use additional DotBlaze packages, update them to the matching release as well.

Refresh existing UI assets with `dotnet run -- vendor:publish --package=DotBlaze.UI --tag=ui-assets --force`, then rebuild with `npm run build`. Back up local stylesheet changes first and merge them afterward: publishing overwrites `resources/css/ui.css`, `wwwroot/css/ui.widgets.css`, and both UI JavaScript bundles. `ui component install` preserves existing files and does not refresh them.

### 3. Upgrade the global CLI (optional)

If you use the global `dotblaze` CLI:

```shell
dotnet tool update --global DotBlaze.Cli
```

Updating the CLI does not update your application's packages, and updating application packages does not update the CLI.

### 4. Verify resolved versions

```shell
dotnet list StarterKit.slnx package
dotnet tool list --global
```

Confirm that the requested and resolved DotBlaze package versions match the intended release and that the application and testing packages use compatible versions. If NuGet still reports an older version despite the new release being available, restore without the HTTP cache:

```shell
dotnet restore StarterKit.slnx --no-http-cache
```

### 5. Build, test, and check the schema

```shell
dotnet test StarterKit.slnx --configuration Release
dotnet run --project StarterKit.csproj --configuration Release --no-build -- db:check
```

`dotnet test` also builds the application. Resolve any failures before restarting. A package version change alone does not require database migrations: run `dotnet run -- migrate` only when there are new migrations or the release instructions require it. **Do not use `migrate:fresh` to upgrade; it deletes existing data.**

### 6. Restart and smoke-test

```shell
dotblaze serve
```

Or, without the global CLI:

```shell
dotnet run --project StarterKit.csproj --urls http://localhost:5000
```

Restart any separate workers with the updated code. Check login, Users, the ToDo Live Component, and Notify. Update the version shown in your README after a successful upgrade. Do not assume a patch release has no behavior changes.

If verification fails, restore the previous package references (and CLI version if changed), restore dependencies, and rebuild. Any database changes need their own tested rollback or backup restoration; downgrading packages does not undo migrations.

## Run locally

Copy `.env.example` to `.env`:

```shell
cp .env.example .env
```

On PowerShell, use `Copy-Item .env.example .env`.

Then:

```shell
dotnet run -- migrate
npm ci
npm run build
dotnet run --urls http://localhost:5000
```

Open **http://localhost:5000**, register an account, and follow the verification link. The dashboard is at `/dashboard`.

The default mailer is `log`: verification and password-reset messages are written to the application's logs rather than sent. Copy the link from the running terminal.

### Roles and sample accounts

`User.Role` uses the `StarterKit.Enums.Role` enum with `RoleCast`, storing `admin` and `user` in the database. `Role.Admin.GetValue()` returns `admin`, `.GetLabel()` returns `Admin`, and `.GetColor()` returns `danger` (`User` uses `success`). C# enums remain numeric internally; the explicit cast provides PHP-style string backing at the database boundary. Unknown values are rejected. A normalization migration converts existing `Admin`/`User` rows; the cast also accepts those legacy spellings during transition. Run `dotnet run -- migrate` on existing installations: the additive migration assigns `User` to existing accounts without resetting data. Public registration (including the welcome page's Register link) and new social sign-ins always default to `User`; role is not mass-assignable. The **Users** sidebar menu and all `/users` routes require a verified Admin account (`auth`, `verified`, and `menu:users.index` middleware). Regular users cannot access them, including by direct requests.

Admins can list users (15 per page), create accounts, edit name/email/role/password, and delete another account from its edit page after confirming their own password. Leaving the edit password blank preserves it. New accounts and changed email addresses require email verification; no verification email is sent automatically by admin CRUD. Users can request it after login. Credential or role changes revoke remember-me and API tokens and clear password-reset tokens. Admins cannot delete or demote themselves through Users; their own account settings remain separate.

To create verified sample accounts locally, run in **Development**:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run -- db:seed
```

On Bash: `ASPNETCORE_ENVIRONMENT=Development dotnet run -- db:seed`.

| Email | Password | Role |
|---|---|---|
| admin@example.com | password | Admin |
| user@example.com | password | User |

The seeder only runs in Development/Testing and skips existing emails without changing their password, verification, or role. These public credentials are for local demos only; never deploy these accounts to production. Seeding is not automatic on startup.

Before rollback, stop the application and check `dotnet run -- migrate:status`: rollback affects the entire latest batch. Rolling back only normalization restores `Admin`/`User` spelling and preserves role assignments. Rolling back the column migration removes role assignments, not users; reapplying assigns `User` again. Restore the matching previous code before restarting. Existing databases retain their original column default (`User`), which the cast accepts; new databases use `user`, and model writes always use lowercase.

Keep `APP_URL` in `.env` equal to the application's URL so that emailed links point to the right host.

For CSS changes, run `npm run dev` in another terminal. It copies the SignalR client and watches the Tailwind stylesheet. DotBlaze Live supplies Alpine.js through the base layout. Rebuild/restart .NET after changing compiled Blade views; `dotnet watch` can automate that.

## DotBlaze.Panel example

Sign in with the seeded admin account and open **Admin Panel** in the sidebar, or visit `/admin`. The dashboard includes account statistics, post activity charts, and latest posts. The sidebar provides Posts, Reports, and the SampleApp table, form, schema, wizard, and task showcases. The panel uses the same Admin permission as the sidebar. Each admin manages their own records.

Run `dotnet run -- migrate` to add the panel tables to an existing installation. In Development, `dotnet run -- db:seed` fills the sample admin's empty post list and catalog with demo records.

## Live Component example: ToDo List

Open **ToDo List** in the sidebar (`/todos`) after logging in as either Admin or User. Add a task, mark it completed/active, filter the list, and delete with confirmation—all without a page reload. Tasks persist in the database, are private to their owner, and are listed 10 per page. Titles are limited to 255 characters. JavaScript is required for this interactive example.

Run `dotnet run -- migrate` to add the `todos` table on an existing installation. No existing user data is reset. The rollback drops the table and its tasks, so back up before rolling it back.

- `app/Live/TodoList.cs`: component state, validation, actions, and owner-scoped queries.
- `resources/views/live/todo-list.blade.html`: `live:model`, `live:submit`, `live:click`, loading states, and keyed rows.
- `resources/views/todos/Index.blade.html`: hosts the component with `Live.Render`.

Authentication is checked on every Live request; ownership comes from the current session, never browser-supplied state. Account deletion also removes that user's tasks. This is request-driven Live interaction, not a broadcast: other open tabs refresh on their next interaction or reload.

## Sample broadcasting notifications

The **Notify** button beside **Edit** on `/users` dispatches `SendSampleNotification`, a `Job, IShouldQueue` that sends `SampleNotification` to that user's private notification group. The payload contains only `UserId`; deleted recipients are skipped. It requires an Admin, a CSRF token, and is limited to 10 requests per minute. Sending uses fetch without reloading the page; both dispatch confirmation and request errors appear as toasts, not inside the table. A dispatch confirmation is not a delivery receipt.

To try it:

1. Run `npm ci` and `npm run build` to include the SignalR browser client.
2. Log in as `user@example.com` in another browser profile/private window and leave an application page open.
3. As `admin@example.com`, open `/users` and click **Notify** on that user's row.
4. The recipient sees a dismissible toast in the bottom-right corner. You can also notify your own account for a one-window demo.

The authenticated hub automatically selects the recipient group; no public channel or client-supplied user ID is used to subscribe. `app/Notifications/SampleNotification.cs` owns the sample message, and `wwwroot/js/notifications.js` renders it as text. All signed-in pages using the base layout listen, including the email verification page.

By default, `QUEUE_CONNECTION=sync` runs the job immediately in the web request; no worker process is needed. To try a background database queue, set these values in `.env`, apply migrations, and restart the web app:

```ini
QUEUE_CONNECTION=database
QUEUE_WORKER=true
```

`QUEUE_WORKER=true` enables DotBlaze's in-app worker, which shares the web process's local SignalR connections. Do not enable it with `sync`. With `database` and the worker disabled, jobs wait in the `jobs` table.

A separate `dotnet run -- queue:work` process needs a configured Redis broadcast backplane to reach browsers connected to the web process. Merely switching the queue to database does not share SignalR connections. Use that backplane for multiple web instances too; the default `local` broadcast driver is single-process.

This example is live-only: the recipient must be connected when the job runs. Offline users do not receive a replay, and nothing is emailed or stored in the notifications table. Queued delivery is not exactly-once; retries after a partial failure can duplicate a toast. If the initial connection fails, reload to retry; SignalR reconnects automatically after an established connection drops.

## Docker

With Docker Engine/Desktop and Docker Compose **2.24+**, you can run the application without installing .NET or Node.js:

```shell
docker compose up --build -d
```

Open **http://localhost:5000**. Compose applies pending migrations before starting the server. The image builds the frontend assets and .NET application in separate stages, and runs as the non-root `app` user.

SQLite data is stored in the `database` named volume. Uploaded files and Data Protection keys (used by authentication, CSRF, and signed links) are stored in the `storage` named volume. Both survive container recreation and `docker compose down`.

The `.env` file is optional and is passed to the container at runtime; it is excluded from the image. To use a different host port, set both values in `.env`:

```ini
APP_PORT=8080
APP_URL=http://localhost:8080
```

Email uses the `log` mailer by default. View verification and password-reset links with:

```shell
docker compose logs -f app
```

Run application commands and stop the application:

```shell
docker compose exec app dotnet StarterKit.dll db:check
docker compose down
```

For a generated `MyApp`, the DLL is `MyApp.dll`. `docker compose down -v` also deletes the database and storage volumes.

To build only the runtime image:

```shell
docker build -t dotblaze-blade .
```

When running this image outside Compose, mount `/app/database` and `/app/storage`, provide `APP_URL`, and run `dotnet StarterKit.dll migrate` before serving traffic on container port `8080`.

## Email

To deliver actual mail, set `default` to `smtp` in `config/Mail.cs`. Set the SMTP port, encryption, and sender there, and put `MAIL_HOST`, `MAIL_USERNAME`, and `MAIL_PASSWORD` in `.env`.

The provided SMTP settings target a local mail catcher on port `1025`. See the framework's [mail documentation](https://dotblaze.github.io/docs/mail) for production configuration.

## Customize

| Path | Purpose |
|---|---|
| `config/App.cs` | Application name and URL |
| `routes/web.cs` | Welcome and dashboard routes |
| `routes/auth.cs` | Authentication routes and middleware |
| `app/Http/Controllers` | Authentication and page actions |
| `app/Http/Middleware` | Application-defined route middleware |
| `app/Http/Requests` | Form validation |
| `app/Models/User.cs` | User model |
| `app/Navigation/Menus.cs` | Platform sidebar menu definitions, access, icons, and active routes |
| `resources/views/layouts` | Shared application and authentication layouts |
| `resources/views/auth` | Authentication pages |
| `resources/views/dashboard/Index.blade.html` | Your dashboard |
| `resources/views/settings` | Profile, password, and appearance pages |
| `resources/css/app.css` | Tailwind entry point |
| `wwwroot/logo.svg`, `wwwroot/images/welcome.svg` | DotBlaze branding and welcome illustration |
| `wwwroot/js/appearance.js` | Browser-local theme preference |
| `database/migrations` | Database schema |

Blade expressions use C#, for example `{{ Model.Name }}`. `_ViewImports.cshtml` and `_ViewStart.cshtml` are Razor configuration files; the pages themselves are Blade.

Post-login redirects target `/dashboard`. If you change it, update `config/Auth.cs` and the redirect destinations in the authentication controllers.

The inherited authentication scaffold also includes optional GitHub/Google sign-in and a two-factor login challenge. Social buttons appear only when configured in `config/Services.cs`; two-factor enrollment/settings UI is not included. See [Socialite](https://dotblaze.github.io/docs/socialite) and [two-factor authentication](https://dotblaze.github.io/docs/two-factor).

### UI kit

[DotBlaze.UI](https://dotblaze.github.io/docs/ui) provides built-in Blade components. Use any component directly with an `<x-ui.*>` tag. The base layout calls `{{ UI.Scripts() }}` once to load the installed UI assets, and `resources/css/app.css` imports the shared `ui.css`.

```html
<x-ui.input name="Name" required />
<x-ui.button type="submit">Save</x-ui.button>
<x-ui.button variant="secondary">Cancel</x-ui.button>
```

Buttons default to `type="button"`; submit actions must specify `type="submit"`. Navigation links stay `<a>` elements using `ui-button ui-button-secondary` (or `ui-button-primary`) classes. Keep labels, validation messages, and ARIA attributes wired to their controls.

To customize a component, run `dotnet run -- ui component add <name>` and edit the Blade file in `resources/views/components/ui`. The local template takes precedence over the package default. Review local overrides when upgrading DotBlaze.UI.

### Icons

[DotBlaze.Icon](https://dotblaze.github.io/docs/icons) is installed at the same version as DotBlaze and auto-discovered. Shared icons use Lucide through `resources/views/_Icon.blade.html`; no sprite, JavaScript, or CDN is required. Add aliases there for dynamic menu icons, or use package tags directly in Blade:

```html
<x-lucide-heart class="icon" />
```

Icons are decorative by default. Label icon-only buttons with `aria-label`; for a meaningful standalone icon, put `aria-label` on the icon itself. Heroicons and Feather tags are also available from the package.

### Sidebar menus

Add platform menu entries in `app/Navigation/Menus.cs`, not in the Blade layout. `Values()` returns typed `MenuItem` entries:

```csharp
new(
    Title: "Users",
    Route: "users.index",
    Icon: "user",
    Access: user => user.Role == Role.Admin,
    Active: (request, user) => request.RouteIs("users.*"))
```

`Route` is the named route, `Icon` is an alias mapped to a Lucide icon in `resources/views/_Icon.blade.html`, and callbacks control visibility and active state. The layout filters by `Access`, renders the entries, and uses the active item's title in the header. Keep matching rules non-overlapping: the first matching visible entry is active. External links and the account menu remain separate.

The sidebar and `RequireMenuAccess` middleware share the same `Access` callback through `Menus.CanAccess`. Attach `menu:<entry route>` explicitly to the protected route or group:

```csharp
Route.Middleware("auth", "verified", "menu:users.index").Group(() =>
{
    // All users.* routes, including create, update, delete, and notify.
});
```

Dashboard uses `menu:dashboard`; ToDo uses `menu:todos.index`. Missing/unknown menu keys are denied. `Active` only highlights links and does not grant access. Route binding is explicit so renamed routes and Live update requests cannot silently bypass checks. When adding a menu, protect its routes too: adding a visible link alone is not authorization. Keep authentication, verification, and record-level rules (such as task ownership and self-deletion protection) separate.

## Custom middleware

`app/Http/Middleware/AddRequestId.cs` is a working example of `IRouteMiddleware`. It adds an `X-Request-Id` response header using ASP.NET Core's `HttpContext.TraceIdentifier`, then calls `await next()` to continue to the controller. The ID is generated by the server, rather than copied from an incoming header.

Register its alias in `AppServiceProvider.Boot`:

```csharp
Route.AliasMiddleware<AddRequestId>("request-id");
```

Attach it to a route in `routes/web.cs`:

```csharp
Route.Get<HomeController>("/", c => c.Index)
    .Name("home")
    .Middleware("request-id");
```

This example is already enabled on the welcome route. Inspect the response headers in your browser's Network tab, or run:

```shell
curl -i http://localhost:5000/
```

On PowerShell, use `curl.exe`. See [custom middleware](https://dotblaze.github.io/docs/middleware) for route groups and parameterized middleware.

## Custom error pages

Error handling uses **DotBlaze's native exception handler**, with custom Blade views only—there is no response-rewriting middleware. The framework selects `errors/{status}` for **401, 403, 404, 419, 429, 500, and 503**, then `errors/4xx` or `errors/5xx` for other error statuses. The fallback views receive `HttpException`; `errors/Status.blade.html` controls the shared layout. Messages are generic and do not expose exception details.

Framework-generated browser errors (including CSRF failures and throttling) retain their status and exception headers such as `Retry-After`. Explicit controller response bodies and `Exceptions.Render(...)` results are left intact. Customize reporting/rendering in `app/Exceptions/Handler.cs`, registered once by `AppServiceProvider.Boot`, through the framework's `DotBlaze.Exceptions` facade. Successful responses and downloads stream normally.

Framework errors under `/api` or for requests asking for JSON return JSON. Debug defaults to enabled in **Development/Testing**, disabled in **Production**; `APP_DEBUG` overrides this through `config/App.cs`. Set `APP_DEBUG=false` in production, especially if you copied the development `.env.example`. The native handler owns logging and diagnostics.

The Blade pages display `Context.TraceIdentifier` without depending on authentication or database queries. The removed wrapper no longer adds `X-Request-Id` or `Cache-Control: no-store` to every error response; the separate request-id middleware example on the welcome route is unchanged. Empty HEAD errors follow native behavior without rendering a body. If a custom error view cannot render, the framework supplies its built-in HTML fallback.

To try the 404 page, visit an unknown URL. Maintenance uses the framework's built-in page by default; pass `--render=errors/503` to use the branded Blade page:

```shell
docker compose exec app dotnet StarterKit.dll down --retry=60 --render=errors/503
# Visit http://localhost:5000
docker compose exec app dotnet StarterKit.dll up
```

### Example: application exception logic

`app/Exceptions/Handler.cs` is the application's registration point, not a replacement or subclass of the framework handler. Add callbacks inside `Handler.Register`:

```csharp
DotBlaze.Exceptions.Report<AccountSuspendedException>(exception =>
{
    app.Logger.LogWarning(exception, "Account access was suspended");
}).Stop();

DotBlaze.Exceptions.Render<AccountSuspendedException>((_, context) =>
{
    if (context.Request.Path.StartsWithSegments("/api") || context.Request.WantsJson())
        return Results.Json(new { message = "Your account has been suspended." }, statusCode: 403);

    return DotBlaze.Exceptions.View("errors/account-suspended", status: 403);
});
```

The example is already registered. To use it in your own business logic:

```csharp
throw new StarterKit.Exceptions.AccountSuspendedException("Internal reason for the logs");
```

The client receives a safe 403 message; the internal reason is logged at Warning level. `.Stop()` stops the default report/log, not rendering. Return `null` from a render callback to continue to other callbacks/native handling; an unhandled ordinary exception defaults to 500. Use `DotBlaze.Exceptions.DontReport<YourException>()` for exceptions you intentionally do not want logged. The full facade name avoids ambiguity with the application's `StarterKit.Exceptions` namespace.

This is a developer example only: no suspension flag, login restriction, or public demo endpoint is added. The test-only endpoints exercise both JSON and Blade responses and verify that reporting happens once.

## Tests

From the repository clone:

```shell
dotnet test StarterKit.slnx
node --test tests/appearance.test.mjs tests/notifications.test.mjs
```

For a generated `MyApp`, run `dotnet test MyApp.slnx`.

Tests use a separate temporary SQLite database and the in-memory mail transport. They exercise real forms and CSRF tokens, registration, verification, redirects, login/logout, throttling, password resets, profile/password changes, account deletion, and validation. The Node tests check theme persistence and system preference changes. CI also generates and tests a renamed application.

Changing the account email requires verification again before returning to the dashboard. Settings remain accessible while the new address is unverified. Account deletion removes the user, their API tokens, database notifications, and password-reset token; extend `User.DeleteAccount` when adding your own user-owned data. Both self-service deletion and admin deletion use that shared transaction.

## Production

```shell
npm ci
npm run build
dotnet publish StarterKit.csproj -c Release -o ./publish
```

Use your generated project name if different. Configure the production URL, SMTP delivery, database, and persistent Data Protection keys before deployment. See [DotBlaze deployment](https://dotblaze.github.io/docs/deployment).
