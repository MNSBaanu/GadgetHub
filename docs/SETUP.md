# GadgetHub setup guide

How to run GadgetHub locally and which settings production needs.

## 1. Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- SQL Server (LocalDB, Express or full)
- The database backups or scripts in `Database/` (kept locally, not in the repository)

## 2. Services and ports

| Project | Role | Local URL | Database |
| --- | --- | --- | --- |
| GadgetHubWeb | Razor Pages storefront, dashboards and distributor portal | https://localhost:7234 | uses GadgetHubAPI |
| GadgetHubAPI | Orders, customers, quotations, enquiries, carts | https://localhost:7091 | `GadgetHubDB` |
| ElectroComAPI | Distributor API | https://localhost:7077 | `ElectroComDB` |
| TechWorldAPI | Distributor API | https://localhost:7102 | `TechWorldDB` |
| GadgetCentralAPI | Distributor API | https://localhost:7007 | `GadgetCentralDB` |

The three distributor APIs share their code through the `DistributorCore` library.

## 3. Databases

1. Restore the four databases from `Database/` into SQL Server.
2. Set each project's connection string in `appsettings.Development.json` (git-ignored):

| Project | Key |
| --- | --- |
| GadgetHubAPI | `ConnectionStrings:GadgetHubDB` |
| ElectroComAPI | `ConnectionStrings:ElectroComDB` |
| TechWorldAPI | `ConnectionStrings:TechWorldDB` |
| GadgetCentralAPI | `ConnectionStrings:GadgetCentralDB` |

When GadgetHubAPI starts, it creates the `Enquiries`, `CustomerCarts`, `AppSettings` and `ProductSelections` tables, and the `Orders.IsDeleted` column, if they don't exist yet. No manual migration is needed for them.

## 4. Configuration

Put secrets in `appsettings.Development.json` locally and `appsettings.Production.json` on the server. Both files are git-ignored, so never commit secrets to `appsettings.json`.

| Setting | Project(s) | Purpose |
| --- | --- | --- |
| `ServiceUrls:*` | GadgetHubWeb, GadgetHubAPI | Base URLs of the other services. The defaults point at the local ports above. |
| `AdminCredentials:Email`, `AdminCredentials:Password` | GadgetHubWeb | Admin dashboard login |
| `DistributorApiKey` | GadgetHubAPI and all three distributor APIs | Shared key that GadgetHubAPI sends as `X-Api-Key`. Use the same value in all four projects. The distributor APIs only serve the product catalogue (`GET /api/product...`) without it; orders, quotations and every write need the key. **Required outside Development:** if it is missing there, those endpoints refuse every request. In Development they stay open when no key is set. |
| `DistributorPortal:Passwords:ElectroCom`, `:TechWorld`, `:GadgetCentral` | GadgetHubAPI | Distributor portal passwords. A distributor can't log in until its password is set. |
| `CorsOrigins` | GadgetHubAPI | Extra allowed browser origins, if any |

## 5. Run

Start each service in its own terminal:

```bash
dotnet run --project GadgetHubAPI
dotnet run --project ElectroComAPI
dotnet run --project TechWorldAPI
dotnet run --project GadgetCentralAPI
dotnet run --project GadgetHubWeb
```

Then open https://localhost:7234.

| Area | URL |
| --- | --- |
| Storefront | `/`, `/Products`, `/Cart`, `/Checkout` |
| Customer dashboard | `/Dashboard` (after logging in at `/Login`) |
| Admin dashboard | `/AdminDashboard` (log in with `AdminCredentials`, or an admin account the main admin added under **Admins**) |
| Distributor portal | `/DistributorPortal` |
| Contact form | `/Contact` |

## 6. Deployment

Pushing to `main` runs `.github/workflows/dotnet.yml`. It builds the solution, runs the tests and deploys all five projects to MonsterASP. The deploy passwords come from GitHub secrets. Production settings live in each site's `appsettings.Production.json` on the server.

## 7. Feature switches

- **Shop shows / Visible** (Admin → Products): by default the shop shows the best offer for each product. The admin can pin a distributor, which the shop and new orders use while it has stock, or hide a product from the shop.
- **Manual distributor selection** (Admin → Quotations): when on, new orders wait at "Pending Selection". The admin then picks a distributor for each product and clicks **Process Selected**. When off, the best quotation is chosen automatically.
