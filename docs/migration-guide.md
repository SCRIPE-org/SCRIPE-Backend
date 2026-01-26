# Database Migrations Guide

You have two options to run migrations. **Option 1 is recommended** because it works everywhere.

## Option 1: Terminal / Command Prompt (Recommended)

1. Open your terminal (PowerShell, CMD, or VS Code Terminal) at the solution root.
2. Run this once to install the tool:
   ```bash
   dotnet tool install --global dotnet-ef
   ```
3. Run the migration command:
   ```bash
   dotnet ef migrations add InitialCreate -p src/Modules/Identity/Identity.Infrastructure -s src/Host/API
   ```

---

## Option 2: Package Manager Console (Visual Studio)

If you prefer the **Package Manager Console** window in Visual Studio, you must first install the tools package.

1. Run this in Package Manager Console:

   ```powershell
   Install-Package Microsoft.EntityFrameworkCore.Tools -Project Identity.Infrastructure
   ```

2. **Select the Default Project**:
   In the Package Manager Console top bar, change "Default project" to: `src\Modules\Identity\Identity.Infrastructure`

3. **Run the command**:
   ```powershell
   Add-Migration InitialCreate -StartupProject src\Host\API
   ```

### Why did it fail before?

The error `The term 'add-migration' is not recognized` happened because `Microsoft.EntityFrameworkCore.Tools` was missing from your project references.
