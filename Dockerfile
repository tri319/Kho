# Multi-stage Dockerfile for KhoXR ASP.NET Core 8 Backend + Web Portal
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY KhoBackend/KhoBackend.csproj KhoBackend/
RUN dotnet restore KhoBackend/KhoBackend.csproj

COPY KhoBackend/ KhoBackend/
RUN dotnet publish KhoBackend/KhoBackend.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Create persistent directories for uploads, rolling logs, and DataProtection key ring
RUN mkdir -p /app/wwwroot/uploads /app/logs /app/keys \
    && chown -R app:app /app/wwwroot/uploads /app/logs /app/keys \
    && chmod 700 /app/keys

COPY --from=build /app/publish .
# Explicitly ensure wwwroot and SeedData JSON files exist in runtime image
COPY KhoBackend/wwwroot/ /app/wwwroot/
COPY KhoBackend/Data/SeedData/ /app/Data/SeedData/

ENV ASPNETCORE_URLS=http://0.0.0.0:5187 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DataProtection__KeysDirectory=/app/keys \
    Logging__RollingFile__Directory=/app/logs

USER app

EXPOSE 5187

ENTRYPOINT ["dotnet", "KhoBackend.dll"]
