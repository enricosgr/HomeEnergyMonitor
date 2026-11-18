# Multi-stage build; works on x86_64 and on Raspberry Pi (arm64).
FROM node:22-alpine AS web
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/EnergyMonitor.Api/EnergyMonitor.Api.csproj src/EnergyMonitor.Api/
RUN dotnet restore src/EnergyMonitor.Api/EnergyMonitor.Api.csproj
COPY src/ src/
COPY --from=web /src/src/EnergyMonitor.Api/wwwroot src/EnergyMonitor.Api/wwwroot
RUN dotnet publish src/EnergyMonitor.Api/EnergyMonitor.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /data/keys && chown -R app:app /data
USER app
ENV ASPNETCORE_URLS=http://+:8080 \
    DataProtection__KeysPath=/data/keys
VOLUME /data
EXPOSE 8080
ENTRYPOINT ["dotnet", "EnergyMonitor.Api.dll"]
