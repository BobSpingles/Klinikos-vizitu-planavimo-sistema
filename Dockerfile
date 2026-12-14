# ---- build stage ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# restore first (cached while the .csproj files do not change)
COPY src/ClinicScheduler.Core/ClinicScheduler.Core.csproj src/ClinicScheduler.Core/
COPY src/ClinicScheduler.Infrastructure/ClinicScheduler.Infrastructure.csproj src/ClinicScheduler.Infrastructure/
COPY src/ClinicScheduler.Api/ClinicScheduler.Api.csproj src/ClinicScheduler.Api/
RUN dotnet restore src/ClinicScheduler.Api/ClinicScheduler.Api.csproj

COPY src/ClinicScheduler.Core/ src/ClinicScheduler.Core/
COPY src/ClinicScheduler.Infrastructure/ src/ClinicScheduler.Infrastructure/
COPY src/ClinicScheduler.Api/ src/ClinicScheduler.Api/
RUN dotnet publish src/ClinicScheduler.Api/ClinicScheduler.Api.csproj -c Release -o /app --no-restore

# ---- runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# No secrets here: the connection string and the JWT key arrive as environment variables (see docker-compose.yml).
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "ClinicScheduler.Api.dll"]
