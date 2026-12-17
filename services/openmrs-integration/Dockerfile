# Build context is the repository root: docker build -f services/openmrs-integration/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY services/shared/CareLoop.Platform/CareLoop.Platform.csproj services/shared/CareLoop.Platform/
COPY markets/CareLoop.Markets/CareLoop.Markets.csproj markets/CareLoop.Markets/
COPY services/openmrs-integration/src/CareLoop.OpenmrsIntegration/CareLoop.OpenmrsIntegration.csproj services/openmrs-integration/src/CareLoop.OpenmrsIntegration/
RUN dotnet restore services/openmrs-integration/src/CareLoop.OpenmrsIntegration/CareLoop.OpenmrsIntegration.csproj
COPY services/shared/CareLoop.Platform/ services/shared/CareLoop.Platform/
COPY markets/CareLoop.Markets/ markets/CareLoop.Markets/
COPY services/openmrs-integration/src/ services/openmrs-integration/src/
RUN dotnet publish services/openmrs-integration/src/CareLoop.OpenmrsIntegration/CareLoop.OpenmrsIntegration.csproj \
    -c Release -o /app --no-restore -p:UseAppHost=false

# Chiseled: no shell, no package manager, non-root by default. Configuration and secrets arrive as environment variables.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra
WORKDIR /app
COPY --from=build /app .
# Country packs travel with the image; MARKET picks one at run time (ADR 0004).
COPY markets/ke/pack.json markets/ke/
COPY markets/za/pack.json markets/za/
COPY markets/ng/pack.json markets/ng/
ENV MARKETS_DIR=/app/markets
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=5s --start-period=30s --retries=5 \
    CMD ["dotnet", "CareLoop.OpenmrsIntegration.dll", "--health-probe"]
ENTRYPOINT ["dotnet", "CareLoop.OpenmrsIntegration.dll"]
