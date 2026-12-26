# syntax=docker/dockerfile:1
# API and web app in one image, for free hosting. Build from the repository root:
#   docker build -f docker/hosted-demo.Dockerfile -t nexuscrm-demo .
# docker-compose.yml uses the separate images in backend/ and frontend/nexus-crm-ui/ instead.
FROM node:24-alpine AS web
WORKDIR /src
COPY frontend/nexus-crm-ui/package.json frontend/nexus-crm-ui/package-lock.json ./
RUN npm ci
COPY frontend/nexus-crm-ui .
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS api
WORKDIR /src
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
COPY backend .
# Compiled ahead of time, because a free server has too little processor time to compile while it starts.
RUN dotnet publish NexusCRM.API -c Release -o /app -r linux-x64 --self-contained false \
    /p:PublishReadyToRun=true /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=api /app .
COPY --from=web /src/dist/nexus-crm-ui/browser wwwroot
ENV HostedDemo__Enabled=true DOTNET_EnableDiagnostics=0 DOTNET_gcServer=0 DOTNET_TieredPGO=0
EXPOSE 8080
USER $APP_UID
# The hosting provider chooses the port.
CMD ["sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-8080} exec dotnet NexusCRM.API.dll"]
