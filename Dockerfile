# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and MSBuild / Central Package Management configuration
COPY ["SCRIPE-Backend.slnx", "./"]
COPY ["Directory.Build.props", "./"]
COPY ["Directory.Build.targets", "./"]
COPY ["Directory.Packages.props", "./"]

# Copy Core projects
COPY ["src/Core/Core.Domain/Core.Domain.csproj", "src/Core/Core.Domain/"]
COPY ["src/Core/Core.Application/Core.Application.csproj", "src/Core/Core.Application/"]
COPY ["src/Core/Core.Infrastructure/Core.Infrastructure.csproj", "src/Core/Core.Infrastructure/"]

# Copy Module projects — Academy
COPY ["src/Modules/Academy/Academy.Domain/Academy.Domain.csproj", "src/Modules/Academy/Academy.Domain/"]
COPY ["src/Modules/Academy/Academy.Application/Academy.Application.csproj", "src/Modules/Academy/Academy.Application/"]
COPY ["src/Modules/Academy/Academy.Infrastructure/Academy.Infrastructure.csproj", "src/Modules/Academy/Academy.Infrastructure/"]

# Copy Module projects — Analytics
COPY ["src/Modules/Analytics/Analytics.Domain/Analytics.Domain.csproj", "src/Modules/Analytics/Analytics.Domain/"]
COPY ["src/Modules/Analytics/Analytics.Application/Analytics.Application.csproj", "src/Modules/Analytics/Analytics.Application/"]
COPY ["src/Modules/Analytics/Analytics.Infrastructure/Analytics.Infrastructure.csproj", "src/Modules/Analytics/Analytics.Infrastructure/"]

# Copy Module projects — CatalogPricing
COPY ["src/Modules/CatalogPricing/CatalogPricing.Domain/CatalogPricing.Domain.csproj", "src/Modules/CatalogPricing/CatalogPricing.Domain/"]
COPY ["src/Modules/CatalogPricing/CatalogPricing.Application/CatalogPricing.Application.csproj", "src/Modules/CatalogPricing/CatalogPricing.Application/"]
COPY ["src/Modules/CatalogPricing/CatalogPricing.Infrastructure/CatalogPricing.Infrastructure.csproj", "src/Modules/CatalogPricing/CatalogPricing.Infrastructure/"]

# Copy Module projects — Communication
COPY ["src/Modules/Communication/Communication.Domain/Communication.Domain.csproj", "src/Modules/Communication/Communication.Domain/"]
COPY ["src/Modules/Communication/Communication.Application/Communication.Application.csproj", "src/Modules/Communication/Communication.Application/"]
COPY ["src/Modules/Communication/Communication.Infrastructure/Communication.Infrastructure.csproj", "src/Modules/Communication/Communication.Infrastructure/"]

# Copy Module projects — Compliance
COPY ["src/Modules/Compliance/Compliance.Domain/Compliance.Domain.csproj", "src/Modules/Compliance/Compliance.Domain/"]
COPY ["src/Modules/Compliance/Compliance.Application/Compliance.Application.csproj", "src/Modules/Compliance/Compliance.Application/"]
COPY ["src/Modules/Compliance/Compliance.Infrastructure/Compliance.Infrastructure.csproj", "src/Modules/Compliance/Compliance.Infrastructure/"]

# Copy Module projects — CRM
COPY ["src/Modules/CRM/CRM.Domain/CRM.Domain.csproj", "src/Modules/CRM/CRM.Domain/"]
COPY ["src/Modules/CRM/CRM.Application/CRM.Application.csproj", "src/Modules/CRM/CRM.Application/"]
COPY ["src/Modules/CRM/CRM.Infrastructure/CRM.Infrastructure.csproj", "src/Modules/CRM/CRM.Infrastructure/"]

# Copy Module projects — CustomFields
COPY ["src/Modules/CustomFields/CustomFields.Domain/CustomFields.Domain.csproj", "src/Modules/CustomFields/CustomFields.Domain/"]
COPY ["src/Modules/CustomFields/CustomFields.Application/CustomFields.Application.csproj", "src/Modules/CustomFields/CustomFields.Application/"]
COPY ["src/Modules/CustomFields/CustomFields.Infrastructure/CustomFields.Infrastructure.csproj", "src/Modules/CustomFields/CustomFields.Infrastructure/"]

# Copy Module projects — DataTransfer
COPY ["src/Modules/DataTransfer/DataTransfer.Domain/DataTransfer.Domain.csproj", "src/Modules/DataTransfer/DataTransfer.Domain/"]
COPY ["src/Modules/DataTransfer/DataTransfer.Application/DataTransfer.Application.csproj", "src/Modules/DataTransfer/DataTransfer.Application/"]
COPY ["src/Modules/DataTransfer/DataTransfer.Infrastructure/DataTransfer.Infrastructure.csproj", "src/Modules/DataTransfer/DataTransfer.Infrastructure/"]

# Copy Module projects — Entitlements
COPY ["src/Modules/Entitlements/Entitlements.Domain/Entitlements.Domain.csproj", "src/Modules/Entitlements/Entitlements.Domain/"]
COPY ["src/Modules/Entitlements/Entitlements.Application/Entitlements.Application.csproj", "src/Modules/Entitlements/Entitlements.Application/"]
COPY ["src/Modules/Entitlements/Entitlements.Infrastructure/Entitlements.Infrastructure.csproj", "src/Modules/Entitlements/Entitlements.Infrastructure/"]

# Copy Module projects — Finance
COPY ["src/Modules/Finance/Finance.Domain/Finance.Domain.csproj", "src/Modules/Finance/Finance.Domain/"]
COPY ["src/Modules/Finance/Finance.Application/Finance.Application.csproj", "src/Modules/Finance/Finance.Application/"]
COPY ["src/Modules/Finance/Finance.Infrastructure/Finance.Infrastructure.csproj", "src/Modules/Finance/Finance.Infrastructure/"]

# Copy Module projects — Hrms
COPY ["src/Modules/Hrms/Hrms.Domain/Hrms.Domain.csproj", "src/Modules/Hrms/Hrms.Domain/"]
COPY ["src/Modules/Hrms/Hrms.Application/Hrms.Application.csproj", "src/Modules/Hrms/Hrms.Application/"]
COPY ["src/Modules/Hrms/Hrms.Infrastructure/Hrms.Infrastructure.csproj", "src/Modules/Hrms/Hrms.Infrastructure/"]

# Copy Module projects — Identity
COPY ["src/Modules/Identity/Identity.Domain/Identity.Domain.csproj", "src/Modules/Identity/Identity.Domain/"]
COPY ["src/Modules/Identity/Identity.Application/Identity.Application.csproj", "src/Modules/Identity/Identity.Application/"]
COPY ["src/Modules/Identity/Identity.Infrastructure/Identity.Infrastructure.csproj", "src/Modules/Identity/Identity.Infrastructure/"]

# Copy Module projects — Integrations
COPY ["src/Modules/Integrations/Integrations.Domain/Integrations.Domain.csproj", "src/Modules/Integrations/Integrations.Domain/"]
COPY ["src/Modules/Integrations/Integrations.Application/Integrations.Application.csproj", "src/Modules/Integrations/Integrations.Application/"]
COPY ["src/Modules/Integrations/Integrations.Infrastructure/Integrations.Infrastructure.csproj", "src/Modules/Integrations/Integrations.Infrastructure/"]

# Copy Module projects — Marketplace
COPY ["src/Modules/Marketplace/Marketplace.Domain/Marketplace.Domain.csproj", "src/Modules/Marketplace/Marketplace.Domain/"]
COPY ["src/Modules/Marketplace/Marketplace.Application/Marketplace.Application.csproj", "src/Modules/Marketplace/Marketplace.Application/"]
COPY ["src/Modules/Marketplace/Marketplace.Infrastructure/Marketplace.Infrastructure.csproj", "src/Modules/Marketplace/Marketplace.Infrastructure/"]

# Copy Module projects — Media
COPY ["src/Modules/Media/Media.Domain/Media.Domain.csproj", "src/Modules/Media/Media.Domain/"]
COPY ["src/Modules/Media/Media.Application/Media.Application.csproj", "src/Modules/Media/Media.Application/"]
COPY ["src/Modules/Media/Media.Infrastructure/Media.Infrastructure.csproj", "src/Modules/Media/Media.Infrastructure/"]

# Copy Module projects — OrganizationCore
COPY ["src/Modules/OrganizationCore/OrganizationCore.Domain/OrganizationCore.Domain.csproj", "src/Modules/OrganizationCore/OrganizationCore.Domain/"]
COPY ["src/Modules/OrganizationCore/OrganizationCore.Application/OrganizationCore.Application.csproj", "src/Modules/OrganizationCore/OrganizationCore.Application/"]
COPY ["src/Modules/OrganizationCore/OrganizationCore.Infrastructure/OrganizationCore.Infrastructure.csproj", "src/Modules/OrganizationCore/OrganizationCore.Infrastructure/"]

# Copy Module projects — PartyKernel
COPY ["src/Modules/PartyKernel/PartyKernel.Domain/PartyKernel.Domain.csproj", "src/Modules/PartyKernel/PartyKernel.Domain/"]
COPY ["src/Modules/PartyKernel/PartyKernel.Application/PartyKernel.Application.csproj", "src/Modules/PartyKernel/PartyKernel.Application/"]
COPY ["src/Modules/PartyKernel/PartyKernel.Infrastructure/PartyKernel.Infrastructure.csproj", "src/Modules/PartyKernel/PartyKernel.Infrastructure/"]

# Copy Module projects — Plugins
COPY ["src/Modules/Plugins/Plugins.Domain/Plugins.Domain.csproj", "src/Modules/Plugins/Plugins.Domain/"]
COPY ["src/Modules/Plugins/Plugins.Application/Plugins.Application.csproj", "src/Modules/Plugins/Plugins.Application/"]
COPY ["src/Modules/Plugins/Plugins.Infrastructure/Plugins.Infrastructure.csproj", "src/Modules/Plugins/Plugins.Infrastructure/"]

# Copy Module projects — SportsCore
COPY ["src/Modules/SportsCore/SportsCore.Domain/SportsCore.Domain.csproj", "src/Modules/SportsCore/SportsCore.Domain/"]
COPY ["src/Modules/SportsCore/SportsCore.Application/SportsCore.Application.csproj", "src/Modules/SportsCore/SportsCore.Application/"]
COPY ["src/Modules/SportsCore/SportsCore.Infrastructure/SportsCore.Infrastructure.csproj", "src/Modules/SportsCore/SportsCore.Infrastructure/"]

# Copy Module projects — Venue
COPY ["src/Modules/Venue/Venue.Domain/Venue.Domain.csproj", "src/Modules/Venue/Venue.Domain/"]
COPY ["src/Modules/Venue/Venue.Application/Venue.Application.csproj", "src/Modules/Venue/Venue.Application/"]
COPY ["src/Modules/Venue/Venue.Infrastructure/Venue.Infrastructure.csproj", "src/Modules/Venue/Venue.Infrastructure/"]

# Copy Module projects — WorkManagement
COPY ["src/Modules/WorkManagement/WorkManagement.Domain/WorkManagement.Domain.csproj", "src/Modules/WorkManagement/WorkManagement.Domain/"]
COPY ["src/Modules/WorkManagement/WorkManagement.Application/WorkManagement.Application.csproj", "src/Modules/WorkManagement/WorkManagement.Application/"]
COPY ["src/Modules/WorkManagement/WorkManagement.Infrastructure/WorkManagement.Infrastructure.csproj", "src/Modules/WorkManagement/WorkManagement.Infrastructure/"]

# Copy Host project
COPY ["src/Host/API/API.csproj", "src/Host/API/"]

# Restore dependencies
RUN dotnet restore "src/Host/API/API.csproj"

# Copy full source code
COPY . .

# Publish release output (restores already completed above)
WORKDIR "/src/src/Host/API"
RUN dotnet publish "API.csproj" -c Release --no-restore -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Install curl for health checks plus fontconfig & DejaVu fonts for ClosedXML AdjustToContents() and Linux font discovery
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl libfontconfig1 fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

# Ensure writable runtime directories belong to the rootless $APP_UID user before dropping root
RUN mkdir -p /app/wwwroot/uploads /app/FileHost /app/logs \
    && chown -R "$APP_UID:$APP_UID" /app

# Environment variables
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

USER $APP_UID

ENTRYPOINT ["dotnet", "API.dll"]
