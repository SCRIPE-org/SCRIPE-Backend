# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution file
COPY ["SCRIPE-Backend.sln", "./"]

# Copy Core projects
COPY ["src/Core/Core.Domain/Core.Domain.csproj", "src/Core/Core.Domain/"]
COPY ["src/Core/Core.Application/Core.Application.csproj", "src/Core/Core.Application/"]
COPY ["src/Core/Core.Infrastructure/Core.Infrastructure.csproj", "src/Core/Core.Infrastructure/"]

# Copy Module projects — Identity
COPY ["src/Modules/Identity/Identity.Domain/Identity.Domain.csproj", "src/Modules/Identity/Identity.Domain/"]
COPY ["src/Modules/Identity/Identity.Application/Identity.Application.csproj", "src/Modules/Identity/Identity.Application/"]
COPY ["src/Modules/Identity/Identity.Infrastructure/Identity.Infrastructure.csproj", "src/Modules/Identity/Identity.Infrastructure/"]

# Copy Module projects — Compliance
COPY ["src/Modules/Compliance/Compliance.Domain/Compliance.Domain.csproj", "src/Modules/Compliance/Compliance.Domain/"]
COPY ["src/Modules/Compliance/Compliance.Application/Compliance.Application.csproj", "src/Modules/Compliance/Compliance.Application/"]
COPY ["src/Modules/Compliance/Compliance.Infrastructure/Compliance.Infrastructure.csproj", "src/Modules/Compliance/Compliance.Infrastructure/"]

# Copy Module projects — Entitlements
COPY ["src/Modules/Entitlements/Entitlements.Domain/Entitlements.Domain.csproj", "src/Modules/Entitlements/Entitlements.Domain/"]
COPY ["src/Modules/Entitlements/Entitlements.Application/Entitlements.Application.csproj", "src/Modules/Entitlements/Entitlements.Application/"]
COPY ["src/Modules/Entitlements/Entitlements.Infrastructure/Entitlements.Infrastructure.csproj", "src/Modules/Entitlements/Entitlements.Infrastructure/"]

# Copy Module projects — Marketplace
COPY ["src/Modules/Marketplace/Marketplace.Domain/Marketplace.Domain.csproj", "src/Modules/Marketplace/Marketplace.Domain/"]
COPY ["src/Modules/Marketplace/Marketplace.Application/Marketplace.Application.csproj", "src/Modules/Marketplace/Marketplace.Application/"]
COPY ["src/Modules/Marketplace/Marketplace.Infrastructure/Marketplace.Infrastructure.csproj", "src/Modules/Marketplace/Marketplace.Infrastructure/"]

# Copy Module projects — Plugins
COPY ["src/Modules/Plugins/Plugins.Domain/Plugins.Domain.csproj", "src/Modules/Plugins/Plugins.Domain/"]
COPY ["src/Modules/Plugins/Plugins.Application/Plugins.Application.csproj", "src/Modules/Plugins/Plugins.Application/"]
COPY ["src/Modules/Plugins/Plugins.Infrastructure/Plugins.Infrastructure.csproj", "src/Modules/Plugins/Plugins.Infrastructure/"]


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
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "API.dll"]
