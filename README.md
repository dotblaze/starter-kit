# DotBlaze Blade Starter Kit

A ready-to-customize [DotBlaze](https://dotblaze.github.io) application with **Blade views, Tailwind CSS, and Alpine.js**, running on ASP.NET Core and .NET 10.

## Included

- Laravel-inspired welcome page, centered authentication forms, and a responsive sidebar with DotBlaze branding.
- Neutral light/dark themes with a persistent Light, Dark, or System appearance preference.
- Registration, login, remember me, and POST-only logout.
- Password reset by email, signed email verification links, and password confirmation.
- A dashboard protected by the `auth` and `verified` middleware.
- Profile and email updates, password changes, and password-confirmed account deletion under `/settings/profile`.
- CSRF protection, server-side validation, and login/verification throttling.
- SQLite migrations, HTTP integration tests, and GitHub Actions CI.

The authentication code comes from DotBlaze's `make:auth` scaffold. You own the controllers and views, so you can customize them directly.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 22+](https://nodejs.org) and npm

DotBlaze is restored from NuGet. The framework repository and the global `dotblaze` CLI are not required.

## Create your application

Clone the starter kit and install it as a local .NET template:

```shell
git clone https://github.com/dotblaze/starter-kit-blade.git
dotnet new install ./starter-kit-blade
dotnet new dotblaze-blade -n MyApp
cd MyApp
```

This renames the project, namespaces, solution, and tests to `MyApp`. It excludes local secrets, database files, build output, and Git history.

Alternatively, use GitHub's **Use this template** button or work directly in the clone. Its project name is `BladeStarterKit`.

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

The default mailer is `log`: verification and password-reset messages are written to the application's logs rather than sent. Copy the link from the running terminal. There are no seeded accounts or default login credentials.

Keep `APP_URL` in `.env` equal to the application's URL so that emailed links point to the right host.

For CSS changes, run `npm run dev` in another terminal. It builds Alpine.js once and watches the Tailwind stylesheet. Rebuild/restart .NET after changing compiled Blade views; `dotnet watch` can automate that.

## Email

To deliver actual mail, set `default` to `smtp` in `config/mail.json`. Set the SMTP port, encryption, and sender there, and put `MAIL_HOST`, `MAIL_USERNAME`, and `MAIL_PASSWORD` in `.env`.

The provided SMTP settings target a local mail catcher on port `1025`. See the framework's [mail documentation](https://dotblaze.github.io/docs/mail) for production configuration.

## Customize

| Path | Purpose |
|---|---|
| `config/app.json` | Application name and URL |
| `routes/web.cs` | Welcome and dashboard routes |
| `routes/auth.cs` | Authentication routes and middleware |
| `app/Http/Controllers` | Authentication and page actions |
| `app/Http/Requests` | Form validation |
| `app/Models/User.cs` | User model |
| `resources/views/layouts` | Shared application and authentication layouts |
| `resources/views/auth` | Authentication pages |
| `resources/views/dashboard/Index.blade.html` | Your dashboard |
| `resources/views/settings` | Profile, password, and appearance pages |
| `resources/css/app.css` | Tailwind entry point |
| `wwwroot/logo.svg`, `wwwroot/images/welcome.svg` | DotBlaze branding and welcome illustration |
| `wwwroot/js/appearance.js` | Browser-local theme preference |
| `database/migrations` | Database schema |

Blade expressions use C#, for example `{{ Model.Name }}`. `_ViewImports.cshtml` and `_ViewStart.cshtml` are Razor configuration files; the pages themselves are Blade.

Post-login redirects target `/dashboard`. If you change it, update `config/auth.json` and the redirect destinations in the authentication controllers.

The inherited authentication scaffold also includes optional GitHub/Google sign-in and a two-factor login challenge. Social buttons appear only when configured in `config/services.json`; two-factor enrollment/settings UI is not included. See [Socialite](https://dotblaze.github.io/docs/socialite) and [two-factor authentication](https://dotblaze.github.io/docs/two-factor).

## Tests

From the repository clone:

```shell
dotnet test BladeStarterKit.slnx
node --test tests/appearance.test.mjs
```

For a generated `MyApp`, run `dotnet test MyApp.slnx`.

Tests use a separate temporary SQLite database and the in-memory mail transport. They exercise real forms and CSRF tokens, registration, verification, redirects, login/logout, throttling, password resets, profile/password changes, account deletion, and validation. The Node tests check theme persistence and system preference changes. CI also generates and tests a renamed application.

Changing the account email requires verification again before returning to the dashboard. Settings remain accessible while the new address is unverified. Account deletion removes the user, their API tokens, database notifications, and password-reset token; extend `SettingsController.Destroy` when adding your own user-owned data.

## Production

```shell
npm ci
npm run build
dotnet publish BladeStarterKit.csproj -c Release -o ./publish
```

Use your generated project name if different. Configure the production URL, SMTP delivery, database, and persistent Data Protection keys before deployment. See [DotBlaze deployment](https://dotblaze.github.io/docs/deployment).
