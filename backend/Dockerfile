# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
# Packages are restored in their own layer, so changing code does not download them again.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY NexusCRM.Domain/*.csproj NexusCRM.Domain/
COPY NexusCRM.Application/*.csproj NexusCRM.Application/
COPY NexusCRM.Infrastructure/*.csproj NexusCRM.Infrastructure/
COPY NexusCRM.API/*.csproj NexusCRM.API/
RUN dotnet restore NexusCRM.API
COPY . .
RUN dotnet publish NexusCRM.API --no-restore -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080 DOTNET_EnableDiagnostics=0
EXPOSE 8080
HEALTHCHECK --interval=15s --timeout=5s --start-period=30s \
  CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /health/ready HTTP/1.0\\r\\n\\r\\n' >&3 && head -1 <&3 | grep -q ' 200 '"]
# A user without any rights on the system, defined by the base image.
USER $APP_UID
# The same image runs the API, or with "migrate" as argument the database migrations.
ENTRYPOINT ["dotnet", "NexusCRM.API.dll"]
