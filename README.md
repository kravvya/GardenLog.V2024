# GardenLog.V2024

A comprehensive garden management application built with modern .NET technologies. It provides tools for plant cataloging, harvest tracking, user management, growing conditions monitoring, and image management for gardening enthusiasts and professionals.

## Architecture

- **Platform**: .NET 11.0
- **Frontend**: Blazor WebAssembly
- **Architecture**: Clean Architecture with Domain-Driven Design (DDD)
- **Database**: MongoDB
- **Authentication**: ASP.NET Core Identity with OAuth2/OpenID Connect
- **Infrastructure**: Azure services integration (Key Vault, Blob Storage)
- **Containerization**: Docker support for all API services

## Getting Started

### Prerequisites

- .NET 11.0 SDK
- Visual Studio with .NET 11 support or VS Code
- Docker Desktop (for containerized services)
- MongoDB (local or cloud instance)

### Development Setup

1. Clone the repository
2. Configure your development settings in `appsettings.Development.json` files
3. Set up MongoDB connection strings
4. Configure authentication providers for local development
5. Build and run the solution

```bash
# Build the entire solution
dotnet build GardenLogV2024.sln

# Run the Blazor WebAssembly frontend alone
dotnet run --project src/GardenLogWeb/GardenLogWeb.csproj

# Run tests
dotnet test
```

### Run the whole app locally

From the repository root, start the Aspire AppHost (or select `GardenLog.AppHost` as the startup project in Visual Studio):

```powershell
dotnet run --project .\src\GardenLog.AppHost
```

Open [GardenLog](http://localhost:5170) once the services are running. Use the dashboard link printed in the terminal for status and console logs. Press Ctrl+C in that terminal to stop the stack.

The host runs the existing HTTP profiles: Blazor (5170), Plant Catalog (5051), Image Catalog (5072), Plant Harvest (5049), User Management (5212), Grow Conditions (5269) and MCP (5100). Stop any separate copies first. Blazor uses [development URLs](src/GardenLogWeb/wwwroot/appsettings.Development.json) even when run alone; the AppHost supplies the backend URLs. Production keeps its Azure URLs.

This starts local application processes, **not an isolated database**. Use your normal development credentials and verify the configured test resources before editing data. The existing Key Vault, MongoDB, Auth0, storage, email and weather integrations are not emulated.

## GitHub Copilot Configuration

This repository includes comprehensive GitHub Copilot instructions in `.copilot-instructions.md` to help AI assistants understand the project structure, domain concepts, and development practices. The instructions cover:

- Project architecture and technologies
- Domain knowledge for gardening applications
- Coding standards and patterns
- Testing strategies
- Common development scenarios

When working with GitHub Copilot or other AI coding assistants, refer to the `.copilot-instructions.md` file for context-aware assistance.

## Chrome localhost Certificate (Development)

To force CHROME to "trust" localhost certificate:

Simply visit this link in your Chrome:

chrome://flags/#temporary-unexpire-flags-m118
You should see highlighted text saying:

Temporarily unexpire flags that expired as of M118. These flags will be removed soon. – Mac, Windows, Linux, ChromeOS, Android, Fuchsia, Lacros

Click Enable Then relaunch Chrome.