# Stage 1: Build React 19 + Vite Emerald + Obsidian Bento SPA
FROM node:22-alpine AS client-build
WORKDIR /src/terramind.client
COPY terramind.client/package*.json ./
RUN npm ci
COPY terramind.client/ ./
RUN npm run build

# Stage 2: Build ASP.NET Core 10 Enterprise API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS server-build
WORKDIR /src
COPY TerraMind.Server/TerraMind.Server.csproj TerraMind.Server/
RUN dotnet restore TerraMind.Server/TerraMind.Server.csproj
COPY TerraMind.Server/ TerraMind.Server/
RUN rm -rf TerraMind.Server/wwwroot
COPY --from=client-build /src/terramind.client/dist TerraMind.Server/wwwroot
RUN dotnet publish TerraMind.Server/TerraMind.Server.csproj -c Release -o /app/publish --no-restore

# Stage 3: Minimal Non-Root Production Runtime (with Linux fonts for QuestPDF & Render/Cloud Run dynamic $PORT)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
ARG RENDER_GIT_COMMIT=unknown
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends libfontconfig1 fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*
COPY --from=server-build /app/publish .
COPY TerraMind.AI/data/threshold_governance.json /app/data/threshold_governance.json
COPY TerraMind.AI/data/dataset_provenance_manifest.json /app/data/dataset_provenance_manifest.json
COPY TerraMind.AI/artifacts/model_registry.json /app/artifacts/model_registry.json
COPY TerraMind.AI/artifacts/benchmarks.json /app/artifacts/benchmarks.json
RUN chown -R app:app /app
USER app

ENV PORT=8080
ENV ASPNETCORE_ENVIRONMENT=Production
ENV TERRAMIND_BUILD_COMMIT=${RENDER_GIT_COMMIT}
ENV TERRAMIND_RELEASE_TAG=v4.0.0-production-intelligence
EXPOSE 8080

ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} exec dotnet TerraMind.Server.dll"]
