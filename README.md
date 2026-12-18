# Upa Log (GRP 13 APPDEV)

ASP.NET Core 10 MVC web app for small landlords: rooms, payments, utility splits, tenant billing statements backed by the provider's bill.

## Run it
1. Install Visual Studio 2026 (or 2022 17.14+) with the **ASP.NET and web development** workload and the **.NET 10 SDK**.
2. Open Visual Studio, **File > New > Project > ASP.NET Core Web App (MVC)**, .NET 10, name it `UpaLog.Web`. Then copy this kit's `src/UpaLog.Web` files over it (or open this folder with *Open > Folder* and press F5).
3. If `dotnet build` complains, fix the first error first and tell the team leader.

## Git
```
git init
git add .
git commit -m "Initial MVC UI skeleton"
git branch -M main
git remote add origin <your repo url>
git push -u origin main
```
Each person works on a branch named `feature/<page>`. Open a pull request into `main`. Only the team leader edits shared files.

## Structure
- `Controllers/` one controller per feature
- `Views/<Feature>/` Razor pages; `Views/Shared/_Layout.cshtml` is the shared shell
- `Models/` plain C# classes (later: EF Core entities)
- `Services/` one interface per feature (`IRoomService`, ...). `Fake*` classes return sample data from `FakeData.cs` for now
- `wwwroot/css/site.css` the only stylesheet and the only place colors live

## Page split
| Person | Pages | FRs |
|---|---|---|
| 1 | Login, accounts, roles (Landlord, Caretaker) | FR-15 |
| 2 | Rooms, Room detail, tenants | FR-01, 02, 13 |
| 3 | Dashboard, payments, summary, reminders | FR-03 to 06, 10 to 12 |
| 4 | Utilities, Statements | FR-07 to 09, 16 to 20 |

## Rules
- Do not edit `_Layout.cshtml`, `_Head.cshtml` or `site.css` without asking the leader. Need a new style? Ask.
- Colors only through CSS variables (`var(--teal)`), never hard-coded hex in views.
- Controllers use interfaces from `Services/`. Start with a fake class, replace it later with the EF Core one.
- No real passwords or connection strings in Git. Put them in `appsettings.Local.json` (ignored).
- Views only read their ViewModel (`Models/ViewModels.cs`). Forms post the input classes in `Models/Inputs.cs`.

## UI tips (the 17)
Applied in `site.css` and the layout: 1 one alignment line, 2 meta/OG tags in `_Head`, 4 same-hue shades, 5 one-line buttons, 6 eased gradient, 7 slashed zero (`.num`), 9 highlighted rows, 11 focus ring, 12 no sideways scroll, 13 no thin/small text, 14 urgency in words, 15 `100svh`, 16 tinted shadows, 17 hanging quotes (`.q`).
Do when coding: 3 keep animations at 24 fps or more (only short, simple transitions), 8 fade overlapping elements as a group (animate the wrapper's opacity, not each child), 10 use only the tokens in `site.css`.

## Going backend-ready
Each page already has: a ViewModel, a service interface, and POST actions with anti-forgery tokens that redirect with a flash message. To add the real backend for a feature, write an EF Core class implementing its interface and change one line in `Program.cs`. Money in ViewModels is display text (`₱4,500.00`); store centavos in the database and format in the service.
Sign-in uses a cookie. Every page needs it (see `Program.cs`) except the login page. The username must be a `@gmail.com` address and the password at least 8 characters, but the password is not checked against a stored one yet. That is FR-15: replace the stub in `AccountController.Login` with ASP.NET Core Identity. The header name and role come from the sign-in cookie.

## Database (later)
Not wired yet. When chosen, add the provider package for EF Core 10 (MySQL: Oracle `MySql.EntityFrameworkCore`, `UseMySQL(...)`; Pomelo has no EF Core 10 release as of Dec 2026), then add `a real service class and swap the line in `Program.cs`.
