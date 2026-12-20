# Stage 1: Build React 19 + Vite Obsidian Luxury SPA
FROM node:22-alpine AS client-build
WORKDIR /src/terramind.client
COPY terramind.client/package*.json ./
RUN npm ci
COPY terramind.client/ ./
RUN npm run build

# Stage 2: Build ASP.NET Core Enterprise API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS server-build
WORKDIR /src
COPY TerraMind.Server/TerraMind.Server.csproj TerraMind.Server/
RUN dotnet restore TerraMind.Server/TerraMind.Server.csproj
COPY TerraMind.Server/ TerraMind.Server/
COPY --from=client-build /src/terramind.client/dist TerraMind.Server/wwwroot
RUN dotnet publish TerraMind.Server/TerraMind.Server.csproj -c Release -o /app/publish --no-restore

# Stage 3: Minimal Non-Root Production Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=server-build /app/publish .
RUN adduser --disabled-password --gecos "" appuser && chown -R appuser:appuser /app
USER appuser

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "TerraMind.Server.dll"]
