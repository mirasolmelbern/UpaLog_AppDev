# Upa Log (GRP 13 APPDEV)

ASP.NET Core 10 MVC web app for small landlords: rooms, payments, utility splits, tenant billing statements backed by the provider's bill.

Repo: https://github.com/mirasolmelbern/UpaLog_AppDev

## Run it
1. Install Visual Studio 2026 (or 2022 17.14+) with the **ASP.NET and web development** workload and the **.NET 10 SDK**.
2. Clone the repo (see *Working on the team* below), open Visual Studio, choose **Open > Folder** (or open the `.sln` / `.csproj` inside `src/UpaLog.Web`), and press F5.
3. If `dotnet build` complains, fix the first error first. If the error is in a shared file, tell the team leader.

## Working on the team

### First-time setup (everyone except the team leader)
1. Accept the collaborator invite from GitHub (check your email).
2. Clone the repo. Do **not** run `git init` or `git remote add`. Those were only for creating the repo.
   ```
   git clone https://github.com/mirasolmelbern/UpaLog_AppDev.git
   cd UpaLog_AppDev
   ```
3. If this is your first time using Git on your computer, set your name and email:
   ```
   git config --global user.name "Your Name"
   git config --global user.email "you@gmail.com"
   ```
4. Open the project in Visual Studio and press F5 to confirm it runs before you change anything.

### Every time you work on your page
1. Get the latest `main`:
   ```
   git checkout main
   git pull
   ```
2. Create (or switch to) your own branch, named after your page:
   ```
   git checkout -b feature/<page>
   ```
   Example: `feature/rooms`. If the branch already exists, use `git checkout feature/<page>` and then `git merge main` to bring in the latest changes.
3. Work only on your own pages (your controller, views, models and service). See *Page split* below.
4. Save and push your work often:
   ```
   git add .
   git status
   git commit -m "Short description of what you did"
   git push -u origin feature/<page>
   ```
   After the first push you can just use `git push`.
5. On GitHub, click **Compare & pull request** and open a pull request into `main`. The team leader reviews and merges it.

### Git rules
- Never push directly to `main`. Always use a branch and a pull request.
- One branch per page, named `feature/<page>`.
- Run `git status` before committing. You should **not** see `bin/`, `obj/` or `.vs/`. If you do, stop and tell the team leader.
- Pull `main` often so your branch does not drift.
- If Git reports a merge conflict, do not guess. Ask the team leader.

### Team leader only: one-time repo setup (already done)
```
git init
git add .
git commit -m "Initial UpaLog MVC UI"
git branch -M main
git remote add origin https://github.com/mirasolmelbern/UpaLog_AppDev.git
git push -u origin main
```

## Structure
- `Controllers/` one controller per feature
- `Views/<Feature>/` Razor pages; `Views/Shared/_Layout.cshtml` is the shared shell
- `Models/` plain C# classes (later: EF Core entities)
- `Services/` one interface per feature (`IRoomService`, ...). `Fake*` classes return sample data from `FakeData.cs` for now
- `wwwroot/css/site.css` the only stylesheet and the only place colors live

## Page split
| Person | Pages | FRs | Suggested branch |
|---|---|---|---|
| 1 | Login, accounts, roles (Landlord, Caretaker) | FR-15 | `feature/accounts` |
| 2 | Rooms, Room detail, tenants | FR-01, 02, 13 | `feature/rooms` |
| 3 | Dashboard, payments, summary, reminders | FR-03 to 06, 10 to 12 | `feature/payments` |
| 4 | Utilities, Statements | FR-07 to 09, 16 to 20 | `feature/utilities` |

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
Not wired yet. When chosen, add the provider package for EF Core 10 (MySQL: Oracle `MySql.EntityFrameworkCore`, `UseMySQL(...)`; Pomelo has no EF Core 10 release as of Dec 2026), then add a real service class and swap the line in `Program.cs`.
