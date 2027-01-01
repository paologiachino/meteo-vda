# Production image, built in CI. Two commands: "migrate", and none for the service.

# The website: static files, served by the service itself (Pages.cs)
FROM node:26-alpine AS frontend
WORKDIR /src/frontend
# Package files first, as below
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Project files first, so the restore layer is reused while only code changes
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/MeteoVda.Web/MeteoVda.Web.csproj src/MeteoVda.Web/
RUN dotnet restore src/MeteoVda.Web/MeteoVda.Web.csproj
COPY .editorconfig ./
COPY src/ src/
RUN dotnet publish src/MeteoVda.Web/MeteoVda.Web.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
COPY --from=frontend /src/frontend/dist/meteo-vda/browser wwwroot
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "MeteoVda.Web.dll"]
