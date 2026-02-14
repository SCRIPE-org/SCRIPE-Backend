# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution file
COPY ["NEXORA-Backend.sln", "./"]

# Copy Core projects
COPY ["src/Core/Core.Domain/Core.Domain.csproj", "src/Core/Core.Domain/"]
COPY ["src/Core/Core.Application/Core.Application.csproj", "src/Core/Core.Application/"]
COPY ["src/Core/Core.Infrastructure/Core.Infrastructure.csproj", "src/Core/Core.Infrastructure/"]

# Copy Module projects — Identity
COPY ["src/Modules/Identity/Identity.Domain/Identity.Domain.csproj", "src/Modules/Identity/Identity.Domain/"]
COPY ["src/Modules/Identity/Identity.Application/Identity.Application.csproj", "src/Modules/Identity/Identity.Application/"]
COPY ["src/Modules/Identity/Identity.Infrastructure/Identity.Infrastructure.csproj", "src/Modules/Identity/Identity.Infrastructure/"]

# Copy Module projects — Inventory
COPY ["src/Modules/Inventory/Inventory.Domain/Inventory.Domain.csproj", "src/Modules/Inventory/Inventory.Domain/"]
COPY ["src/Modules/Inventory/Inventory.Application/Inventory.Application.csproj", "src/Modules/Inventory/Inventory.Application/"]
COPY ["src/Modules/Inventory/Inventory.Infrastructure/Inventory.Infrastructure.csproj", "src/Modules/Inventory/Inventory.Infrastructure/"]

# Copy Module projects — Orders
COPY ["src/Modules/Orders/Orders.Domain/Orders.Domain.csproj", "src/Modules/Orders/Orders.Domain/"]
COPY ["src/Modules/Orders/Orders.Application/Orders.Application.csproj", "src/Modules/Orders/Orders.Application/"]
COPY ["src/Modules/Orders/Orders.Infrastructure/Orders.Infrastructure.csproj", "src/Modules/Orders/Orders.Infrastructure/"]

# Copy Host project
COPY ["src/Host/API/API.csproj", "src/Host/API/"]

# Restore dependencies
RUN dotnet restore "src/Host/API/API.csproj"

# Copy full source code
COPY . .

# Build and publish
WORKDIR "/src/src/Host/API"
RUN dotnet build "API.csproj" -c Release -o /app/build
RUN dotnet publish "API.csproj" -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Install curl for health checks
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

# Environment variables
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "API.dll"]
