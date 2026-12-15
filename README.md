# GadgetHub

![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-Web%20API-512BD4?logo=dotnet&logoColor=white)
![Razor Pages](https://img.shields.io/badge/Razor%20Pages-Frontend-512BD4?logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL%20Server-Database-CC2927?logo=microsoftsqlserver&logoColor=white)
![SOA](https://img.shields.io/badge/Architecture-SOA-0A66C2)
![Swagger](https://img.shields.io/badge/Swagger-OpenAPI-85EA2D?logo=swagger&logoColor=black)

![GadgetHub across devices](docs/banner.png)

A Service-Oriented Architecture (SOA) e-commerce platform for gadgets. The system connects to three distributors - **ElectroCom**, **TechWorld**, and **GadgetCentral** - and automatically compares prices to get the best deal for customers.


## Features

- Compare prices across three distributor APIs
- Customer storefront with server-side search, a cart that syncs across devices, a wishlist and checkout
- Order tracking, order details pages, delivery estimates at checkout and customer order cancellation
- Customer dashboard with account settings
- Admin dashboard for orders, products, customers, enquiries and quotations, with top products and distributor health
- Extra admin accounts managed by the main admin, and customer activate/deactivate
- Admin control over which distributor the shop shows for each product, and which products are visible
- Quotation-based order processing, with optional manual distributor selection by the admin
- Contact form with admin replies
- Distributor portal where each distributor manages its orders, prices and stock

![GadgetHub - your ultimate Apple destination](docs/hero.png)

## Tech Stack

| Layer | Technology |
| --- | --- |
| Backend | ASP.NET Core Web API (.NET 10) |
| Frontend | ASP.NET Core Razor Pages (.NET 10) |
| Database | SQL Server + Entity Framework Core |

## Architecture

![GadgetHub - Complete System View](docs/complete-architecture.png)

| Service | Description |
| --- | --- |
| GadgetHubWeb | Customer-facing web app |
| GadgetHubAPI | Main API - orders, customers, quotation comparison |
| ElectroComAPI | Distributor API |
| TechWorldAPI | Distributor API |
| GadgetCentralAPI | Distributor API |



## Guides

- [Setup guide](docs/SETUP.md): configuration, databases and running locally
- [Testing guide](docs/TESTING.md): automated tests and a manual test checklist

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- SQL Server (LocalDB, Express, or full)
- Database backups/scripts in `Database/` (local only)

## Run Locally

1. Restore the databases from `Database/` into SQL Server.
2. Update connection strings in each project's `appsettings.json`.
3. Start all five services (separate terminals):

```bash
dotnet run --project GadgetHubAPI
dotnet run --project ElectroComAPI
dotnet run --project TechWorldAPI
dotnet run --project GadgetCentralAPI
dotnet run --project GadgetHubWeb
```

4. Open the web app URL shown in the `GadgetHubWeb` console (typically `https://localhost:7xxx`).

## Platform Showcase

![GadgetHub platform showcase](docs/showcase.png)

## Demo Credentials

| Role | Email | Password |
| --- | --- | --- |
| User | user1@gmail.com | user123 |

The main admin's credentials are set in `AdminCredentials` in the web app's configuration and are not published. The main admin can add more admin accounts from the dashboard's **Admins** section.

## Contributing

Contributions are welcome. Please follow these steps:

1. **Fork** the repository on GitHub.
2. **Clone** your fork:

   ```bash
   git clone https://github.com/MNSBaanu/GadgetHub.git
   cd GadgetHub
   ```

3. **Create a branch** for your change:

   ```bash
   git checkout -b feature/your-feature-name
   ```

4. **Make your changes**, then build to verify:

   ```bash
   dotnet build GadgetHub.sln --configuration Release
   ```

5. **Commit** with a clear message:

   ```bash
   git add .
   git commit -m "Describe your change"
   ```

6. **Push** your branch and open a **Pull Request** against `main`:

   ```bash
   git push -u origin feature/your-feature-name
   ```

### Guidelines

- Keep PRs focused on a single change.
- Follow existing code style and project structure.

---

![Implemented by MNSBaanu](docs/Footer.png)
